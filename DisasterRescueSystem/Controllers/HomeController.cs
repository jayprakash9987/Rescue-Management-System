using System.Diagnostics;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers;

public class HomeController : Controller
{
    private readonly MongoOperationalStore _mongo;
    public HomeController(MongoOperationalStore mongo) => _mongo = mongo;

    public async Task<IActionResult> Index()
    {
        var agencies = await _mongo.Agencies.Find(FilterDefinition<Agency>.Empty).ToListAsync();
        var alerts = await _mongo.DisasterAlerts.Find(FilterDefinition<DisasterAlert>.Empty).ToListAsync();
        var missions = await _mongo.RescueMissions.Find(FilterDefinition<RescueMission>.Empty).ToListAsync();
        var teams = await _mongo.RescueTeams.Find(FilterDefinition<RescueTeam>.Empty).ToListAsync();
        var resources = await _mongo.Resources.Find(FilterDefinition<Resource>.Empty).ToListAsync();
        ViewBag.RegisteredAgencies = agencies.Count;
        ViewBag.VerifiedAgencies = agencies.Count(x => x.Status == AgencyStatus.Approved);
        ViewBag.PendingApprovals = agencies.Count(x => x.Status == AgencyStatus.Pending);
        ViewBag.ActiveAlerts = alerts.Count(x => x.IsActive);
        ViewBag.ActiveMissions = missions.Count(x => x.Status != MissionStatus.Completed && x.Status != MissionStatus.Cancelled);
        ViewBag.CompletedMissions = missions.Count(x => x.Status == MissionStatus.Completed);
        ViewBag.TotalTeams = teams.Count;
        ViewBag.AvailableTeams = teams.Count(x => x.IsAvailable);
        ViewBag.DeployedTeams = teams.Count(x => !x.IsAvailable);
        ViewBag.DeployedResources = resources.Sum(x => x.DeployedQuantity);
        ViewBag.AvailableResources = resources.Sum(x => x.AvailableQuantity);
        ViewBag.RecentAlerts = alerts.OrderByDescending(x => x.DateTime).Take(5).ToList();
        ViewBag.RecentMissions = missions.OrderByDescending(x => x.AssignmentDate).Take(5).ToList();
        await _mongo.AttachAgencyLocationsAsync(agencies);
        ViewBag.Agencies = agencies.OrderBy(x => x.Name).ToList();
        return View();
    }

    public IActionResult Privacy() => RedirectToAction(nameof(Reports));

    public async Task<IActionResult> Reports()
    {
        var alerts = await _mongo.DisasterAlerts.Find(FilterDefinition<DisasterAlert>.Empty).ToListAsync();
        ViewBag.ActiveAlerts = alerts.Count(x => x.IsActive);
        return View("Privacy");
    }
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
