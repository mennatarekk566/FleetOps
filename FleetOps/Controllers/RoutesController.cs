using FleetOps.Data;
using FleetOps.Models;
using FleetOps.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

// The MVC framework also has a Route type; this controller works with the FleetOps one.
using Route = FleetOps.Models.Route;

namespace FleetOps.Controllers;

[Authorize(Roles = FleetRoles.StaffRoles)]
public class RoutesController : Controller
{
    private readonly ApplicationDbContext _context;

    public RoutesController(ApplicationDbContext context)
    {
        _context = context;
    }

    // GET /Routes
    public async Task<IActionResult> Index()
    {
        var routes = await _context.Routes
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return View(routes);
    }

    // GET /Routes/Details/5
    public async Task<IActionResult> Details(int id)
    {
        var route = await _context.Routes
            .Include(r => r.Stops)
            .FirstOrDefaultAsync(r => r.RouteId == id);

        if (route == null) return NotFound();

        return View(route);
    }

    // GET /Routes/Create?deliveryId=5
    [HttpGet]
    public async Task<IActionResult> Create(int deliveryId)
    {
        var delivery = await _context.Deliveries
            .FirstOrDefaultAsync(d => d.DeliveryId == deliveryId);
        if (delivery == null) return NotFound();

        if (delivery.Status == DeliveryStatus.Delivered || delivery.Status == DeliveryStatus.Cancelled)
        {
            TempData["Error"] = "A delivered or cancelled delivery does not need a route.";
            return RedirectToAction("Details", "Deliveries", new { id = deliveryId });
        }

        // One route per delivery, as the Routes page says.
        var existing = await _context.Routes
            .FirstOrDefaultAsync(r => r.DeliveryId == deliveryId);
        if (existing != null)
        {
            TempData["Error"] = "This delivery already has a route.";
            return RedirectToAction(nameof(Details), new { id = existing.RouteId });
        }

        ViewData["EstimatedMinutes"] = 60;

        return View(new Route
        {
            DeliveryId = deliveryId,
            StartLocation = delivery.PickupAddress,
            EndLocation = delivery.DeliveryAddress
        });
    }

    // POST /Routes/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("DeliveryId,StartLocation,EndLocation,EstimatedDistance")] Route route,
        int estimatedMinutes)
    {
        var delivery = await _context.Deliveries
            .FirstOrDefaultAsync(d => d.DeliveryId == route.DeliveryId);
        if (delivery == null) return NotFound();

        if (await _context.Routes.AnyAsync(r => r.DeliveryId == route.DeliveryId))
        {
            TempData["Error"] = "This delivery already has a route.";
            return RedirectToAction("Details", "Deliveries", new { id = route.DeliveryId });
        }

        if (estimatedMinutes < 0)
            ModelState.AddModelError("estimatedMinutes", "Estimated duration cannot be negative.");

        if (!ModelState.IsValid)
        {
            ViewData["EstimatedMinutes"] = estimatedMinutes;
            return View(route);
        }

        route.EstimatedDuration = TimeSpan.FromMinutes(estimatedMinutes);
        route.RouteStatus = RouteStatus.Planned;
        route.CreatedAt = DateTime.UtcNow;

        _context.Routes.Add(route);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Route created. Add the stops below.";
        return RedirectToAction(nameof(Details), new { id = route.RouteId });
    }

    // POST /Routes/AddStop
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddStop(int routeId, string? location, StopType stopType, DateTime? estimatedArrival)
    {
        var route = await _context.Routes
            .Include(r => r.Stops)
            .FirstOrDefaultAsync(r => r.RouteId == routeId);
        if (route == null) return NotFound();

        if (string.IsNullOrWhiteSpace(location))
        {
            TempData["Error"] = "Please enter the stop location.";
            return RedirectToAction(nameof(Details), new { id = routeId });
        }

        var nextOrder = route.Stops.Count == 0 ? 1 : route.Stops.Max(s => s.StopOrder) + 1;

        _context.RouteStops.Add(new RouteStop
        {
            RouteId = routeId,
            StopOrder = nextOrder,
            Location = location.Trim(),
            StopType = stopType,
            EstimatedArrival = estimatedArrival
        });

        await _context.SaveChangesAsync();

        TempData["Success"] = "Stop added.";
        return RedirectToAction(nameof(Details), new { id = routeId });
    }

    // POST /Routes/DeleteStop/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteStop(int id)
    {
        var stop = await _context.RouteStops.FirstOrDefaultAsync(s => s.RouteStopId == id);
        if (stop == null) return NotFound();

        var routeId = stop.RouteId;

        _context.RouteStops.Remove(stop);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Stop removed.";
        return RedirectToAction(nameof(Details), new { id = routeId });
    }
}
