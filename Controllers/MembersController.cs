using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Desk")]
public class MembersController : Controller
{
    private readonly ApplicationDbContext _context;

    public MembersController(ApplicationDbContext context) => _context = context;

    public async Task<IActionResult> Index()
    {
        var members = await _context.Members.AsNoTracking()
            .Include(p => p.Loans).OrderBy(p => p.FullName).ToListAsync();
        return View(members);
    }

    public async Task<IActionResult> Details(int id)
    {
        var member = await _context.Members.AsNoTracking()
            .Include(p => p.Loans).ThenInclude(l => l.Book).FirstOrDefaultAsync(p => p.Id == id);
        return member is null ? NotFound() : View(member);
    }

    public IActionResult Create() => View(new Member());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("FullName,Email")] Member member)
    {
        if (!ModelState.IsValid) return View(member);
        member.FullName = member.FullName.Trim();
        member.Email = member.Email.Trim();
        _context.Members.Add(member);
        await _context.SaveChangesAsync();
        TempData["Success"] = "Member added.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var member = await _context.Members.FindAsync(id);
        return member is null ? NotFound() : View(member);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, [Bind("Id,FullName,Email")] Member member)
    {
        if (id != member.Id) return BadRequest();
        var existing = await _context.Members.FindAsync(id);
        if (existing is null) return NotFound();
        if (!ModelState.IsValid) return View(member);
        existing.FullName = member.FullName.Trim();
        existing.Email = member.Email.Trim();
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }
        TempData["Success"] = "Member updated.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(int id)
    {
        var member = await _context.Members.AsNoTracking()
            .Include(p => p.Loans).FirstOrDefaultAsync(p => p.Id == id);
        return member is null ? NotFound() : View(member);
    }

    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id, [FromForm(Name = "Id")] int formId)
    {
        if (formId != id) return BadRequest();
        var member = await _context.Members.Include(p => p.Loans)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (member is null) return NotFound();
        if (await _context.ReaderMemberships.AnyAsync(m => m.MemberId == id))
        {
            ModelState.AddModelError("", "This card belongs to a registered account. Manage access in User management.");
            return View("Delete", member);
        }
        if (member.Loans.Any())
        {
            ModelState.AddModelError(string.Empty, "Return any active loans and remove this member's loan history before deleting the member.");
            return View("Delete", member);
        }
        _context.Members.Remove(member);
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
            ModelState.AddModelError(string.Empty, "Return any active loans and remove this member's loan history before deleting the member.");
            return View("Delete", member);
        }
        TempData["Success"] = "Member deleted.";
        return RedirectToAction(nameof(Index));
    }
}
