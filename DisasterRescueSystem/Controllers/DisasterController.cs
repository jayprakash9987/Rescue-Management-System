using DisasterRescueSystem.Data;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Controllers;

public class DisasterController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly INearbyAgencyService _nearby;
    private readonly IHubContext<RescueHub> _hub;
    public DisasterController(ApplicationDbContext db, INearbyAgencyService nearby, IHubContext<RescueHub> hub)
    { _db = db; _nearby = nearby; _hub = hub; }

    public async Task<IActionResult> Index() => View(await _db.DisasterAlerts.AsNoTracking().OrderByDescending(x => x.DateTime).ToListAsync());

    [Authorize(Roles = "SuperAdmin,EmergencyAuthority,RescueAgency,RescueTeam")]
    [HttpGet] public IActionResult Create() => View(new DisasterAlert());
    [Authorize(Roles = "SuperAdmin,EmergencyAuthority,RescueAgency,RescueTeam")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DisasterAlert alert)
    {
        if (!ModelState.IsValid) return View(alert);
        alert.Id = 0;
        alert.DateTime = DateTime.UtcNow;
        alert.IsActive = true;
        _db.DisasterAlerts.Add(alert);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("NewDisasterAlert", alert);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = "Disaster alert created and agencies notified.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Nearby(int id, double radius = 100)
    {
        var alert = await _db.DisasterAlerts.FindAsync(id);
        if (alert is null) return NotFound();
        ViewBag.Alert = alert;
        ViewBag.RadiusKm = radius;
        var agencies = await _nearby.FindNearbyAsync(alert.Latitude, alert.Longitude, radius);
        return View(agencies);
    }
}
