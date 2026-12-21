using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;

namespace LibraryManagement.Controllers;

public class CategoriesController : Controller
{
    private readonly ApplicationDbContext _context;

    public CategoriesController(ApplicationDbContext context) => _context = context;

    [Authorize]
    public async Task<IActionResult> Index()
    {
        var categories = await _context.Categories.AsNoTracking()
            .Include(p => p.Books).OrderBy(p => p.Name).ToListAsync();
        return View(categories);
    }

    [Authorize]
    public async Task<IActionResult> Details(int id)
    {
        var category = await _context.Categories.AsNoTracking().AsSplitQuery()
            .Include(p => p.Books).ThenInclude(b => b.Loans.Where(l => l.ReturnedOn == null))
            .FirstOrDefaultAsync(p => p.Id == id);
        return category is null ? NotFound() : View(category);
    }

    public IActionResult Create() => View(new Category());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("Name,Description")] Category category)
    {
        await CheckNameAsync(category);
        if (!ModelState.IsValid) return View(category);
        category.Name = category.Name.Trim();
        category.Description = category.Description?.Trim();
        _context.Categories.Add(category);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException error) when (DatabaseErrors.IsUniqueViolation(error))
        {
            ModelState.AddModelError(nameof(Category.Name), "A category with this name already exists.");
            return View(category);
        }
        TempData["Success"] = "Category added.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var category = await _context.Categories.FindAsync(id);
        return category is null ? NotFound() : View(category);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, [Bind("Id,Name,Description")] Category category)
    {
        if (id != category.Id) return BadRequest();
        var existing = await _context.Categories.FindAsync(id);
        if (existing is null) return NotFound();
        await CheckNameAsync(category);
        if (!ModelState.IsValid) return View(category);
        existing.Name = category.Name.Trim();
        existing.Description = category.Description?.Trim();
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
        catch (DbUpdateException error) when (DatabaseErrors.IsUniqueViolation(error))
        {
            ModelState.AddModelError(nameof(Category.Name), "A category with this name already exists.");
            return View(category);
        }
        TempData["Success"] = "Category updated.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var category = await _context.Categories.AsNoTracking().AsSplitQuery()
            .Include(p => p.Books).FirstOrDefaultAsync(p => p.Id == id);
        return category is null ? NotFound() : View(category);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id, [FromForm(Name = "Id")] int formId)
    {
        if (formId != id) return BadRequest();
        var category = await _context.Categories.Include(p => p.Books)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (category is null) return NotFound();
        if (category.Books.Any())
        {
            ModelState.AddModelError(string.Empty, "Move or remove the books in this category before deleting it.");
            return View("Delete", category);
        }
        _context.Categories.Remove(category);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
        catch (DbUpdateException error) when (DatabaseErrors.IsForeignKeyViolation(error))
        {
            ModelState.AddModelError(string.Empty, "Move or remove the books in this category before deleting it.");
            return View("Delete", category);
        }
        TempData["Success"] = "Category deleted.";
        return RedirectToAction(nameof(Index));
    }

    private async Task CheckNameAsync(Category category)
    {
        var name = category.Name?.Trim().ToLower() ?? string.Empty;
        if (name.Length > 0 && await _context.Categories.AnyAsync(c => c.Id != category.Id && c.Name.ToLower() == name))
            ModelState.AddModelError(nameof(Category.Name), "A category with this name already exists.");
    }
}
