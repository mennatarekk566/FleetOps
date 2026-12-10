using FleetOps.Models;

namespace FleetOps.Services.Recommendation;

/// <summary>A vehicle that already passed the mandatory checks, plus the numbers used for ranking.</summary>
public class VehicleScoreInput
{
    public Vehicle Vehicle { get; set; } = null!;

    /// <summary>Assignments of this vehicle in the last UtilizationWindowDays days (cancelled ones not counted).</summary>
    public int RecentAssignments { get; set; }

    /// <summary>Maintenance jobs that are scheduled or in progress.</summary>
    public int OpenMaintenanceCount { get; set; }

    /// <summary>True when one of those jobs was planned for a day that has already passed.</summary>
    public bool HasOverdueMaintenance { get; set; }

    /// <summary>Fuel cost per km from the fuel records of the last FuelCostWindowDays days, null when there are none.</summary>
    public decimal? FuelCostPerKm { get; set; }
}

/// <summary>
/// Ranks eligible vehicles. No database here, so it is easy to unit test.
/// Every criterion is turned into a 0..1 value first, so different units can be combined.
/// </summary>
public static class VehicleScorer
{
    public static List<VehicleRecommendation> Rank(IEnumerable<VehicleScoreInput> candidates, decimal requiredCapacity)
    {
        var list = candidates.ToList();
        if (list.Count == 0) return new List<VehicleRecommendation>();

        var maxAssignments = list.Max(c => c.RecentAssignments);
        var maxOpenMaintenance = list.Max(c => c.OpenMaintenanceCount);

        // Only the vehicles that have fuel data take part in the fuel comparison.
        var costs = list.Where(c => c.FuelCostPerKm.HasValue)
                        .Select(c => c.FuelCostPerKm!.Value)
                        .ToList();
        var minCost = costs.Count > 0 ? costs.Min() : 0m;
        var maxCost = costs.Count > 0 ? costs.Max() : 0m;

        var ranked = list.Select(c =>
        {
            var capacity = c.Vehicle.Capacity;

            // Capacity fit: 1 = the vehicle is exactly the size needed, closer to 0 = much bigger than needed.
            var fit = capacity <= 0 ? 0m : Math.Min(1m, requiredCapacity / capacity);

            // Utilization: 1 = least used vehicle, 0 = most used vehicle (of the eligible ones).
            var utilization = maxAssignments == 0 ? 1m : 1m - (decimal)c.RecentAssignments / maxAssignments;

            // Maintenance: 0 when a job is already overdue, otherwise 1 = nothing waiting, 0 = the most of the group.
            var maintenance = c.HasOverdueMaintenance
                ? 0m
                : maxOpenMaintenance == 0
                    ? 1m
                    : 1m - (decimal)c.OpenMaintenanceCount / maxOpenMaintenance;

            // Fuel: 1 = cheapest per km of the group, 0 = the most expensive. No data counts as neutral.
            decimal fuel;
            if (c.FuelCostPerKm is not decimal costPerKm)
                fuel = 0.5m;
            else if (maxCost <= minCost)
                fuel = 1m;
            else
                fuel = 1m - (costPerKm - minCost) / (maxCost - minCost);

            var score = 100m * (RecommendationSettings.CapacityFitWeight * fit
                              + RecommendationSettings.UtilizationWeight * utilization
                              + RecommendationSettings.MaintenanceWeight * maintenance
                              + RecommendationSettings.FuelCostWeight * fuel);

            return new VehicleRecommendation
            {
                Vehicle = c.Vehicle,
                Score = Math.Round(score, 1),
                Reasons = new List<string>
                {
                    $"Needs {requiredCapacity:N0} kg of the vehicle's {capacity:N0} kg capacity ({fit:P0} used).",
                    $"{c.RecentAssignments} assignment(s) in the last {RecommendationSettings.UtilizationWindowDays} days.",
                    MaintenanceReason(c),
                    FuelReason(c)
                }
            };
        });

        // Same score: the smaller vehicle first, then by plate number, so the order is always the same.
        return ranked
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Vehicle.Capacity)
            .ThenBy(r => r.Vehicle.PlateNumber)
            .ToList();
    }

    private static string MaintenanceReason(VehicleScoreInput c)
    {
        if (c.HasOverdueMaintenance)
            return $"Has {c.OpenMaintenanceCount} open maintenance job(s), at least one of them overdue.";

        return c.OpenMaintenanceCount == 0
            ? "No maintenance job waiting."
            : $"{c.OpenMaintenanceCount} maintenance job(s) scheduled or in progress.";
    }

    private static string FuelReason(VehicleScoreInput c)
    {
        return c.FuelCostPerKm is decimal costPerKm
            ? $"Fuel cost {costPerKm:N2} per km over the last {RecommendationSettings.FuelCostWindowDays} days."
            : $"No fuel records in the last {RecommendationSettings.FuelCostWindowDays} days.";
    }
}
