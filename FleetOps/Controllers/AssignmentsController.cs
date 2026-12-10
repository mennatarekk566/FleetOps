using System.Security.Claims;
using FleetOps.Data;
using FleetOps.Models;
using FleetOps.Security;
using FleetOps.Services.Deliveries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Controllers;

[Authorize(Roles = FleetRoles.StaffRoles)]
public class AssignmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly IDeliveryService _deliveries;

    public AssignmentsController(ApplicationDbContext context, IDeliveryService deliveries)
    {
        _context = context;
        _deliveries = deliveries;
    }

    // GET /Assignments
    public async Task<IActionResult> Index(AssignmentStatus? status)
    {
        var assignments = _context.DeliveryAssignments
            .Include(a => a.Delivery)
            .Include(a => a.Vehicle)
            .Include(a => a.Driver)
            .AsQueryable();

        if (status.HasValue)
        {
            assignments = assignments.Where(a => a.Status == status.Value);
        }

        ViewData["Status"] = status;

        var result = await assignments
            .OrderByDescending(a => a.AssignedAt)
            .ToListAsync();

        return View(result);
    }

    // GET /Assignments/Assign?deliveryId=5
    [HttpGet]
    public async Task<IActionResult> Assign(int deliveryId)
    {
        var delivery = await _deliveries.GetByIdAsync(deliveryId);
        if (delivery == null) return NotFound();

        if (delivery.Status != DeliveryStatus.Pending)
        {
            TempData["Error"] = "Only pending deliveries can be assigned.";
            return RedirectToAction("Details", "Deliveries", new { id = deliveryId });
        }

        ViewData["Vehicles"] = await VehicleOptionsAsync(deliveryId);
        ViewData["Drivers"] = await DriverOptionsAsync(deliveryId);

        return View(delivery);
    }

    // POST /Assignments/Assign
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int deliveryId, int vehicleId, int driverId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        if (vehicleId <= 0 || driverId <= 0)
        {
            TempData["Error"] = "Please choose a vehicle and a driver.";
            return RedirectToAction(nameof(Assign), new { deliveryId });
        }

        var error = await _deliveries.AssignAsync(deliveryId, vehicleId, driverId, userId);

        if (error != null)
        {
            TempData["Error"] = error;
            return RedirectToAction(nameof(Assign), new { deliveryId });
        }

        TempData["Success"] = "Vehicle and driver assigned.";
        return RedirectToAction("Details", "Deliveries", new { id = deliveryId });
    }

    // POST /Assignments/Unassign
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unassign(int deliveryId, string? reason)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        var error = await _deliveries.UnassignAsync(deliveryId, userId, reason);

        if (error != null)
            TempData["Error"] = error;
        else
            TempData["Success"] = "Assignment removed. The delivery is pending again.";

        return RedirectToAction("Details", "Deliveries", new { id = deliveryId });
    }

    // ---------- helpers ----------

    private async Task<List<SelectListItem>> VehicleOptionsAsync(int deliveryId)
    {
        var vehicles = await _deliveries.GetAvailableVehiclesAsync(deliveryId);

        return vehicles
            .Select(v => new SelectListItem(
                $"{v.PlateNumber} - {v.Make} {v.Model} ({v.Capacity:N0} kg)",
                v.VehicleId.ToString()))
            .ToList();
    }

    private async Task<List<SelectListItem>> DriverOptionsAsync(int deliveryId)
    {
        var drivers = await _deliveries.GetAvailableDriversAsync(deliveryId);

        return drivers
            .Select(d => new SelectListItem(
                $"{d.FullName} - licence {d.LicenseNumber}",
                d.DriverId.ToString()))
            .ToList();
    }
}
