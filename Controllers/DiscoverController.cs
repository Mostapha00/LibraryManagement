using System.Security.Claims;
using LibraryManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Reading")]
public class DiscoverController(Discovery discovery, ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? mood) =>
        View(await discovery.Browse(User.FindFirstValue(ClaimTypes.NameIdentifier)!, mood));

    public async Task<IActionResult> Surprise()
    {
        var ids = await db.Books.Where(b => !b.Loans.Any(l => l.ReturnedOn == null) &&
            !db.Holds.Any(h => h.BookId == b.Id)).Select(b => b.Id).ToListAsync();
        if (ids.Count == 0)
        {
            TempData["Error"] = "No copies are available right now.";
            return RedirectToAction(nameof(Index));
        }
        return RedirectToAction("Details", "Books", new { id = ids[Random.Shared.Next(ids.Count)] });
    }
}
