using System.Diagnostics;
using System.Data.Common;
using DisasterRescueSystem.Data;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<HomeController> _logger;
    public HomeController(ApplicationDbContext db, ILogger<HomeController> logger) { _db = db; _logger = logger; }

    public async Task<IActionResult> Index()
    {
        ViewBag.RegisteredAgencies = await _db.Agencies.CountAsync();
        ViewBag.VerifiedAgencies = await _db.Agencies.CountAsync(x => x.Status == AgencyStatus.Approved);
        ViewBag.PendingApprovals = await _db.Agencies.CountAsync(x => x.Status == AgencyStatus.Pending);
        ViewBag.ActiveAlerts = await _db.DisasterAlerts.CountAsync(x => x.IsActive);
        ViewBag.ActiveMissions = await _db.RescueMissions.CountAsync(x => x.Status != MissionStatus.Completed && x.Status != MissionStatus.Cancelled);
        ViewBag.CompletedMissions = await _db.RescueMissions.CountAsync(x => x.Status == MissionStatus.Completed);
        ViewBag.TotalTeams = await _db.RescueTeams.CountAsync();
        ViewBag.AvailableTeams = await _db.RescueTeams.CountAsync(x => x.IsAvailable);
        ViewBag.DeployedTeams = await _db.RescueTeams.CountAsync(x => !x.IsAvailable);
        ViewBag.DeployedResources = await _db.Resources.SumAsync(x => (int?)x.DeployedQuantity) ?? 0;
        ViewBag.AvailableResources = await _db.Resources.SumAsync(x => (int?)x.AvailableQuantity) ?? 0;
        ViewBag.RecentAlerts = await _db.DisasterAlerts.OrderByDescending(x => x.DateTime).Take(5).ToListAsync();
        ViewBag.RecentMissions = await _db.RescueMissions.OrderByDescending(x => x.AssignmentDate).Take(5).ToListAsync();
        ViewBag.Agencies = await _db.Agencies
            .AsNoTracking()
            .Include(x => x.Locations)
            .OrderBy(x => x.Name)
            .ToListAsync();
        return View();
    }

    public IActionResult Privacy() => RedirectToAction(nameof(Reports));

    public async Task<IActionResult> Reports()
    {
        try
        {
            ViewBag.ActiveAlerts = await _db.DisasterAlerts.CountAsync(x => x.IsActive);
        }
        catch (DbException ex)
        {
            _logger.LogWarning(ex, "SQL Server was unavailable while rendering reports navigation.");
            ViewBag.ActiveAlerts = 0;
        }
        return View("Privacy");
    }
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
