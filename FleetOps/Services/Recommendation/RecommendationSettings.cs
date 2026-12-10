namespace FleetOps.Services.Recommendation;

/// <summary>
/// PROPOSED values only: the team has not agreed the ranking criteria and weights yet.
/// Change the numbers here and nowhere else. The four weights should add up to 1.
/// </summary>
public static class RecommendationSettings
{
    /// <summary>How much "how well the vehicle size fits the delivery" counts (0 to 1).</summary>
    public const decimal CapacityFitWeight = 0.45m;

    /// <summary>How much "how little the vehicle was used recently" counts (0 to 1).</summary>
    public const decimal UtilizationWeight = 0.25m;

    /// <summary>How much "how little maintenance is waiting for the vehicle" counts (0 to 1).</summary>
    public const decimal MaintenanceWeight = 0.15m;

    /// <summary>How much "how cheap the vehicle is to run" counts (0 to 1).</summary>
    public const decimal FuelCostWeight = 0.15m;

    /// <summary>Recent assignments are counted over this many days.</summary>
    public const int UtilizationWindowDays = 30;

    /// <summary>Fuel records are averaged over this many days.</summary>
    public const int FuelCostWindowDays = 90;
}
