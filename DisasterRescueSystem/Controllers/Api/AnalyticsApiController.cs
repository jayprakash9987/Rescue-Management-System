using System.Data.Common;
using DisasterRescueSystem.Data;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Controllers.Api;

[ApiController]
[Route("api/analytics")]
public class AnalyticsApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<AnalyticsApiController> _logger;

    public AnalyticsApiController(ApplicationDbContext db, ILogger<AnalyticsApiController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Get(
        [FromQuery] string range = "7d",
        [FromQuery] string granularity = "day",
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null)
    {
        if (!TryResolveRange(range, startDate, endDate, out var from, out var until, out var rangeError))
            return BadRequest(new { message = rangeError });
        if (granularity is not ("day" or "week" or "month"))
            return BadRequest(new { message = "Granularity must be day, week, or month." });

        try
        {
            var alerts = _db.DisasterAlerts.AsNoTracking()
                .Where(x => x.DateTime >= from && x.DateTime < until);
            var missions = _db.RescueMissions.AsNoTracking()
                .Where(x => x.AssignmentDate >= from && x.AssignmentDate < until);
            var agencies = _db.Agencies.AsNoTracking()
                .Where(x => x.RegisteredAtUtc >= from && x.RegisteredAtUtc < until);

            var agencyCount = await _db.Agencies.CountAsync();
            var agenciesInPeriod = await agencies.CountAsync();
            var alertCount = await alerts.CountAsync();
            var activeMissions = await missions.CountAsync(x =>
                x.Status != MissionStatus.Completed && x.Status != MissionStatus.Cancelled);
            var completedMissions = await missions.CountAsync(x => x.Status == MissionStatus.Completed);
            var resourceTotals = await _db.Resources.AsNoTracking()
                .GroupBy(_ => 1)
                .Select(group => new
                {
                    Records = group.Count(),
                    Available = group.Sum(x => x.AvailableQuantity),
                    Allocated = group.Sum(x => x.AllocatedQuantity),
                    Deployed = group.Sum(x => x.DeployedQuantity)
                })
                .FirstOrDefaultAsync();

            var dailyAlertRows = await alerts
                .GroupBy(x => x.DateTime.Date)
                .Select(group => new { Date = group.Key, Count = group.Count() })
                .OrderBy(x => x.Date)
                .ToListAsync();
            var alertTrend = ToCountTrend(dailyAlertRows.Select(x => (x.Date, x.Count)), granularity);

            var statusRows = await missions
                .GroupBy(x => x.Status)
                .Select(group => new { Status = group.Key, Count = group.Count() })
                .OrderBy(x => x.Status)
                .ToListAsync();

            var agencyPerformance = await _db.MissionAssignments.AsNoTracking()
                .Where(x => x.RescueMission != null
                    && x.RescueMission.AssignmentDate >= from
                    && x.RescueMission.AssignmentDate < until)
                .GroupBy(x => x.Agency!.Name)
                .Select(group => new { Agency = group.Key, Missions = group.Count() })
                .OrderByDescending(x => x.Missions)
                .ThenBy(x => x.Agency)
                .Take(10)
                .ToListAsync();

            var startedMissionRows = await _db.RescueMissions.AsNoTracking()
                .Where(x => x.StartedAtUtc.HasValue
                    && x.StartedAtUtc >= from
                    && x.StartedAtUtc < until
                    && x.StartedAtUtc >= x.AssignmentDate)
                .Select(x => new { StartedAtUtc = x.StartedAtUtc!.Value, x.AssignmentDate })
                .ToListAsync();
            var responseTrend = startedMissionRows
                .GroupBy(x => BucketStart(x.StartedAtUtc, granularity))
                .OrderBy(group => group.Key)
                .Select(group => new
                {
                    Date = group.Key,
                    AverageHours = Math.Round(group.Average(x => (x.StartedAtUtc - x.AssignmentDate).TotalHours), 2)
                })
                .ToList();

            var completedRows = await _db.RescueMissions.AsNoTracking()
                .Where(x => x.CompletedAtUtc.HasValue && x.CompletedAtUtc >= from && x.CompletedAtUtc < until)
                .Select(x => new { CompletedAtUtc = x.CompletedAtUtc!.Value })
                .ToListAsync();
            var completionTrend = ToCountTrend(
                completedRows.Select(x => (x.CompletedAtUtc, 1)),
                granularity);

            var categoryRows = await alerts
                .GroupBy(x => x.DisasterType)
                .Select(group => new { Category = group.Key, Count = group.Count() })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Category)
                .ToListAsync();

            var recentAlertRows = await alerts
                .OrderByDescending(x => x.DateTime)
                .Take(8)
                .Select(x => new { x.Title, x.DisasterType, x.DateTime, x.Severity, x.IsActive })
                .ToListAsync();
            var recentMissionRows = await _db.RescueMissions.AsNoTracking()
                .Where(x => (x.StatusUpdatedAtUtc ?? x.AssignmentDate) >= from
                    && (x.StatusUpdatedAtUtc ?? x.AssignmentDate) < until)
                .OrderByDescending(x => x.StatusUpdatedAtUtc ?? x.AssignmentDate)
                .Take(8)
                .Select(x => new { x.Title, x.Status, UpdatedAt = x.StatusUpdatedAtUtc ?? x.AssignmentDate })
                .ToListAsync();

            var activities = recentAlertRows.Select(x => new
                {
                    title = x.Title,
                    detail = $"{x.DisasterType} alert · {x.Severity}",
                    status = x.IsActive ? "Active" : "Resolved",
                    type = "alert",
                    timestamp = x.DateTime
                })
                .Concat(recentMissionRows.Select(x => new
                {
                    title = x.Title,
                    detail = "Rescue mission status updated",
                    status = x.Status.ToString(),
                    type = "mission",
                    timestamp = x.UpdatedAt
                }))
                .OrderByDescending(x => x.timestamp)
                .Take(10)
                .ToList();

            return Ok(new
            {
                range = new { start = from, end = until.AddDays(-1) },
                overview = new
                {
                    registeredAgencies = agencyCount,
                    registeredAgenciesInPeriod = agenciesInPeriod,
                    emergencyAlerts = alertCount,
                    activeMissions,
                    completedMissions,
                    availableResources = resourceTotals?.Available ?? 0,
                    allocatedResources = resourceTotals?.Allocated ?? 0,
                    deployedResources = resourceTotals?.Deployed ?? 0
                },
                alertTrend,
                missionStatuses = statusRows.Select(x => new { label = x.Status.ToString(), value = x.Count }),
                agencyPerformance = agencyPerformance.Select(x => new { label = x.Agency, value = x.Missions }),
                resourceAnalytics = new
                {
                    recordCount = resourceTotals?.Records ?? 0,
                    available = resourceTotals?.Available ?? 0,
                    allocated = resourceTotals?.Allocated ?? 0,
                    deployed = resourceTotals?.Deployed ?? 0
                },
                responseTrend = responseTrend.Select(x => new { label = FormatBucket(x.Date, granularity), value = x.AverageHours }),
                completionTrend,
                alertCategories = categoryRows.Select(x => new { label = x.Category, value = x.Count }),
                recentActivities = activities
            });
        }
        catch (DbException ex)
        {
            _logger.LogError(ex, "SQL Server was unavailable while loading reports and analytics.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Analytics data is temporarily unavailable because the operational database could not be reached." });
        }
    }

    private static bool TryResolveRange(
        string range,
        DateTime? startDate,
        DateTime? endDate,
        out DateTime from,
        out DateTime until,
        out string error)
    {
        var today = DateTime.UtcNow.Date;
        switch (range)
        {
            case "today":
                from = today;
                until = today.AddDays(1);
                break;
            case "7d":
                from = today.AddDays(-6);
                until = today.AddDays(1);
                break;
            case "30d":
                from = today.AddDays(-29);
                until = today.AddDays(1);
                break;
            case "6m":
                from = today.AddMonths(-6);
                until = today.AddDays(1);
                break;
            case "custom" when startDate.HasValue && endDate.HasValue:
                from = startDate.Value.Date;
                until = endDate.Value.Date.AddDays(1);
                if (until <= from)
                {
                    error = "The custom start date must be on or before the end date.";
                    return false;
                }
                break;
            case "custom":
                from = until = default;
                error = "Both startDate and endDate are required for a custom range.";
                return false;
            default:
                from = until = default;
                error = "Range must be today, 7d, 30d, 6m, or custom.";
                return false;
        }

        error = string.Empty;
        return true;
    }

    private static IEnumerable<object> ToCountTrend(IEnumerable<(DateTime Date, int Count)> rows, string granularity) =>
        rows.GroupBy(x => BucketStart(x.Date, granularity))
            .OrderBy(group => group.Key)
            .Select(group => (object)new { label = FormatBucket(group.Key, granularity), value = group.Sum(x => x.Count) });

    private static DateTime BucketStart(DateTime date, string granularity) => granularity switch
    {
        "week" => date.Date.AddDays(-(((int)date.DayOfWeek + 6) % 7)),
        "month" => new DateTime(date.Year, date.Month, 1),
        _ => date.Date
    };

    private static string FormatBucket(DateTime date, string granularity) => granularity switch
    {
        "month" => date.ToString("yyyy-MM"),
        "week" => $"Week of {date:yyyy-MM-dd}",
        _ => date.ToString("yyyy-MM-dd")
    };
}
