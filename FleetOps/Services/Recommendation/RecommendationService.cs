using FleetOps.Data;
using FleetOps.Models;
using FleetOps.Services.Deliveries;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Services.Recommendation;

public class RecommendationService : IRecommendationService
{
    private readonly IDeliveryService _deliveries;
    private readonly ApplicationDbContext _db;

    public RecommendationService(IDeliveryService deliveries, ApplicationDbContext db)
    {
        _deliveries = deliveries;
        _db = db;
    }

    public async Task<RecommendationResult> GetRecommendationsAsync(int deliveryId)
    {
        var result = new RecommendationResult();

        var delivery = await _deliveries.GetByIdAsync(deliveryId);
        if (delivery == null) return result;

        // Mandatory checks (status, capacity, expired documents, overlapping deliveries, shifts)
        // are already done by the delivery service, so they are not repeated here.
        var vehicles = await _deliveries.GetAvailableVehiclesAsync(deliveryId);
        result.AvailableDrivers = await _deliveries.GetAvailableDriversAsync(deliveryId);

        if (vehicles.Count == 0) return result;

        var vehicleIds = vehicles.Select(v => v.VehicleId).ToList();

        // How many (not cancelled) assignments each eligible vehicle had recently.
        var since = DateTime.UtcNow.AddDays(-RecommendationSettings.UtilizationWindowDays);

        var counts = await _db.DeliveryAssignments
            .Where(a => vehicleIds.Contains(a.VehicleId)
                     && a.AssignedAt >= since
                     && a.Status != AssignmentStatus.Cancelled)
            .GroupBy(a => a.VehicleId)
            .Select(g => new { VehicleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.VehicleId, x => x.Count);

        // Maintenance that is still waiting: a scheduled or in-progress job makes the vehicle a worse choice,
        // and a job whose planned day has already passed makes it a bad one.
        var today = FleetRules.Today;

        var openMaintenance = await _db.MaintenanceRecords
            .Where(m => vehicleIds.Contains(m.VehicleId)
                     && (m.Status == MaintenanceStatus.Scheduled || m.Status == MaintenanceStatus.InProgress))
            .Select(m => new { m.VehicleId, m.ScheduledDate })
            .ToListAsync();

        // Fuel cost per km: the total cost of the fuel records divided by the distance they cover.
        var fuelSince = DateTime.UtcNow.AddDays(-RecommendationSettings.FuelCostWindowDays);

        var fuelRecords = await _db.FuelRecords
            .Where(f => vehicleIds.Contains(f.VehicleID) && f.FuelDate >= fuelSince)
            .Select(f => new { f.VehicleID, f.FuelDate, f.Cost, f.MileageAtRefuel })
            .ToListAsync();

        var fuelCostPerKm = fuelRecords
            .GroupBy(f => f.VehicleID)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var ordered = g.OrderBy(f => f.FuelDate).ThenBy(f => f.MileageAtRefuel).ToList();
                    var km = ordered[^1].MileageAtRefuel - ordered[0].MileageAtRefuel;
                    if (km <= 0) return (decimal?)null;

                    return Math.Round(ordered.Sum(f => f.Cost) / km, 2);
                });

        var inputs = vehicles.Select(v => new VehicleScoreInput
        {
            Vehicle = v,
            RecentAssignments = counts.GetValueOrDefault(v.VehicleId),
            OpenMaintenanceCount = openMaintenance.Count(m => m.VehicleId == v.VehicleId),
            HasOverdueMaintenance = openMaintenance.Any(m => m.VehicleId == v.VehicleId && m.ScheduledDate < today),
            FuelCostPerKm = fuelCostPerKm.GetValueOrDefault(v.VehicleId)
        });

        result.Vehicles = VehicleScorer.Rank(inputs, delivery.RequiredCapacity);

        return result;
    }
}
