using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;

namespace LibraryManagement.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;

    public HomeController(ApplicationDbContext context)
    {
        _context = context;
    }

    [Authorize]
    public async Task<IActionResult> Index()
    {
        if (!User.AtDesk())
            return RedirectToAction("Index", "Discover");
        if (User.IsInRole(AuthRoles.Admin)) return RedirectToAction("Index", "Reports");
        return await Desk();
    }

    [Authorize(Policy = "Desk")]
    public async Task<IActionResult> Desk()
    {
        var today = DateTime.Today;
        var model = new DashboardViewModel
        {
            BookCount = await _context.Books.CountAsync(),
            CategoryCount = await _context.Categories.CountAsync(),
            MemberCount = await _context.Members.CountAsync(),
            ActiveLoanCount = await _context.Loans.CountAsync(l => l.ReturnedOn == null),
            OverdueLoanCount = await _context.Loans.CountAsync(l => l.ReturnedOn == null && l.DueOn < today),
            Books = await _context.Books.AsNoTracking()
                .OrderBy(b => b.Title)
                .Select(b => new BookSummary
                {
                    Id = b.Id,
                    Title = b.Title,
                    Author = b.Author,
                    CategoryName = b.Category == null ? "Unassigned" : b.Category.Name,
                    IsAvailable = !b.Loans.Any(l => l.ReturnedOn == null),
                    Description = b.Description,
                    PublishedYear = b.PublishedYear,
                    CoverImagePath = b.CoverImagePath
                })
                .Take(12).ToListAsync(),
            RecentLoans = await _context.Loans.AsNoTracking()
                .OrderByDescending(l => l.BorrowedOn).ThenByDescending(l => l.Id)
                .Select(l => new RecentLoan
                {
                    Id = l.Id,
                    BookTitle = l.Book == null ? "Unknown book" : l.Book.Title,
                    MemberName = l.Member == null ? "Unknown member" : l.Member.FullName,
                    BorrowedOn = l.BorrowedOn,
                    DueOn = l.DueOn,
                    ReturnedOn = l.ReturnedOn,
                    IsOverdue = l.ReturnedOn == null && l.DueOn < today
                })
                .Take(5).ToListAsync()
        };
        return View("Index", model);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        Response.StatusCode = StatusCodes.Status500InternalServerError;
        return View();
    }
}
