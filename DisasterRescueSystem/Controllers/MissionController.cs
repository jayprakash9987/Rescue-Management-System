using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers;

[Authorize]
public class MissionController : Controller
{
    private readonly MongoOperationalStore _mongo;
    private readonly IHubContext<RescueHub> _hub;
    public MissionController(MongoOperationalStore mongo, IHubContext<RescueHub> hub) { _mongo = mongo; _hub = hub; }

    public async Task<IActionResult> Index() => View(await _mongo.GetMissionsWithAssignmentsAsync());

    [Authorize(Roles = "SuperAdmin,EmergencyAuthority")]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var agencies = await _mongo.Agencies.Find(x => x.Status == AgencyStatus.Approved).ToListAsync();
        var alerts = await _mongo.DisasterAlerts.Find(x => x.IsActive).ToListAsync();
        ViewBag.AgencyId = new SelectList(agencies, "Id", "Name");
        ViewBag.Disasters = new SelectList(alerts, "Id", "Title");
        return View(new RescueMission());
    }

    [Authorize(Roles = "SuperAdmin,EmergencyAuthority")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RescueMission mission, int agencyId)
    {
        if (!ModelState.IsValid) return await Create();
        var now = DateTime.UtcNow;
        mission.Status = MissionStatus.Assigned;
        mission.AssignmentDate = now;
        mission.StatusUpdatedAtUtc = now;
        await _mongo.InsertMissionAsync(mission);
        await _mongo.InsertAssignmentAsync(new MissionAssignment { RescueMissionId = mission.Id, AgencyId = agencyId });
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = "Mission created and agency assigned.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, MissionStatus status)
    {
        var mission = await _mongo.RescueMissions.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (mission is null) return NotFound();
        if (mission.Status != status)
        {
            var now = DateTime.UtcNow;
            mission.Status = status;
            mission.StatusUpdatedAtUtc = now;
            if (status == MissionStatus.InProgress && mission.StartedAtUtc is null)
                mission.StartedAtUtc = now;
            mission.CompletedAtUtc = status == MissionStatus.Completed ? now : null;
        }
        await _mongo.RescueMissions.ReplaceOneAsync(x => x.Id == id, mission);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return RedirectToAction(nameof(Index));
    }
}
