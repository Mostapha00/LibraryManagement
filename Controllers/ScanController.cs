using LibraryManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Desk")]
public class ScanController(ApplicationDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? book, string? member)
    {
        if (book != null)
        {
            var id = Parse(book, "B-");
            var copy = await db.Books.Include(b => b.Loans.Where(l => l.ReturnedOn == null)).SingleOrDefaultAsync(b => b.Id == id);
            if (copy == null) ModelState.AddModelError("", "Unknown copy code.");
            ViewBag.Copy = copy;
        }
        if (member != null)
        {
            var id = Parse(member, "M-");
            ViewBag.Borrower = await db.Members.FindAsync(id);
            if (ViewBag.Borrower == null) ModelState.AddModelError("", "Unknown member code.");
        }
        return View();
    }

    private static int Parse(string value, string prefix) =>
        value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && int.TryParse(value[2..], out var id) ? id : -1;
}
