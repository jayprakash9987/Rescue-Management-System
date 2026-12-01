using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers;

public class AgencyController : Controller
{
    private readonly MongoOperationalStore _mongo;
    private readonly IWebHostEnvironment _environment;
    private readonly IHubContext<RescueHub> _hub;
    public AgencyController(MongoOperationalStore mongo, IWebHostEnvironment environment, IHubContext<RescueHub> hub)
    { _mongo = mongo; _environment = environment; _hub = hub; }

    [HttpGet] public IActionResult Register() => View(new Agency());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(Agency agency, IFormFile? certificate)
    {
        if (!ModelState.IsValid) return View(agency);
        if (certificate is not null)
        {
            var folder = Path.Combine(_environment.WebRootPath, "uploads");
            Directory.CreateDirectory(folder);
            var fileName = $"{Guid.NewGuid():N}{Path.GetExtension(certificate.FileName)}";
            await using var stream = System.IO.File.Create(Path.Combine(folder, fileName));
            await certificate.CopyToAsync(stream);
            agency.RegistrationCertificatePath = $"/uploads/{fileName}";
        }
        agency.Status = AgencyStatus.Pending;
        agency.RegisteredAtUtc = DateTime.UtcNow;
        await _mongo.InsertAgencyAsync(agency);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = "Registration submitted successfully. It is pending administrator approval.";
        return RedirectToAction(nameof(Register));
    }

    [Authorize]
    public async Task<IActionResult> Index(string? search)
    {
        var agencies = await _mongo.Agencies
            .Find(FilterDefinition<Agency>.Empty)
            .SortByDescending(x => x.RegisteredAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync();
        await _mongo.AttachAgencyLocationsAsync(agencies);
        search = search?.Trim();
        if (!string.IsNullOrWhiteSpace(search))
        {
            agencies = agencies.Where(x =>
                x.Name.Contains(search) ||
                x.Category.Contains(search) ||
                x.RegistrationNumber.Contains(search) ||
                x.Address.Contains(search) ||
                x.District.Contains(search) ||
                x.State.Contains(search)).ToList();
        }

        ViewBag.Search = search ?? string.Empty;
        return View(agencies);
    }

    [Authorize]
    public async Task<IActionResult> Details(int id)
    {
        var agency = await _mongo.GetAgencyWithDetailsAsync(id);
        return agency is null ? NotFound() : View(agency);
    }

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(int id, AgencyStatus status)
    {
        var agency = await _mongo.Agencies.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (agency is null) return NotFound();
        agency.Status = status;
        await _mongo.Agencies.ReplaceOneAsync(x => x.Id == id, agency);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = $"Agency status changed to {status}.";
        return RedirectToAction(nameof(Index));
    }
}
