using LibraryManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Data;

// Call queue operations inside the catalogue write transaction.
public class Circulation(ApplicationDbContext db, AuthenticationDbContext auth)
{
    public async Task<LibraryOptions> Options() => await db.Settings.SingleOrDefaultAsync() ?? new();

    public async Task<string?> Owner(int memberId) => await db.ReaderMemberships
        .Where(m => m.MemberId == memberId).Select(m => m.UserId).SingleOrDefaultAsync();

    public void Tell(string? user, string message, string? key = null)
    {
        if (user != null) db.Notices.Add(new() { UserId = user, Message = message, EventKey = key });
    }

    public async Task<bool> Eligible(string user) =>
        await (from u in auth.Users join ur in auth.UserRoles on u.Id equals ur.UserId
               join r in auth.Roles on ur.RoleId equals r.Id
               where u.Id == user && r.Name == AuthRoles.Reader && u.LockoutEnd != DateTimeOffset.MaxValue
               select u.Id).AnyAsync();

    public async Task<Hold?> Allocate(int bookId)
    {
        var queue = await db.Holds.Include(h => h.Book).Where(h => h.BookId == bookId).OrderBy(h => h.Id).ToListAsync();
        foreach (var hold in queue)
        {
            if (hold.UntilUtc <= DateTime.UtcNow || !await Eligible(hold.UserId))
            {
                db.Holds.Remove(hold);
                Tell(hold.UserId, $"Reservation closed for {hold.Book.Title}.");
                continue;
            }
            if (hold.UntilUtc == null && !await db.Loans.AnyAsync(l => l.BookId == bookId && l.ReturnedOn == null))
            {
                hold.UntilUtc = DateTime.UtcNow.AddHours((await Options()).PickupHours);
                Tell(hold.UserId, $"{hold.Book.Title} is ready. Borrow by {hold.UntilUtc:u}.");
            }
            return hold;
        }
        return null;
    }

    public async Task<bool> Checkout(int bookId, string? user, DateTime due)
    {
        if (user != null && !await Eligible(user)) return false;
        var first = await Allocate(bookId);
        if (first != null && first.UserId != user) return false;
        if (first != null) db.Holds.Remove(first);
        var title = await db.Books.Where(b => b.Id == bookId).Select(b => b.Title).SingleAsync();
        Tell(user, $"Borrowed {title}. Due {due:d MMM yyyy}.");
        return true;
    }

    public async Task Refresh()
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var id in await db.Holds.Select(h => h.BookId).Distinct().ToListAsync())
            await Allocate(id);
        var today = DateTime.Today;
        var challenge = $"monthly-{today:yyyyMM}";
        var recipients = await (from u in auth.Users join ur in auth.UserRoles on u.Id equals ur.UserId
                                join r in auth.Roles on ur.RoleId equals r.Id
                                where r.Name == AuthRoles.Reader && u.LockoutEnd != DateTimeOffset.MaxValue
                                select u.Id).ToListAsync();
        var sent = await db.Notices.Where(n => n.EventKey == challenge).Select(n => n.UserId).ToListAsync();
        foreach (var id in recipients.Except(sent))
            Tell(id, $"{today:MMMM} reading challenge ? Finish two books on your bookshelf.", challenge);
        var due = await (from l in db.Loans join m in db.ReaderMemberships on l.MemberId equals m.MemberId
                         where l.ReturnedOn == null && l.DueOn <= today.AddDays(3)
                         select new { l.Id, l.DueOn, l.Book!.Title, m.UserId }).ToListAsync();
        foreach (var item in due)
        {
            var late = item.DueOn < today;
            var key = $"due-{item.Id}-{item.DueOn:yyyyMMdd}-{late}";
            if (!await db.Notices.AnyAsync(n => n.UserId == item.UserId && n.EventKey == key))
                Tell(item.UserId, $"{item.Title} {(late ? "was due" : "is due")} {item.DueOn:d MMM yyyy}.", key);
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}

public class ReminderWorker(IServiceScopeFactory scopes, ILogger<ReminderWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<Circulation>().Refresh();
            }
            catch (Exception ex) { log.LogError(ex, "Could not refresh reservations and deadlines"); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
