using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Desk")]
public class LoansController(ApplicationDbContext context, Circulation desk) : Controller
{
    private readonly ApplicationDbContext _context = context;

    public async Task<IActionResult> Index()
    {
        var loans = await _context.Loans.AsNoTracking().Include(l => l.Book).Include(l => l.Member)
            .OrderBy(l => l.ReturnedOn != null).ThenBy(l => l.DueOn).ThenByDescending(l => l.Id).ToListAsync();
        return View(loans);
    }

    public async Task<IActionResult> Details(int id)
    {
        var loan = await LoanWithRelationsAsync(id);
        return loan is null ? NotFound() : View(loan);
    }

    public async Task<IActionResult> Create(int? bookId, int? memberId)
    {
        var loan = new Loan { MemberId = memberId ?? 0 };
        if (bookId.HasValue)
        {
            if (!await _context.Books.AnyAsync(b => b.Id == bookId.Value)) return NotFound();
            loan.BookId = bookId.Value;
            if (await _context.Loans.AnyAsync(l => l.BookId == bookId.Value && l.ReturnedOn == null))
                ModelState.AddModelError(nameof(Loan.BookId), "This book is already on loan. Choose an available book.");
        }
        await PopulateChoicesAsync(loan.BookId, memberId);
        return View(loan);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("BookId,MemberId,BorrowedOn,DueOn")] Loan loan)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();
        await ValidateNewLoanAsync(loan);
        if (ModelState.IsValid && !await desk.Checkout(loan.BookId, await desk.Owner(loan.MemberId), loan.DueOn))
            ModelState.AddModelError("", "Reserved for another reader or inactive membership.");
        if (ModelState.IsValid)
        {
            loan.BorrowedOn = loan.BorrowedOn.Date;
            loan.DueOn = loan.DueOn.Date;
            _context.Loans.Add(loan);
            try
            {
                await _context.SaveChangesAsync();
                await tx.CommitAsync();
                TempData["Success"] = "Loan recorded. The book is now on loan.";
                return RedirectToAction(nameof(Details), new { id = loan.Id });
            }
            catch (DbUpdateException exception) when (DatabaseErrors.IsUniqueViolation(exception))
            {
                ModelState.AddModelError(nameof(Loan.BookId), "This book was borrowed by someone else. Choose an available book.");
            }
            catch (DbUpdateException exception) when (DatabaseErrors.IsForeignKeyViolation(exception))
            {
                await ValidateNewLoanAsync(loan);
                if (ModelState.IsValid)
                    ModelState.AddModelError(string.Empty, "The book or member changed. Choose an existing book and member, then try again.");
            }
        }
        await PopulateChoicesAsync(loan.BookId, loan.MemberId);
        return View(loan);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var loan = await LoanWithRelationsAsync(id);
        if (loan is null) return NotFound();
        if (loan.ReturnedOn.HasValue)
            ModelState.AddModelError(string.Empty, "Returned loans cannot be edited. Their dates remain part of the loan history.");
        return View(loan);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, [FromForm(Name = "Id")] int formId)
    {
        if (id != formId) return BadRequest();
        var loan = await _context.Loans.Include(l => l.Book).Include(l => l.Member).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (loan.ReturnedOn.HasValue)
        {
            ModelState.AddModelError(string.Empty, "Returned loans cannot be edited. Their dates remain part of the loan history.");
            return View(loan);
        }

        // Only these two dates are accepted; the book, member and return date stay unchanged.
        if (!await TryUpdateModelAsync(loan, string.Empty, l => l.BorrowedOn, l => l.DueOn))
            return View(loan);

        var borrowedOn = loan.BorrowedOn.Date;
        var dueOn = loan.DueOn.Date;
        // The predicate also prevents an edit if another request just returned the book.
        var changed = await _context.Loans.Where(l => l.Id == id && l.ReturnedOn == null)
            .ExecuteUpdateAsync(update => update.SetProperty(l => l.BorrowedOn, borrowedOn).SetProperty(l => l.DueOn, dueOn));
        if (changed == 0)
        {
            var current = await LoanWithRelationsAsync(id);
            if (current is null) return NotFound();
            ModelState.Clear();
            ModelState.AddModelError(string.Empty, "This loan has just been returned and can no longer be edited.");
            return View(current);
        }

        TempData["Success"] = "Loan dates updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Return(int id)
    {
        var loan = await LoanWithRelationsAsync(id);
        return loan is null ? NotFound() : View(loan);
    }

    [HttpPost, ActionName("Return"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ReturnConfirmed([FromRoute] int id, [FromForm(Name = "Id")] int formId)
    {
        if (id != formId) return BadRequest();
        if (!await _context.Loans.AnyAsync(l => l.Id == id)) return NotFound();

        await using var tx = await _context.Database.BeginTransactionAsync();
        var loan = await _context.Loans.Include(l => l.Book).SingleOrDefaultAsync(l => l.Id == id);
        if (loan == null) return NotFound();
        if (loan.ReturnedOn == null)
        {
            loan.ReturnedOn = DateTime.Today;
            loan.RenewalRequested = false;
            desk.Tell(await desk.Owner(loan.MemberId), $"Returned {loan.Book!.Title} on {loan.ReturnedOn:d MMM yyyy}.");
            await _context.SaveChangesAsync();
            await desk.Allocate(loan.BookId);
            await _context.SaveChangesAsync();
        }
        await tx.CommitAsync();
        if (!await _context.Loans.AnyAsync(l => l.Id == id)) return NotFound();
        TempData["Success"] = "Return confirmed. The loan's return date is recorded.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var loan = await LoanWithRelationsAsync(id);
        return loan is null ? NotFound() : View(loan);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id, [FromForm(Name = "Id")] int formId)
    {
        if (id != formId) return BadRequest();
        var loan = await _context.Loans.Include(l => l.Book).Include(l => l.Member).FirstOrDefaultAsync(l => l.Id == id);
        if (loan is null) return NotFound();
        if (!loan.ReturnedOn.HasValue)
        {
            ModelState.AddModelError(string.Empty, "Return this book before deleting its loan history.");
            return View("Delete", loan);
        }

        _context.Loans.Remove(loan);
        try
        {
            await _context.SaveChangesAsync();
            TempData["Success"] = "Loan history deleted.";
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
    }

    [HttpPost]
    public async Task<IActionResult> Remind(int id, bool fromList = false)
    {
        var memberId = await _context.Loans.Where(l => l.Id == id).Select(l => (int?)l.MemberId).SingleOrDefaultAsync();
        if (memberId == null) return NotFound();
        await SendReminders(memberId.Value, id);
        return fromList ? Redirect(Url.Action(nameof(Index)) + "#late") : RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> RemindMember(int id)
    {
        if (!await _context.Members.AnyAsync(m => m.Id == id)) return NotFound();
        await SendReminders(id, null);
        return RedirectToAction("Details", "Members", new { id });
    }

    private async Task SendReminders(int memberId, int? loanId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var today = DateTime.Today;
        var loans = await _context.Loans.Include(l => l.Book)
            .Where(l => l.MemberId == memberId && l.ReturnedOn == null && l.DueOn < today &&
                (!loanId.HasValue || l.Id == loanId.Value)).ToListAsync();
        if (loans.Count == 0)
        {
            TempData["Error"] = "There are no overdue loans to remind this member about.";
            return;
        }

        var recipient = await desk.Owner(memberId);
        if (recipient == null || !await desk.Eligible(recipient))
        {
            TempData["Error"] = "This member needs a linked, active Reader account to receive reminders.";
            return;
        }

        var count = 0;
        foreach (var loan in loans)
        {
            var key = $"staff-reminder-{loan.Id}-{today:yyyyMMdd}";
            if (await _context.Notices.AnyAsync(n => n.UserId == recipient && n.EventKey == key)) continue;
            desk.Tell(recipient, $"Return reminder: {loan.Book!.Title} was due on {loan.DueOn:d MMM yyyy}. Please bring it back to the library.", key);
            count++;
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        if (count == 0)
            TempData["Error"] = "A reminder has already been sent today for the selected overdue loans.";
        else
            TempData["Success"] = count == 1 ? "Return reminder sent." : $"{count} return reminders sent.";
    }

    private async Task ValidateNewLoanAsync(Loan loan)
    {
        if (loan.BookId > 0)
        {
            if (!await _context.Books.AnyAsync(b => b.Id == loan.BookId))
                ModelState.AddModelError(nameof(Loan.BookId), "The selected book no longer exists. Choose another book.");
            else if (await _context.Loans.AnyAsync(l => l.BookId == loan.BookId && l.ReturnedOn == null))
                ModelState.AddModelError(nameof(Loan.BookId), "This book is already on loan. Choose an available book.");
        }
        if (loan.MemberId > 0 && !await _context.Members.AnyAsync(m => m.Id == loan.MemberId))
            ModelState.AddModelError(nameof(Loan.MemberId), "The selected member no longer exists. Choose another member.");
    }

    private async Task PopulateChoicesAsync(int? bookId = null, int? memberId = null)
    {
        var books = await _context.Books.AsNoTracking().Where(b => !b.Loans.Any(l => l.ReturnedOn == null))
            .OrderBy(b => b.Title).Select(b => new { b.Id, Label = b.Title + " - " + b.Author }).ToListAsync();
        var members = await _context.Members.AsNoTracking().OrderBy(m => m.FullName).ToListAsync();
        ViewBag.BookId = new SelectList(books, "Id", "Label", bookId);
        ViewBag.MemberId = new SelectList(members, "Id", "FullName", memberId);
        ViewBag.HasAvailableBooks = books.Count > 0;
        ViewBag.HasMembers = members.Count > 0;
    }

    private Task<Loan?> LoanWithRelationsAsync(int id) => _context.Loans.AsNoTracking()
        .Include(l => l.Book).Include(l => l.Member).FirstOrDefaultAsync(l => l.Id == id);
}
