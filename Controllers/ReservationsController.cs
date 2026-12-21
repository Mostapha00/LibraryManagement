using System.Security.Claims;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize]
public class ReservationsController(ApplicationDbContext db, Circulation desk, AuthenticationDbContext auth) : Controller
{
    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index()
    {
        var queue = await db.Holds.Include(h => h.Book).OrderBy(h => h.Id).ToListAsync();
        ViewBag.Positions = queue.GroupBy(h => h.BookId).SelectMany(g => g.Select((h,i) => (h.Id, Position:i+1)))
            .ToDictionary(x => x.Id, x => x.Position);
        if (User.AtDesk())
        {
            var ids = queue.Select(h => h.UserId).ToList();
            ViewBag.Readers = await auth.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email);
            ViewBag.Requests = await db.Loans.Include(l => l.Book).Include(l => l.Member)
                .Where(l => l.RenewalRequested && l.ReturnedOn == null).ToListAsync();
        }
        return View(queue.Where(h => User.AtDesk() || h.UserId == Me).ToList());
    }

    [HttpPost, Authorize(Policy = "Reading")]
    public async Task<IActionResult> Reserve(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var active = await db.Loans.SingleOrDefaultAsync(l => l.BookId == id && l.ReturnedOn == null);
        var queue = db.Holds.Where(h => h.BookId == id);
        if ((active == null && !await queue.AnyAsync()) || (active != null && await desk.Owner(active.MemberId) == Me)
            || await queue.AnyAsync(h => h.UserId == Me))
            return Fail("Only unavailable copies you have not borrowed or reserved can be reserved.");
        db.Holds.Add(new() { UserId = Me, BookId = id });
        await db.SaveChangesAsync();
        await desk.Allocate(id);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var hold = await db.Holds.FindAsync(id);
        if (hold == null || (!User.AtDesk() && hold.UserId != Me)) return NotFound();
        desk.Tell(hold.UserId, $"Reservation cancelled for copy B-{hold.BookId}.");
        db.Holds.Remove(hold);
        await db.SaveChangesAsync();
        await desk.Allocate(hold.BookId);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Policy = "Reading")]
    public async Task<IActionResult> Renew(int id)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var loan = await db.Loans.FindAsync(id);
        if (loan == null || await desk.Owner(loan.MemberId) != Me) return NotFound();
        if (loan.ReturnedOn != null || loan.Renewed || loan.IsOverdue || loan.RenewalRequested ||
            await db.Holds.AnyAsync(h => h.BookId == loan.BookId)) return Fail("This loan cannot be renewed.");
        loan.RenewalRequested = true;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction("Index", "MyLoans");
    }

    [HttpPost, Authorize(Policy = "Desk")]
    public async Task<IActionResult> Decide(int id, bool approve)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var loan = await db.Loans.Include(l => l.Book).SingleOrDefaultAsync(l => l.Id == id);
        if (loan == null || !loan.RenewalRequested || loan.ReturnedOn != null) return NotFound();
        if (approve && (loan.IsOverdue || await db.Holds.AnyAsync(h => h.BookId == loan.BookId)))
            return Fail("Cannot extend an overdue or reserved copy.");
        loan.RenewalRequested = false;
        loan.Renewed = approve;
        if (approve) loan.DueOn = loan.DueOn.AddDays((await desk.Options()).RenewalDays);
        desk.Tell(await desk.Owner(loan.MemberId), $"{loan.Book!.Title} renewal {(approve ? "approved" : "declined")}. Due {loan.DueOn:d MMM yyyy}.");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    private IActionResult Fail(string message)
    {
        TempData["Error"] = message;
        return RedirectToAction(nameof(Index));
    }
}
