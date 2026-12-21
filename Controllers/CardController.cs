using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Reading")]
public class CardController(ApplicationDbContext db, UserManager<ApplicationUser> users) : Controller
{
    public async Task<IActionResult> Index() => View(await db.ReaderMemberships.Include(r => r.Member)
        .SingleOrDefaultAsync(r => r.UserId == users.GetUserId(User)));

    [HttpPost]
    public async Task<IActionResult> Issue()
    {
        var user = await users.GetUserAsync(User);
        if (user?.Email == null) return Challenge();
        await using var tx = await db.Database.BeginTransactionAsync();
        if (!await db.ReaderMemberships.AnyAsync(r => r.UserId == user.Id))
        {
            db.ReaderMemberships.Add(new() { UserId = user.Id, Member = new() { FullName = user.FullName, Email = user.Email } });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Receipt(int id)
    {
        var owner = users.GetUserId(User);
        var loan = await db.Loans.Include(l => l.Book).Include(l => l.Member).SingleOrDefaultAsync(l =>
            l.Id == id && db.ReaderMemberships.Any(m => m.UserId == owner && m.MemberId == l.MemberId));
        return loan == null ? NotFound() : View(loan);
    }
}
