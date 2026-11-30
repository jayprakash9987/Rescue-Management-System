using DisasterRescueSystem.Data;
using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Controllers.Api;
[ApiController]
[Route("api/missions")]
public class MissionApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IHubContext<RescueHub> _hub;
    public MissionApiController(ApplicationDbContext db, IHubContext<RescueHub> hub) { _db = db; _hub = hub; }
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _db.RescueMissions.AsNoTracking().Include(x => x.Assignments).ToListAsync());
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _db.RescueMissions.Include(x => x.Assignments).FirstOrDefaultAsync(x => x.Id == id) is { } mission ? Ok(mission) : NotFound();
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
        _db.RescueMissions.Add(mission);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return CreatedAtAction(nameof(Get), new { id = mission.Id }, mission);
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, RescueMission mission)
    {
        if (id != mission.Id) return BadRequest();
        var existing = await _db.RescueMissions.FindAsync(id);
        if (existing is null) return NotFound();
        var previousStatus = existing.Status;
        var startedAtUtc = existing.StartedAtUtc;
        var completedAtUtc = existing.CompletedAtUtc;
        var statusUpdatedAtUtc = existing.StatusUpdatedAtUtc;
        _db.Entry(existing).CurrentValues.SetValues(mission);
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
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var mission = await _db.RescueMissions.FindAsync(id);
        if (mission is null) return NotFound();
        _db.RescueMissions.Remove(mission);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
}
