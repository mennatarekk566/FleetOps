using FleetOps.Data;
using FleetOps.Models;
using Microsoft.EntityFrameworkCore;

namespace FleetOps.Services.Fleet;

public class VehicleDocumentService : IVehicleDocumentService
{
    private readonly ApplicationDbContext _db;

    public VehicleDocumentService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<VehicleDocument?> GetByIdAsync(int id)
    {
        return await _db.VehicleDocuments
            .Include(d => d.Vehicle)
            .FirstOrDefaultAsync(d => d.DocumentId == id);
    }

    public async Task<List<VehicleDocument>> GetAllAsync()
    {
        return await _db.VehicleDocuments
            .Include(d => d.Vehicle)
            .OrderBy(d => d.ExpiryDate)
            .ToListAsync();
    }

    public async Task CreateAsync(VehicleDocument document)
    {
        _db.VehicleDocuments.Add(document);
        await _db.SaveChangesAsync();
    }

    public async Task UpdateAsync(VehicleDocument document)
    {
        var saved = await _db.VehicleDocuments.FindAsync(document.DocumentId);
        if (saved == null) return;

        saved.DocumentType = document.DocumentType;
        saved.DocumentNumber = document.DocumentNumber;
        saved.IssueDate = document.IssueDate;
        saved.ExpiryDate = document.ExpiryDate;
        saved.DocumentReference = document.DocumentReference;

        await _db.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var document = await _db.VehicleDocuments.FindAsync(id);
        if (document == null) return;

        _db.VehicleDocuments.Remove(document);
        await _db.SaveChangesAsync();
    }

    public async Task<List<VehicleDocument>> GetExpiringAsync(int withinDays)
    {
        var limit = FleetRules.Today.AddDays(withinDays);

        return await _db.VehicleDocuments
            .Include(d => d.Vehicle)
            .Where(d => d.ExpiryDate <= limit)
            .OrderBy(d => d.ExpiryDate)
            .ToListAsync();
    }
}
