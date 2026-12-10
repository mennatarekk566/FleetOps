using FleetOps.Data;
using FleetOps.Models;
using FleetOps.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Controllers;

[Authorize(Roles = FleetRoles.StaffRoles)]
public class CustomersController : Controller
{
    private readonly ApplicationDbContext _context;

    public CustomersController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET /Customers
    public async Task<IActionResult> Index(string? search)
    {
        var customers = _context.Customers.AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            customers = customers.Where(c =>
                c.FullName.Contains(text) ||
                c.PhoneNumber.Contains(text) ||
                (c.Email != null && c.Email.Contains(text)));
        }

        ViewData["Search"] = search;

        return View(await customers
            .OrderBy(c => c.FullName)
            .ToListAsync());
    }

    // GET /Customers/Details/5
    public async Task<IActionResult> Details(int id)
    {
        var customer = await _context.Customers
            .Include(c => c.Deliveries)
            .FirstOrDefaultAsync(c => c.CustomerId == id);

        if (customer == null) return NotFound();

        return View(customer);
    }

    // GET /Customers/Create
    [HttpGet]
    public IActionResult Create()
    {
        return View(new Customer());
    }

    // POST /Customers/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("FullName,PhoneNumber,Email,Address")] Customer customer)
    {
        if (!ModelState.IsValid) return View(customer);

        customer.FullName = customer.FullName.Trim();
        customer.PhoneNumber = customer.PhoneNumber.Trim();
        customer.Email = string.IsNullOrWhiteSpace(customer.Email) ? null : customer.Email.Trim();
        customer.Address = customer.Address.Trim();
        customer.CreatedAt = DateTime.UtcNow;

        _context.Customers.Add(customer);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Customer added.";
        return RedirectToAction(nameof(Details), new { id = customer.CustomerId });
    }

    // GET /Customers/Edit/5
    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var customer = await _context.Customers.FirstOrDefaultAsync(c => c.CustomerId == id);
        if (customer == null) return NotFound();

        return View(customer);
    }

    // POST /Customers/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        [Bind("CustomerId,FullName,PhoneNumber,Email,Address")] Customer customer)
    {
        if (id != customer.CustomerId) return NotFound();

        var saved = await _context.Customers.FirstOrDefaultAsync(c => c.CustomerId == id);
        if (saved == null) return NotFound();

        if (!ModelState.IsValid) return View(customer);

        saved.FullName = customer.FullName.Trim();
        saved.PhoneNumber = customer.PhoneNumber.Trim();
        saved.Email = string.IsNullOrWhiteSpace(customer.Email) ? null : customer.Email.Trim();
        saved.Address = customer.Address.Trim();

        await _context.SaveChangesAsync();

        TempData["Success"] = "Customer updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST /Customers/Delete/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var customer = await _context.Customers
            .Include(c => c.Deliveries)
            .FirstOrDefaultAsync(c => c.CustomerId == id);
        if (customer == null) return NotFound();

        if (customer.Deliveries.Count > 0)
        {
            TempData["Error"] = "This customer has deliveries, so the record cannot be deleted.";
            return RedirectToAction(nameof(Details), new { id });
        }

        try
        {
            _context.Customers.Remove(customer);
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "This customer is still used elsewhere (a login account or a payment), so the record cannot be deleted.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["Success"] = "Customer deleted.";
        return RedirectToAction(nameof(Index));
    }
}
