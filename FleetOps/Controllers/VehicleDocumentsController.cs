using FleetOps.Models;
using FleetOps.Services.Fleet;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FleetOps.Controllers;

[Authorize(Roles = "Admin,FleetManager")]
public class VehicleDocumentsController : Controller
{
    private readonly IVehicleDocumentService _documents;
    private readonly IVehicleService _vehicles;

    public VehicleDocumentsController(IVehicleDocumentService documents, IVehicleService vehicles)
    {
        _documents = documents;
        _vehicles = vehicles;
    }

    // GET /VehicleDocuments
    public async Task<IActionResult> Index(string? filter)
    {
        var documents = await _documents.GetAllAsync();

        if (string.Equals(filter, "expired", StringComparison.OrdinalIgnoreCase))
            documents = documents.Where(d => d.IsExpired).ToList();
        else if (string.Equals(filter, "expiring", StringComparison.OrdinalIgnoreCase))
            documents = documents.Where(d => d.IsExpiringSoon).ToList();

        ViewData["Filter"] = filter;
        return View(documents);
    }

    // GET /VehicleDocuments/Create?vehicleId=5
    public async Task<IActionResult> Create(int vehicleId)
    {
        var vehicle = await _vehicles.GetByIdAsync(vehicleId);
        if (vehicle == null) return NotFound();

        ViewData["PlateNumber"] = vehicle.PlateNumber;
        return View(new VehicleDocument
        {
            VehicleId = vehicleId,
            IssueDate = FleetRules.Today,
            ExpiryDate = FleetRules.Today.AddYears(1)
        });
    }

    // POST /VehicleDocuments/Create
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        [Bind("VehicleId,DocumentType,DocumentNumber,IssueDate,ExpiryDate,DocumentReference")] VehicleDocument document)
    {
        var vehicle = await _vehicles.GetByIdAsync(document.VehicleId);
        if (vehicle == null) return NotFound();

        if (!ModelState.IsValid)
        {
            ViewData["PlateNumber"] = vehicle.PlateNumber;
            return View(document);
        }

        await _documents.CreateAsync(document);
        TempData["Success"] = "Document added successfully.";
        return RedirectToAction("Details", "Vehicles", new { id = document.VehicleId });
    }

    // GET /VehicleDocuments/Edit/5
    public async Task<IActionResult> Edit(int id)
    {
        var document = await _documents.GetByIdAsync(id);
        if (document == null) return NotFound();

        ViewData["PlateNumber"] = document.Vehicle?.PlateNumber;
        return View(document);
    }

    // POST /VehicleDocuments/Edit/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id,
        [Bind("DocumentId,VehicleId,DocumentType,DocumentNumber,IssueDate,ExpiryDate,DocumentReference")] VehicleDocument document)
    {
        if (id != document.DocumentId) return NotFound();

        if (!ModelState.IsValid)
        {
            var vehicle = await _vehicles.GetByIdAsync(document.VehicleId);
            ViewData["PlateNumber"] = vehicle?.PlateNumber;
            return View(document);
        }

        await _documents.UpdateAsync(document);
        TempData["Success"] = "Document updated successfully.";
        return RedirectToAction("Details", "Vehicles", new { id = document.VehicleId });
    }

    // POST /VehicleDocuments/Delete/5
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var document = await _documents.GetByIdAsync(id);
        if (document == null) return NotFound();

        var vehicleId = document.VehicleId;
        await _documents.DeleteAsync(id);

        TempData["Success"] = "Document deleted.";
        return RedirectToAction("Details", "Vehicles", new { id = vehicleId });
    }
}
