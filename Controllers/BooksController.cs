using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;

namespace LibraryManagement.Controllers;

public class BooksController : Controller
{
    // A little above the 5 MB photo limit, so the form fields still fit beside the file.
    private const long UploadRequestLimit = CoverImageStore.MaxBytes + 1024 * 1024;

    private readonly ApplicationDbContext _context;
    private readonly CoverImageStore _covers;

    public BooksController(ApplicationDbContext context, CoverImageStore covers)
    {
        _context = context;
        _covers = covers;
    }

    [Authorize]
    public async Task<IActionResult> Index(string? q, int? categoryId, bool availableOnly = false)
    {
        IQueryable<Book> query = _context.Books.AsNoTracking()
            .Include(b => b.Category).Include(b => b.Loans.Where(l => l.ReturnedOn == null));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var search = q.Trim().ToLowerInvariant();
            query = query.Where(b => b.Title.ToLower().Contains(search) || b.Author.ToLower().Contains(search) || (b.Tags ?? "").ToLower().Contains(search) || (b.Isbn ?? "").Contains(search) || b.Language.ToLower().Contains(search));
        }
        if (categoryId.HasValue)
            query = query.Where(b => b.CategoryId == categoryId.Value);
        if (availableOnly)
            query = query.Where(b => !b.Loans.Any(l => l.ReturnedOn == null));

        ViewBag.SearchQuery = q?.Trim();
        ViewBag.AvailableOnly = availableOnly;
        await PopulateCategoriesAsync(categoryId);
        return View(await query.OrderBy(b => b.Title).ToListAsync());
    }

    [Authorize]
    public async Task<IActionResult> Details(int id)
    {
        IQueryable<Book> query = _context.Books.AsNoTracking().Include(b => b.Category);
        query = User.AtDesk()
            ? query.Include(b => b.Loans).ThenInclude(l => l.Member)
            : query.Include(b => b.Loans.Where(l => l.ReturnedOn == null));
        var book = await query.FirstOrDefaultAsync(b => b.Id == id);
        ViewBag.Held = await _context.Holds.AnyAsync(h => h.BookId == id);
        return book is null ? NotFound() : View(book);
    }

    public async Task<IActionResult> Create()
    {
        await PopulateCategoriesAsync();
        return View(new Book());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(UploadRequestLimit)]
    public async Task<IActionResult> Create(
        [Bind("Title,Author,Description,Isbn,PublishedYear,Language,Tags,CategoryId")] Book book,
        IFormFile? coverPhoto)
    {
        await ValidateCategoryAsync(book.CategoryId);
        CheckCoverPhoto(coverPhoto);
        if (ModelState.IsValid)
        {
            if (coverPhoto is not null) book.CoverImagePath = await _covers.SaveAsync(coverPhoto);
            _context.Books.Add(book);
            try
            {
                await _context.SaveChangesAsync();
                TempData["Success"] = "Book added to the catalogue.";
                return RedirectToAction(nameof(Details), new { id = book.Id });
            }
            catch (DbUpdateException exception) when (DatabaseErrors.IsForeignKeyViolation(exception))
            {
                ModelState.AddModelError(nameof(Book.CategoryId), "The selected category changed. Choose an existing category and try again.");
                _covers.Delete(book.CoverImagePath);
                book.CoverImagePath = null;
            }
        }
        await PopulateCategoriesAsync(book.CategoryId);
        return View(book);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var book = await _context.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id);
        if (book is null) return NotFound();
        await PopulateCategoriesAsync(book.CategoryId);
        return View(book);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(UploadRequestLimit)]
    public async Task<IActionResult> Edit([FromRoute] int id,
        [Bind("Id,Title,Author,Description,Isbn,PublishedYear,Language,Tags,CategoryId")] Book book,
        IFormFile? coverPhoto, bool removeCoverPhoto = false)
    {
        if (id != book.Id) return BadRequest();
        var existing = await _context.Books.FindAsync(id);
        if (existing is null) return NotFound();

        var oldCover = existing.CoverImagePath;
        book.CoverImagePath = oldCover; // the form never posts this; keep it for the preview
        await ValidateCategoryAsync(book.CategoryId);
        CheckCoverPhoto(coverPhoto);
        if (ModelState.IsValid)
        {
            existing.Title = book.Title;
            existing.Author = book.Author;
            existing.Description = book.Description;
            existing.Isbn = book.Isbn;
            existing.PublishedYear = book.PublishedYear;
            existing.Language = book.Language;
            existing.Tags = book.Tags;
            existing.CategoryId = book.CategoryId;
            string? newCover = null;
            if (coverPhoto is not null) existing.CoverImagePath = newCover = await _covers.SaveAsync(coverPhoto);
            else if (removeCoverPhoto) existing.CoverImagePath = null;
            try
            {
                await _context.SaveChangesAsync();
                if (existing.CoverImagePath != oldCover) _covers.Delete(oldCover);
                TempData["Success"] = "Book details updated.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (DbUpdateConcurrencyException)
            {
                _covers.Delete(newCover);
                if (!await _context.Books.AnyAsync(b => b.Id == id)) return NotFound();
                throw;
            }
            catch (DbUpdateException exception) when (DatabaseErrors.IsForeignKeyViolation(exception))
            {
                _covers.Delete(newCover);
                ModelState.AddModelError(nameof(Book.CategoryId), "The selected category changed. Choose an existing category and try again.");
            }
        }
        await PopulateCategoriesAsync(book.CategoryId);
        return View(book);
    }

    public async Task<IActionResult> Delete(int id)
    {
        var book = await BookForDeleteAsync(id);
        ViewBag.Held = await _context.Holds.AnyAsync(h => h.BookId == id);
        return book is null ? NotFound() : View(book);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id, [FromForm(Name = "Id")] int formId)
    {
        if (id != formId) return BadRequest();
        var book = await _context.Books.FindAsync(id);
        if (book is null) return NotFound();
        if (await _context.Loans.AnyAsync(l => l.BookId == id))
        {
            ModelState.AddModelError(string.Empty, "This book has loan history. Return active loans and deliberately delete their history before removing the book.");
            var current = await BookForDeleteAsync(id);
            return current is null ? NotFound() : View("Delete", current);
        }

        _context.Books.Remove(book);
        try
        {
            await _context.SaveChangesAsync();
            _covers.Delete(book.CoverImagePath);
            TempData["Success"] = "Book deleted.";
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
        catch (DbUpdateException exception) when (DatabaseErrors.IsForeignKeyViolation(exception))
        {
            ModelState.AddModelError(string.Empty, "A loan was added to this book. Keep the book until its loan history has been removed.");
            var current = await BookForDeleteAsync(id);
            return current is null ? NotFound() : View("Delete", current);
        }
    }

    private void CheckCoverPhoto(IFormFile? coverPhoto)
    {
        var problem = coverPhoto is null ? null : CoverImageStore.Check(coverPhoto);
        if (problem is not null) ModelState.AddModelError("coverPhoto", problem);
    }

    private async Task ValidateCategoryAsync(int categoryId)
    {
        if (categoryId > 0 && !await _context.Categories.AnyAsync(c => c.Id == categoryId))
            ModelState.AddModelError(nameof(Book.CategoryId), "The selected category no longer exists. Choose another category.");
    }

    private async Task PopulateCategoriesAsync(int? selectedId = null)
    {
        ViewBag.CategoryId = new SelectList(await _context.Categories.AsNoTracking()
            .OrderBy(c => c.Name).ToListAsync(), "Id", "Name", selectedId);
    }

    private Task<Book?> BookForDeleteAsync(int id) => _context.Books.AsNoTracking()
        .Include(b => b.Category).Include(b => b.Loans).FirstOrDefaultAsync(b => b.Id == id);
}
