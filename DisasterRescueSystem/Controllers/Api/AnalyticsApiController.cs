using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers.Api;

[ApiController]
[Route("api/analytics")]
public class AnalyticsApiController : ControllerBase
{
    private readonly MongoOperationalStore _mongo;
    private readonly ILogger<AnalyticsApiController> _logger;

    public AnalyticsApiController(MongoOperationalStore mongo, ILogger<AnalyticsApiController> logger)
    {
        _mongo = mongo;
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
            var alertsTask = _mongo.DisasterAlerts.Find(FilterDefinition<DisasterAlert>.Empty).ToListAsync();
            var missionsTask = _mongo.RescueMissions.Find(FilterDefinition<RescueMission>.Empty).ToListAsync();
            var agenciesTask = _mongo.Agencies.Find(FilterDefinition<Agency>.Empty).ToListAsync();
            var resourcesTask = _mongo.Resources.Find(FilterDefinition<Resource>.Empty).ToListAsync();
            var assignmentsTask = _mongo.MissionAssignments.Find(FilterDefinition<MissionAssignment>.Empty).ToListAsync();
            await Task.WhenAll(alertsTask, missionsTask, agenciesTask, resourcesTask, assignmentsTask);

            var allAlerts = await alertsTask;
            var allMissions = await missionsTask;
            var allAgencies = await agenciesTask;
            var resources = await resourcesTask;
            var assignments = await assignmentsTask;
            var alerts = allAlerts.Where(x => x.DateTime >= from && x.DateTime < until).ToList();
            var missions = allMissions.Where(x => x.AssignmentDate >= from && x.AssignmentDate < until).ToList();
            var agenciesInPeriod = allAgencies.Count(x => x.RegisteredAtUtc >= from && x.RegisteredAtUtc < until);
            var agencyCount = allAgencies.Count;
            var alertCount = alerts.Count;
            var activeMissions = missions.Count(x => x.Status != MissionStatus.Completed && x.Status != MissionStatus.Cancelled);
            var completedMissions = missions.Count(x => x.Status == MissionStatus.Completed);
            var resourceTotals = new
            {
                Records = resources.Count,
                Available = resources.Sum(x => x.AvailableQuantity),
                Allocated = resources.Sum(x => x.AllocatedQuantity),
                Deployed = resources.Sum(x => x.DeployedQuantity)
            };

            var dailyAlertRows = alerts
                .GroupBy(x => x.DateTime.Date)
                .Select(group => new { Date = group.Key, Count = group.Count() })
                .OrderBy(x => x.Date)
                .ToList();
            var alertTrend = ToCountTrend(dailyAlertRows.Select(x => (x.Date, x.Count)), granularity);

            var statusRows = missions
                .GroupBy(x => x.Status)
                .Select(group => new { Status = group.Key, Count = group.Count() })
                .OrderBy(x => x.Status)
                .ToList();

            var missionById = allMissions.ToDictionary(x => x.Id);
            var agencyById = allAgencies.ToDictionary(x => x.Id);
            var agencyMissionRows = assignments
                .Where(x => missionById.ContainsKey(x.RescueMissionId)
                    && agencyById.ContainsKey(x.AgencyId)
                    && missionById[x.RescueMissionId].AssignmentDate >= from
                    && missionById[x.RescueMissionId].AssignmentDate < until)
                .Select(x => new
                {
                    Agency = agencyById[x.AgencyId].Name,
                    MissionId = x.RescueMissionId
                });
            var agencyPerformance = agencyMissionRows
                .GroupBy(x => x.Agency)
                .Select(group => new { Agency = group.Key, Missions = group.Count() })
                .OrderByDescending(x => x.Missions)
                .ThenBy(x => x.Agency)
                .Take(10)
                .ToList();

            var startedMissionRows = allMissions
                .Where(x => x.StartedAtUtc.HasValue
                    && x.StartedAtUtc >= from
                    && x.StartedAtUtc < until
                    && x.StartedAtUtc >= x.AssignmentDate)
                .Select(x => new { StartedAtUtc = x.StartedAtUtc!.Value, x.AssignmentDate })
                .ToList();
            var responseTrend = startedMissionRows
                .GroupBy(x => BucketStart(x.StartedAtUtc, granularity))
                .OrderBy(group => group.Key)
                .Select(group => new
                {
                    Date = group.Key,
                    AverageHours = Math.Round(group.Average(x => (x.StartedAtUtc - x.AssignmentDate).TotalHours), 2)
                })
                .ToList();

            var completedRows = allMissions
                .Where(x => x.CompletedAtUtc.HasValue && x.CompletedAtUtc >= from && x.CompletedAtUtc < until)
                .Select(x => new { CompletedAtUtc = x.CompletedAtUtc!.Value })
                .ToList();
            var completionTrend = ToCountTrend(
                completedRows.Select(x => (x.CompletedAtUtc, 1)),
                granularity);

            var categoryRows = alerts
                .GroupBy(x => x.DisasterType)
                .Select(group => new { Category = group.Key, Count = group.Count() })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Category)
                .ToList();

            var recentAlertRows = alerts
                .OrderByDescending(x => x.DateTime)
                .Take(8)
                .Select(x => new { x.Title, x.DisasterType, x.DateTime, x.Severity, x.IsActive })
                .ToList();
            var recentMissionRows = allMissions
                .Where(x => (x.StatusUpdatedAtUtc ?? x.AssignmentDate) >= from
                    && (x.StatusUpdatedAtUtc ?? x.AssignmentDate) < until)
                .OrderByDescending(x => x.StatusUpdatedAtUtc ?? x.AssignmentDate)
                .Take(8)
                .Select(x => new { x.Title, x.Status, UpdatedAt = x.StatusUpdatedAtUtc ?? x.AssignmentDate })
                .ToList();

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
        catch (MongoException ex)
        {
            _logger.LogError(ex, "MongoDB was unavailable while loading reports and analytics.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Analytics data is temporarily unavailable because MongoDB could not be reached." });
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
