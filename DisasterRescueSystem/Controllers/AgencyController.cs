using DisasterRescueSystem.Data;
using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Controllers;

public class AgencyController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _environment;
    private readonly IHubContext<RescueHub> _hub;
    public AgencyController(ApplicationDbContext db, IWebHostEnvironment environment, IHubContext<RescueHub> hub)
    { _db = db; _environment = environment; _hub = hub; }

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
        _db.Agencies.Add(agency);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = "Registration submitted successfully. It is pending administrator approval.";
        return RedirectToAction(nameof(Register));
    }

    [Authorize]
    public async Task<IActionResult> Index(string? search)
    {
        var agenciesQuery = _db.Agencies
            .AsNoTracking()
            .Include(x => x.Locations)
            .AsQueryable();
        search = search?.Trim();
        if (!string.IsNullOrWhiteSpace(search))
        {
            agenciesQuery = agenciesQuery.Where(x =>
                x.Name.Contains(search) ||
                x.Category.Contains(search) ||
                x.RegistrationNumber.Contains(search) ||
                x.Address.Contains(search) ||
                x.District.Contains(search) ||
                x.State.Contains(search));
        }

        ViewBag.Search = search ?? string.Empty;
        var agencies = await agenciesQuery
            .OrderByDescending(x => x.RegisteredAtUtc)
            .ThenByDescending(x => x.Id)
            .ToListAsync();
        return View(agencies);
    }

    [Authorize]
    public async Task<IActionResult> Details(int id)
    {
        var agency = await _db.Agencies
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Locations.OrderByDescending(location => location.UpdatedAt))
            .Include(x => x.Resources)
                .ThenInclude(resource => resource.Category)
            .FirstOrDefaultAsync(x => x.Id == id);
        return agency is null ? NotFound() : View(agency);
    }

    [Authorize(Roles = "SuperAdmin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(int id, AgencyStatus status)
    {
        var agency = await _db.Agencies.FindAsync(id);
        if (agency is null) return NotFound();
        agency.Status = status;
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = $"Agency status changed to {status}.";
        return RedirectToAction(nameof(Index));
    }
}
