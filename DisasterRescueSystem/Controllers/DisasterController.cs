using DisasterRescueSystem.Models;
using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers;

public class DisasterController : Controller
{
    private readonly MongoOperationalStore _mongo;
    private readonly INearbyAgencyService _nearby;
    private readonly IHubContext<RescueHub> _hub;
    public DisasterController(MongoOperationalStore mongo, INearbyAgencyService nearby, IHubContext<RescueHub> hub)
    { _mongo = mongo; _nearby = nearby; _hub = hub; }

    public async Task<IActionResult> Index() => View(await _mongo.DisasterAlerts.Find(FilterDefinition<DisasterAlert>.Empty).SortByDescending(x => x.DateTime).ToListAsync());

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
        await _mongo.InsertAlertAsync(alert);
        await _hub.Clients.All.SendAsync("NewDisasterAlert", alert);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = "Disaster alert created and agencies notified.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Nearby(int id, double radius = 100)
    {
        var alert = await _mongo.DisasterAlerts.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (alert is null) return NotFound();
        ViewBag.Alert = alert;
        ViewBag.RadiusKm = radius;
        var agencies = await _nearby.FindNearbyAsync(alert.Latitude, alert.Longitude, radius);
        return View(agencies);
    }
}
