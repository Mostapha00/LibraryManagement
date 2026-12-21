using System.Security.Claims;
using LibraryManagement.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Reading")]
public class InboxController(ApplicationDbContext db) : Controller
{
    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public async Task<IActionResult> Index() => View(await db.Notices.Where(n => n.UserId == Me)
        .OrderByDescending(n => n.Id).ToListAsync());

    [HttpPost]
    public async Task<IActionResult> Read(int id)
    {
        await db.Notices.Where(n => n.Id == id && n.UserId == Me).ExecuteUpdateAsync(x => x.SetProperty(n => n.Seen, true));
        return RedirectToAction(nameof(Index));
    }
}
