using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers.Api;

[ApiController]
[Route("api/agencies")]
public class AgencyApiController : ControllerBase
{
    private readonly MongoOperationalStore _mongo;
    private readonly IHubContext<RescueHub> _hub;
    public AgencyApiController(MongoOperationalStore mongo, IHubContext<RescueHub> hub) { _mongo = mongo; _hub = hub; }
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _mongo.Agencies.Find(FilterDefinition<Agency>.Empty).ToListAsync());
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _mongo.Agencies.Find(x => x.Id == id).FirstOrDefaultAsync() is { } agency ? Ok(agency) : NotFound();
    [HttpPost]
    public async Task<IActionResult> Create(Agency agency)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        agency.Id = 0;
        agency.RegisteredAtUtc = DateTime.UtcNow;
        await _mongo.InsertAgencyAsync(agency);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return CreatedAtAction(nameof(Get), new { id = agency.Id }, agency);
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, Agency agency)
    {
        if (id != agency.Id) return BadRequest();
        var existing = await _mongo.Agencies.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (existing is null) return NotFound();
        agency.RegisteredAtUtc = existing.RegisteredAtUtc;
        await _mongo.Agencies.ReplaceOneAsync(x => x.Id == id, agency);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var agency = await _mongo.Agencies.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (agency is null) return NotFound();
        await _mongo.Resources.DeleteManyAsync(x => x.AgencyId == id);
        await _mongo.AgencyLocations.DeleteManyAsync(x => x.AgencyId == id);
        await _mongo.RescueTeams.DeleteManyAsync(x => x.AgencyId == id);
        await _mongo.MissionAssignments.DeleteManyAsync(x => x.AgencyId == id);
        await _mongo.Agencies.DeleteOneAsync(x => x.Id == id);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
}
