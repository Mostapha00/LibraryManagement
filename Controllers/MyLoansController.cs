using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Reading")]
public class MyLoansController(Circulation desk, ApplicationDbContext context, UserManager<ApplicationUser> users) : Controller
{
    private readonly ApplicationDbContext _context = context;
    private readonly UserManager<ApplicationUser> _users = users;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var userId = _users.GetUserId(User);
        if (userId is null) return Challenge();

        var loans = await _context.Loans.AsNoTracking()
            .Where(loan => _context.ReaderMemberships.Any(m => m.UserId == userId && m.MemberId == loan.MemberId))
            .Include(loan => loan.Book).ThenInclude(book => book!.Category)
            .OrderBy(loan => loan.ReturnedOn != null).ThenBy(loan => loan.DueOn)
            .ThenByDescending(loan => loan.Id).ToListAsync();
        return View(loans);
    }

    [HttpGet]
    public async Task<IActionResult> Borrow(int bookId)
    {
        var userId = _users.GetUserId(User);
        if (userId is null) return Challenge();
        var model = await BorrowModelAsync(bookId, userId);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ActionName("Borrow"), ValidateAntiForgeryToken]
    public async Task<IActionResult> BorrowConfirmed([FromForm] int bookId)
    {
        if (!ModelState.IsValid || bookId <= 0) return BadRequest();
        var user = await _users.GetUserAsync(User);
        if (user?.Email is null) return Challenge();

        // A first borrow may race with another first borrow from this account.
        // Retry once using the winning membership; each attempt is all-or-nothing.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            var membership = await _context.ReaderMemberships.Include(m => m.Member)
                .SingleOrDefaultAsync(m => m.UserId == user.Id);
            var book = await BookWithAvailabilityAsync(bookId);
            if (book is null) return NotFound();
            if (!book.IsAvailable)
            {
                if (membership is not null && book.Loans.Any(l => l.MemberId == membership.MemberId))
                {
                    TempData["Success"] = "This book is already in your loans.";
                    return RedirectToAction(nameof(Index));
                }
                ModelState.AddModelError(string.Empty, "This book is already on loan. Choose an available book.");
                return View("Borrow", CreateBorrowModel(book, false));
            }

            if (!await desk.Checkout(bookId, user.Id, DateTime.Today.AddDays(BorrowBookViewModel.LoanPeriodDays)))
            {
                ModelState.AddModelError("", "This copy is reserved for another reader or your account is ineligible.");
                return View("Borrow", CreateBorrowModel(book, false));
            }
            var creatingMembership = membership is null;
            if (membership is null)
            {
                membership = new ReaderMembership
                {
                    UserId = user.Id,
                    Member = new Member { FullName = user.FullName, Email = user.Email }
                };
                _context.ReaderMemberships.Add(membership);
            }

            var today = DateTime.Today;
            _context.Loans.Add(new Loan
            {
                BookId = bookId,
                Member = membership.Member,
                BorrowedOn = today,
                DueOn = today.AddDays(BorrowBookViewModel.LoanPeriodDays)
            });

            try
            {
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                TempData["Success"] = $"Book borrowed. Please return it by {today.AddDays(BorrowBookViewModel.LoanPeriodDays):d MMM yyyy}.";
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException error) when (DatabaseErrors.IsUniqueViolation(error))
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                var current = await BorrowModelAsync(bookId, user.Id);
                if (current is null) return NotFound();
                if (current.AlreadyBorrowedByYou)
                {
                    TempData["Success"] = "This book is already in your loans.";
                    return RedirectToAction(nameof(Index));
                }
                if (attempt == 0 && creatingMembership && current.Book.IsAvailable &&
                    await _context.ReaderMemberships.AnyAsync(m => m.UserId == user.Id))
                    continue;

                ModelState.AddModelError(string.Empty, current.Book.IsAvailable
                    ? "Your library membership changed. Please confirm borrowing again."
                    : "This book was just borrowed by someone else. Choose an available book.");
                return View("Borrow", current);
            }
            catch (DbUpdateException error) when (DatabaseErrors.IsForeignKeyViolation(error))
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();
                var current = await BorrowModelAsync(bookId, user.Id);
                if (current is null) return NotFound();
                ModelState.AddModelError(string.Empty, "The book or membership changed. Please confirm borrowing again.");
                return View("Borrow", current);
            }
        }

        throw new InvalidOperationException("The borrowing attempt did not produce a result.");
    }

    private Task<Book?> BookWithAvailabilityAsync(int bookId) => _context.Books.AsNoTracking()
        .Include(book => book.Category).Include(book => book.Loans.Where(loan => loan.ReturnedOn == null))
        .SingleOrDefaultAsync(book => book.Id == bookId);

    private async Task<BorrowBookViewModel?> BorrowModelAsync(int bookId, string userId)
    {
        var book = await BookWithAvailabilityAsync(bookId);
        if (book is null) return null;
        var memberId = await _context.ReaderMemberships.Where(m => m.UserId == userId)
            .Select(m => (int?)m.MemberId).SingleOrDefaultAsync();
        return CreateBorrowModel(book, memberId.HasValue && book.Loans.Any(l => l.MemberId == memberId.Value));
    }

    private static BorrowBookViewModel CreateBorrowModel(Book book, bool alreadyBorrowedByYou) => new()
    {
        Book = book,
        BorrowedOn = DateTime.Today,
        AlreadyBorrowedByYou = alreadyBorrowedByYou
    };
}
