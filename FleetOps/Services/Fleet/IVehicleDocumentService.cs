using FleetOps.Models;

namespace FleetOps.Services.Fleet;

public interface IVehicleDocumentService
{
    Task<VehicleDocument?> GetByIdAsync(int id);

    /// Every document with its vehicle, newest expiry last (for the documents page).
    Task<List<VehicleDocument>> GetAllAsync();
    Task CreateAsync(VehicleDocument document);
    Task UpdateAsync(VehicleDocument document);
    Task DeleteAsync(int id);

    /// <summary>Documents that are already expired or expire within the next N days (for the dashboard).</summary>
    Task<List<VehicleDocument>> GetExpiringAsync(int withinDays);
}
