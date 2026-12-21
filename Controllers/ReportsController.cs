using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Administration")]
public class ReportsController(ApplicationDbContext db, AuthenticationDbContext auth, Circulation desk) : Controller
{
    public async Task<IActionResult> Index(DateTime? from, DateTime? to)
    {
        var today = DateTime.Today;
        var start = from?.Date ?? new DateTime(today.Year, 1, 1);
        var end = to?.Date ?? today;
        if (!ModelState.IsValid || start > end || end > today) return BadRequest("Choose a valid range ending today or earlier.");
        var books = await db.Books.AsNoTracking().Select(b => new { b.Title, b.Author }).ToListAsync();
        var active = db.Loans.Where(l => l.ReturnedOn == null);
        var outCount = await active.CountAsync();
        var records = await db.Loans.Where(l => l.BorrowedOn >= start && l.BorrowedOn < end.AddDays(1))
            .OrderBy(l => l.BorrowedOn).Select(l => new { l.BorrowedOn, l.Book!.Title, l.Book.Author,
                Category = l.Book.Category!.Name, l.MemberId, l.Member!.FullName }).ToListAsync();
        var snapshot = new Dictionary<string, int>
        {
            ["Distinct titles"] = books.Distinct().Count(),
            ["Physical copies"] = books.Count,
            ["Active loans"] = outCount,
            ["Overdue now"] = await active.CountAsync(l => l.DueOn < today),
            ["Utilization (%)"] = books.Count == 0 ? 0 : (int)Math.Round(100d * outCount / books.Count)
        };
        var period = new Dictionary<string, int>
        {
            ["Borrowings"] = records.Count,
            ["Active readers"] = records.Select(r => r.MemberId).Distinct().Count()
        };
        var sections = new Dictionary<string, Dictionary<string,int>>
        {
            ["Inventory today"] = snapshot,
            ["Selected period"] = period,
            ["Monthly borrowing"] = records.GroupBy(r => r.BorrowedOn.ToString("yyyy-MM")).ToDictionary(g => g.Key, g => g.Count()),
            ["Most borrowed books"] = Counts(records.Select(r => $"{r.Title} ? {r.Author}")),
            ["Popular categories"] = Counts(records.Select(r => r.Category)),
            ["Reader activity"] = Counts(records.Select(r => $"{r.FullName} ? M-{r.MemberId}"))
        };
        return View(new Report(start, end, sections, await desk.Options()));
    }

    private static Dictionary<string,int> Counts(IEnumerable<string> names) =>
        names.GroupBy(n => n).OrderByDescending(g => g.Count()).ToDictionary(g => g.Key, g => g.Count());

    [HttpPost]
    public async Task<IActionResult> Settings(int pickupHours, int renewalDays)
    {
        if (!ModelState.IsValid || pickupHours is < 1 or > 168 || renewalDays is < 1 or > 30) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync();
        var settings = await desk.Options();
        if (settings.Id == 0) db.Settings.Add(settings);
        settings.PickupHours = pickupHours;
        settings.RenewalDays = renewalDays;
        await db.SaveChangesAsync();
        auth.Audit.Add(new() { Actor = User.Identity!.Name!, Action = $"Pickup window {pickupHours}h, renewal {renewalDays}d" });
        await auth.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["Success"] = "Circulation settings saved.";
        return RedirectToAction(nameof(Index));
    }
}

public record Report(DateTime From, DateTime To, Dictionary<string, Dictionary<string,int>> Sections, LibraryOptions Options);
