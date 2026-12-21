using System.Security.Claims;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Reading")]
public class ShelfController(ApplicationDbContext db, Circulation desk) : Controller
{
    private string Me => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index()
    {
        ViewBag.Goal = await db.Goals.FindAsync(Me, DateTime.Today.Year) ?? new ReadingGoal { UserId = Me, Target = 12 };
        ViewBag.Categories = await db.Categories.OrderBy(c => c.Name).ToListAsync();
        return View(await db.Readings.Include(r => r.Book).ThenInclude(b => b.Category)
            .Where(r => r.UserId == Me).OrderByDescending(r => r.Finished).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Goal(int target, int? category)
    {
        if (!ModelState.IsValid || target is < 1 or > 1000 ||
            category.HasValue && !await db.Categories.AnyAsync(c => c.Id == category)) return BadRequest();
        await using var tx = await db.Database.BeginTransactionAsync();
        var year = DateTime.Today.Year;
        var goal = await db.Goals.FindAsync(Me, year);
        if (goal == null) db.Goals.Add(goal = new() { UserId = Me, Year = year });
        goal.Target = target;
        goal.CategoryId = category;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Save(int id, int progress, bool favorite, int stars, string? review)
    {
        if (!ModelState.IsValid || progress is < 0 or > 100 || stars is < 0 or > 5 ||
            review?.Length > 800 || (review != null && stars == 0)) return BadRequest("Choose a rating for your review.");
        await using var tx = await db.Database.BeginTransactionAsync();
        if (!await db.Books.AnyAsync(b => b.Id == id)) return NotFound();
        var item = await db.Readings.FindAsync(Me, id);
        if (item == null) db.Readings.Add(item = new() { UserId = Me, BookId = id });
        if (progress == 100 && item.Finished == null) item.Finished = DateTime.Today;
        if (progress < 100) item.Finished = null;
        item.Progress = progress;
        item.Favorite = favorite;
        item.Stars = stars;
        item.Review = review?.Trim();
        await db.SaveChangesAsync();
        var today = DateTime.Today;
        var completed = db.Readings.Where(r => r.UserId == Me && r.Finished != null);
        var total = await completed.CountAsync();
        var month = await completed.CountAsync(r => r.Finished >= new DateTime(today.Year, today.Month, 1));
        if (total is 1 or 5 or 10 or 25 or 50)
            await Award($"badge-{total}", $"Badge unlocked ? {total} books finished!");
        if (month >= 2) await Award($"challenge-{today:yyyyMM}", $"Monthly challenge complete ? {today:MMMM}!");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        TempData["Success"] = "Bookshelf updated.";
        return RedirectToAction(nameof(Index));
    }

    private async Task Award(string key, string message)
    {
        if (!await db.Notices.AnyAsync(n => n.UserId == Me && n.EventKey == key)) desk.Tell(Me, message, key);
    }

    [HttpPost]
    public async Task<IActionResult> Remove(int id)
    {
        await db.Readings.Where(r => r.UserId == Me && r.BookId == id).ExecuteDeleteAsync();
        return RedirectToAction(nameof(Index));
    }
}
