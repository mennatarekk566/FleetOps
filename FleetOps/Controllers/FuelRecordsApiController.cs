using System.ComponentModel.DataAnnotations;
using FleetOps.Data;
using FleetOps.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Controllers.Api;

/// <summary>Fuel purchase records. Shown in Swagger (Development) at /swagger.</summary>
[ApiController]
[Route("api/fuel-records")]
[Produces("application/json")]
[Authorize(Roles = "Admin,FleetManager")]
public class FuelRecordsApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    public FuelRecordsApiController(ApplicationDbContext db) => _db = db;

    /// <summary>List fuel records, newest first. All filters are optional.</summary>
    /// <param name="vehicleId">Only records of this vehicle.</param>
    /// <param name="driverId">Only records of this driver.</param>
    /// <param name="from">Fuel date on or after this date.</param>
    /// <param name="to">Fuel date on or before this date.</param>
    /// <param name="search">Part of the fuel station name or vehicle plate number.</param>
    [HttpGet]
    [ProducesResponseType(typeof(List<FuelRecordResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FuelRecordResponse>>> GetAll(
        int? vehicleId, int? driverId, DateTime? from, DateTime? to, string? search)
    {
        var query = _db.FuelRecords.AsNoTracking().AsQueryable();

        if (vehicleId != null) query = query.Where(f => f.VehicleID == vehicleId);
        if (driverId != null) query = query.Where(f => f.DriverID == driverId);
        if (from != null) query = query.Where(f => f.FuelDate >= from.Value.Date);
        if (to != null) query = query.Where(f => f.FuelDate < to.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(f => f.FuelStation.Contains(text)
                                  || (f.Vehicle != null && f.Vehicle.PlateNumber.Contains(text)));
        }

        return await query
            .OrderByDescending(f => f.FuelDate).ThenByDescending(f => f.FuelRecordID)
            .Select(f => new FuelRecordResponse
            {
                FuelRecordId = f.FuelRecordID,
                VehicleId = f.VehicleID,
                VehiclePlate = f.Vehicle != null ? f.Vehicle.PlateNumber : string.Empty,
                DriverId = f.DriverID,
                DriverName = f.Driver != null ? f.Driver.FullName : null,
                DeliveryId = f.DeliveryID,
                FuelDate = f.FuelDate,
                Quantity = f.Quantity,
                Cost = f.Cost,
                MileageAtRefuel = f.MileageAtRefuel,
                FuelStation = f.FuelStation
            })
            .ToListAsync();
    }

    /// <summary>Get one fuel record.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(FuelRecordResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FuelRecordResponse>> Get(int id)
    {
        var record = await _db.FuelRecords.AsNoTracking()
            .Where(f => f.FuelRecordID == id)
            .Select(f => new FuelRecordResponse
            {
                FuelRecordId = f.FuelRecordID,
                VehicleId = f.VehicleID,
                VehiclePlate = f.Vehicle != null ? f.Vehicle.PlateNumber : string.Empty,
                DriverId = f.DriverID,
                DriverName = f.Driver != null ? f.Driver.FullName : null,
                DeliveryId = f.DeliveryID,
                FuelDate = f.FuelDate,
                Quantity = f.Quantity,
                Cost = f.Cost,
                MileageAtRefuel = f.MileageAtRefuel,
                FuelStation = f.FuelStation
            })
            .FirstOrDefaultAsync();

        if (record is null) return NotFound();
        return record;
    }

    /// <summary>Total litres and cost, grouped by vehicle (optionally for one date range).</summary>
    [HttpGet("summary")]
    [ProducesResponseType(typeof(List<FuelSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<List<FuelSummaryResponse>>> Summary(DateTime? from, DateTime? to)
    {
        var query = _db.FuelRecords.AsNoTracking().AsQueryable();
        if (from != null) query = query.Where(f => f.FuelDate >= from.Value.Date);
        if (to != null) query = query.Where(f => f.FuelDate < to.Value.Date.AddDays(1));

        return await query
            .GroupBy(f => new { f.VehicleID, PlateNumber = f.Vehicle != null ? f.Vehicle.PlateNumber : string.Empty })
            .Select(g => new FuelSummaryResponse
            {
                VehicleId = g.Key.VehicleID,
                VehiclePlate = g.Key.PlateNumber,
                Refuels = g.Count(),
                TotalQuantity = g.Sum(f => f.Quantity),
                TotalCost = g.Sum(f => f.Cost)
            })
            .OrderBy(s => s.VehiclePlate)
            .ToListAsync();
    }

    /// <summary>Add a fuel record.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(FuelRecordResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FuelRecordResponse>> Create(FuelRecordRequest input)
    {
        await ValidateRefsAsync(input);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var record = new FuelRecord();
        Apply(record, input);
        _db.FuelRecords.Add(record);
        await _db.SaveChangesAsync();

        return CreatedAtAction(nameof(Get), new { id = record.FuelRecordID }, (await Get(record.FuelRecordID)).Value);
    }

    /// <summary>Replace a fuel record.</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(int id, FuelRecordRequest input)
    {
        var saved = await _db.FuelRecords.FindAsync(id);
        if (saved is null) return NotFound();

        await ValidateRefsAsync(input);
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        Apply(saved, input);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Delete a fuel record.</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var saved = await _db.FuelRecords.FindAsync(id);
        if (saved is null) return NotFound();

        _db.FuelRecords.Remove(saved);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private static void Apply(FuelRecord record, FuelRecordRequest input)
    {
        record.VehicleID = input.VehicleId;
        record.DriverID = input.DriverId;
        record.DeliveryID = input.DeliveryId;
        record.FuelDate = input.FuelDate;
        record.Quantity = input.Quantity;
        record.Cost = input.Cost;
        record.MileageAtRefuel = input.MileageAtRefuel;
        record.FuelStation = input.FuelStation.Trim();
    }

    private async Task ValidateRefsAsync(FuelRecordRequest input)
    {
        if (!await _db.Vehicles.AnyAsync(v => v.VehicleId == input.VehicleId))
            ModelState.AddModelError(nameof(FuelRecordRequest.VehicleId), "Vehicle not found.");

        if (!await _db.Drivers.AnyAsync(d => d.DriverId == input.DriverId))
            ModelState.AddModelError(nameof(FuelRecordRequest.DriverId), "Driver not found.");

        if (!await _db.Deliveries.AnyAsync(d => d.DeliveryId == input.DeliveryId))
            ModelState.AddModelError(nameof(FuelRecordRequest.DeliveryId), "Delivery not found.");
    }
}

/// <summary>Data sent when creating or replacing a fuel record.</summary>
public class FuelRecordRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Please give a vehicle id.")]
    public int VehicleId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please give a driver id.")]
    public int DriverId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please give a delivery id.")]
    public int DeliveryId { get; set; }

    public DateTime FuelDate { get; set; }

    /// <summary>Litres of fuel.</summary>
    [Range(0.01, 99999999.99, ErrorMessage = "Quantity must be greater than 0.")]
    public decimal Quantity { get; set; }

    [Range(0, 99999999.99, ErrorMessage = "Cost cannot be negative.")]
    public decimal Cost { get; set; }

    /// <summary>Odometer reading in km at the time of refuelling.</summary>
    [Range(0, int.MaxValue, ErrorMessage = "Mileage cannot be negative.")]
    public int MileageAtRefuel { get; set; }

    [Required, StringLength(100)]
    public string FuelStation { get; set; } = string.Empty;
}

public class FuelRecordResponse
{
    public int FuelRecordId { get; set; }
    public int VehicleId { get; set; }
    public string VehiclePlate { get; set; } = string.Empty;
    public int DriverId { get; set; }
    public string? DriverName { get; set; }
    public int DeliveryId { get; set; }
    public DateTime FuelDate { get; set; }
    public decimal Quantity { get; set; }
    public decimal Cost { get; set; }
    public int MileageAtRefuel { get; set; }
    public string FuelStation { get; set; } = string.Empty;
}

public class FuelSummaryResponse
{
    public int VehicleId { get; set; }
    public string VehiclePlate { get; set; } = string.Empty;
    public int Refuels { get; set; }
    public decimal TotalQuantity { get; set; }
    public decimal TotalCost { get; set; }
}
