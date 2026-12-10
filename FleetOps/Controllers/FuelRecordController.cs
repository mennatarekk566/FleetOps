using FleetOps.Data;
using FleetOps.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using FleetOps.Security;

namespace FleetOps.Controllers;

[Authorize(Roles = FleetRoles.StaffRoles)]
public class FuelRecordsController : Controller
{
    private readonly ApplicationDbContext _context;

    public FuelRecordsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(string? search)
    {
        var records = _context.FuelRecords
            .Include(f => f.Vehicle)
            .Include(f => f.Driver)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            records = records.Where(f =>
                f.FuelStation.Contains(search) ||
                f.Vehicle!.PlateNumber.Contains(search));
        }

        ViewData["Search"] = search;

        return View(await records
            .OrderByDescending(f => f.FuelDate)
            .ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var record = await _context.FuelRecords
            .Include(f => f.Vehicle)
            .Include(f => f.Driver)
            .FirstOrDefaultAsync(f => f.FuelRecordID == id);

        if (record == null)
            return NotFound();

        return View(record);
    }

    public async Task<IActionResult> Create()
    {
        await LoadDropdowns();
        return View(new FuelRecord { FuelDate = DateTime.Today });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(FuelRecord record)
    {
        await ValidateRefsAsync(record);

        if (record.DriverID <= 0)
        {
            ModelState.Remove(nameof(record.DriverID));
            ModelState.AddModelError(nameof(record.DriverID), "Choose the driver.");
        }

        if (!ModelState.IsValid)
        {
            await LoadDropdowns(record);
            return View(record);
        }

        _context.FuelRecords.Add(record);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Fuel record added successfully.";

        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var record = await _context.FuelRecords.FindAsync(id);

        if (record == null)
            return NotFound();

        await LoadDropdowns(record);
        return View(record);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, FuelRecord record)
    {
        if (id != record.FuelRecordID)
            return NotFound();

        await ValidateRefsAsync(record);

        if (record.DriverID <= 0)
        {
            ModelState.Remove(nameof(record.DriverID));
            ModelState.AddModelError(nameof(record.DriverID), "Choose the driver.");
        }

        if (!ModelState.IsValid)
        {
            await LoadDropdowns(record);
            return View(record);
        }

        var existing = await _context.FuelRecords.FindAsync(id);

        if (existing == null)
            return NotFound();

        existing.VehicleID = record.VehicleID;
        existing.DriverID = record.DriverID;
        existing.FuelDate = record.FuelDate;
        existing.Quantity = record.Quantity;
        existing.Cost = record.Cost;
        existing.MileageAtRefuel = record.MileageAtRefuel;
        existing.FuelStation = record.FuelStation;
        existing.DeliveryID = record.DeliveryID;

        await _context.SaveChangesAsync();

        TempData["Success"] = "Fuel record updated successfully.";

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var record = await _context.FuelRecords.FindAsync(id);

        if (record == null)
            return NotFound();

        _context.FuelRecords.Remove(record);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Fuel record deleted successfully.";

        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateRefsAsync(FuelRecord record)
    {
        if (!await _context.Vehicles.AnyAsync(v => v.VehicleId == record.VehicleID))
        {
            ModelState.Remove(nameof(FuelRecord.VehicleID));
            ModelState.AddModelError(nameof(FuelRecord.VehicleID), "Please select a vehicle.");
        }

        if (record.DriverID > 0 && !await _context.Drivers.AnyAsync(d => d.DriverId == record.DriverID))
        {
            ModelState.Remove(nameof(FuelRecord.DriverID));
            ModelState.AddModelError(nameof(FuelRecord.DriverID), "Please select a driver.");
        }

        // The delivery is optional: a refuel is not always tied to one delivery.
        if (record.DeliveryID > 0 && !await _context.Deliveries.AnyAsync(d => d.DeliveryId == record.DeliveryID))
        {
            ModelState.Remove(nameof(FuelRecord.DeliveryID));
            ModelState.AddModelError(nameof(FuelRecord.DeliveryID), "Please select a delivery.");
        }
    }

    private async Task LoadDropdowns(FuelRecord? record = null)
    {
        ViewBag.Vehicles = new SelectList(
            await _context.Vehicles.ToListAsync(),
            "VehicleId", "PlateNumber", record?.VehicleID);

        ViewBag.Drivers = new SelectList(
            await _context.Drivers.ToListAsync(),
            "DriverId", "FullName", record?.DriverID);

        var deliveries = await _context.Deliveries
            .OrderByDescending(d => d.ScheduledDate)
            .Select(d => new { d.DeliveryId, d.ScheduledDate })
            .ToListAsync();

        ViewBag.Deliveries = deliveries
            .Select(d => new SelectListItem($"#{d.DeliveryId} - {d.ScheduledDate:dd MMM yyyy}", d.DeliveryId.ToString()))
            .ToList();
    }
}
