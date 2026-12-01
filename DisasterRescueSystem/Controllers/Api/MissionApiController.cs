using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers.Api;
[ApiController]
[Route("api/missions")]
public class MissionApiController : ControllerBase
{
    private readonly MongoOperationalStore _mongo;
    private readonly IHubContext<RescueHub> _hub;
    public MissionApiController(MongoOperationalStore mongo, IHubContext<RescueHub> hub) { _mongo = mongo; _hub = hub; }
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _mongo.GetMissionsWithAssignmentsAsync());
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _mongo.GetMissionWithAssignmentsAsync(id) is { } mission ? Ok(mission) : NotFound();
    [HttpPost]
    public async Task<IActionResult> Create(RescueMission mission)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var now = DateTime.UtcNow;
        mission.Id = 0;
        mission.AssignmentDate = now;
        mission.StatusUpdatedAtUtc = now;
        mission.StartedAtUtc = mission.Status == MissionStatus.InProgress ? now : null;
        mission.CompletedAtUtc = mission.Status == MissionStatus.Completed ? now : null;
        await _mongo.InsertMissionAsync(mission);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return CreatedAtAction(nameof(Get), new { id = mission.Id }, mission);
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, RescueMission mission)
    {
        if (id != mission.Id) return BadRequest();
        var existing = await _mongo.RescueMissions.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (existing is null) return NotFound();
        var previousStatus = existing.Status;
        var startedAtUtc = existing.StartedAtUtc;
        var completedAtUtc = existing.CompletedAtUtc;
        var statusUpdatedAtUtc = existing.StatusUpdatedAtUtc;
        existing.Title = mission.Title;
        existing.Description = mission.Description;
        existing.Location = mission.Location;
        existing.Latitude = mission.Latitude;
        existing.Longitude = mission.Longitude;
        existing.Priority = mission.Priority;
        existing.Status = mission.Status;
        existing.DisasterAlertId = mission.DisasterAlertId;
        existing.StartedAtUtc = startedAtUtc;
        existing.CompletedAtUtc = completedAtUtc;
        existing.StatusUpdatedAtUtc = statusUpdatedAtUtc;
        if (previousStatus != existing.Status)
        {
            var now = DateTime.UtcNow;
            existing.StatusUpdatedAtUtc = now;
            if (existing.Status == MissionStatus.InProgress && existing.StartedAtUtc is null)
                existing.StartedAtUtc = now;
            existing.CompletedAtUtc = existing.Status == MissionStatus.Completed ? now : null;
        }
        await _mongo.RescueMissions.ReplaceOneAsync(x => x.Id == id, existing);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var mission = await _mongo.RescueMissions.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (mission is null) return NotFound();
        await _mongo.MissionAssignments.DeleteManyAsync(x => x.RescueMissionId == id);
        await _mongo.MissionReports.DeleteManyAsync(x => x.RescueMissionId == id);
        await _mongo.RescueMissions.DeleteOneAsync(x => x.Id == id);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
}
