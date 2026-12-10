using System.Security.Claims;
using FleetOps.Data;
using FleetOps.Helpers;
using FleetOps.Models;
using FleetOps.Models.ViewModels;
using FleetOps.Security;
using FleetOps.Services.Deliveries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Controllers;

[Authorize(Roles = FleetRoles.StaffRoles)]
public class DeliveriesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IDeliveryService _deliveries;

    public DeliveriesController(ApplicationDbContext context, IDeliveryService deliveries)
    {
        _context = context;
        _deliveries = deliveries;
    }

    // GET /Deliveries
    public async Task<IActionResult> Index(string? search, DeliveryStatus? status)
    {
        ViewData["Search"] = search;
        ViewData["Status"] = status;

        return View(await _deliveries.GetAllAsync(search, status));
    }

    // GET /Deliveries/Details/5
    public async Task<IActionResult> Details(int id)
    {
        var delivery = await _deliveries.GetByIdAsync(id);
        if (delivery == null) return NotFound();

        ViewData["NextStatuses"] = _deliveries.GetAllowedNextStatuses(delivery.Status);
        return View(delivery);
    }

    private async Task LoadCustomersAsync()
    {
        ViewBag.Customers = new SelectList(
            await _deliveries.GetCustomersAsync(),
            "CustomerId",
            "FullName");
    }

    // GET /Deliveries/Create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadCustomersAsync();
        return View(new StaffCreateDeliveryViewModel());
    }

    // POST /Deliveries/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StaffCreateDeliveryViewModel model)
    {
        if (model.ScheduledDate.Date < DateTime.Today)
        {
            ModelState.AddModelError(
                nameof(model.ScheduledDate),
                "Scheduled date cannot be in the past.");
        }

        var customerExists = await _context.Customers
            .AnyAsync(c => c.CustomerId == model.CustomerId);

        if (!customerExists)
        {
            ModelState.AddModelError(
                nameof(model.CustomerId), "Please select a valid customer.");
        }

        if (!ModelState.IsValid)
        {
            await LoadCustomersAsync();
            return View(model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var delivery = new Delivery
        {
            CustomerId = model.CustomerId,
            CreatedByUserId = userId!,
            PickupAddress = model.PickupAddress,
            DeliveryAddress = model.DeliveryAddress,
            ScheduledDate = model.ScheduledDate,
            DurationHours = model.DurationHours,
            RequiredCapacity = model.RequiredCapacity,
            Priority = model.Priority,
            Status = DeliveryStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        delivery.StatusHistory.Add(new DeliveryStatusHistory
        {
            Delivery = delivery,
            ChangedByUserId = userId!,
            PreviousStatus = null,
            NewStatus = DeliveryStatus.Pending,
            ChangedAt = DateTime.UtcNow,
            Notes = "Delivery created by staff."
        });

        _context.Deliveries.Add(delivery);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Delivery created successfully.";
        return RedirectToAction(nameof(Details), new { id = delivery.DeliveryId });
    }

    // GET /Deliveries/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var delivery = await _deliveries.GetByIdAsync(id);
        if (delivery == null) return NotFound();

        if (delivery.Status != DeliveryStatus.Pending)
        {
            TempData["Error"] = "Only pending deliveries can be edited.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await LoadCustomersAsync();
        return View(delivery);
    }

    // POST /Deliveries/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        int customerId,
        string? pickupAddress,
        string? deliveryAddress,
        DateTime scheduledDate,
        decimal durationHours,
        decimal requiredCapacity,
        DeliveryPriority priority,
        List<DeliveryItem>? items)
    {
        var delivery = await _context.Deliveries
            .Include(d => d.Items)
            .FirstOrDefaultAsync(d => d.DeliveryId == id);
        if (delivery == null) return NotFound();

        if (delivery.Status != DeliveryStatus.Pending)
        {
            TempData["Error"] = "Only pending deliveries can be edited.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Rows the user left empty are skipped, like the note above the items table says,
        // so their validation messages are dropped too.
        var postedRows = items ?? new List<DeliveryItem>();
        for (var i = 0; i < postedRows.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(postedRows[i].ItemName)) continue;

            var prefix = $"items[{i}]";
            foreach (var key in ModelState.Keys
                         .Where(k => k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                         .ToList())
            {
                ModelState.Remove(key);
            }
        }

        var postedItems = postedRows
            .Where(i => !string.IsNullOrWhiteSpace(i.ItemName))
            .ToList();

        if (string.IsNullOrWhiteSpace(pickupAddress))
            ModelState.AddModelError(nameof(Delivery.PickupAddress), "Please enter the pickup address.");

        if (string.IsNullOrWhiteSpace(deliveryAddress))
            ModelState.AddModelError(nameof(Delivery.DeliveryAddress), "Please enter the delivery address.");

        if (scheduledDate.Date < DateTime.Today)
            ModelState.AddModelError(nameof(Delivery.ScheduledDate), "Scheduled date cannot be in the past.");

        if (durationHours < 0.1m || durationHours > 1000m)
            ModelState.AddModelError(nameof(Delivery.DurationHours), "Duration must be between 0.1 and 1000 hours.");

        if (requiredCapacity <= 0)
            ModelState.AddModelError(nameof(Delivery.RequiredCapacity), "Required capacity must be greater than 0.");

        if (!await _context.Customers.AnyAsync(c => c.CustomerId == customerId))
            ModelState.AddModelError(nameof(Delivery.CustomerId), "Please select a valid customer.");

        if (postedItems.Count == 0)
            ModelState.AddModelError("Items", "Add at least one item.");

        if (!ModelState.IsValid)
        {
            // Put what the user typed back on the page, so nothing is lost on a validation error.
            delivery.CustomerId = customerId;
            delivery.PickupAddress = pickupAddress ?? string.Empty;
            delivery.DeliveryAddress = deliveryAddress ?? string.Empty;
            delivery.ScheduledDate = scheduledDate;
            delivery.DurationHours = durationHours;
            delivery.RequiredCapacity = requiredCapacity;
            delivery.Priority = priority;
            delivery.Items = postedItems;

            await LoadCustomersAsync();
            return View(delivery);
        }

        delivery.CustomerId = customerId;
        delivery.PickupAddress = pickupAddress!.Trim();
        delivery.DeliveryAddress = deliveryAddress!.Trim();
        delivery.ScheduledDate = scheduledDate;
        delivery.DurationHours = durationHours;
        delivery.RequiredCapacity = requiredCapacity;
        delivery.Priority = priority;

        // Replacing the items: the cleared rows are deleted because the relationship is required.
        delivery.Items.Clear();
        foreach (var item in postedItems)
        {
            delivery.Items.Add(new DeliveryItem
            {
                ItemName = item.ItemName.Trim(),
                Quantity = item.Quantity < 1 ? 1 : item.Quantity,
                UnitWeight = item.UnitWeight < 0 ? 0 : item.UnitWeight,
                Length = item.Length,
                Width = item.Width,
                Height = item.Height
            });
        }

        await _context.SaveChangesAsync();

        TempData["Success"] = "Delivery updated.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST /Deliveries/ChangeStatus/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(int id, DeliveryStatus newStatus, string? notes)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        var error = await _deliveries.ChangeStatusAsync(id, newStatus, userId, notes);

        if (error != null)
            TempData["Error"] = error;
        else
            TempData["Success"] = "Status changed to " + newStatus.GetDisplayName() + ".";

        return RedirectToAction(nameof(Details), new { id });
    }

    // POST /Deliveries/Cancel/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["Error"] = "Please write a reason for cancelling the delivery.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        var error = await _deliveries.CancelAsync(id, userId, reason.Trim());

        if (error != null)
            TempData["Error"] = error;
        else
            TempData["Success"] = "Delivery cancelled.";

        return RedirectToAction(nameof(Details), new { id });
    }
}
