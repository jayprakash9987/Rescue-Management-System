using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers.Api;
[ApiController]
[Route("api/disasters")]
public class DisasterApiController : ControllerBase
{
    private readonly MongoOperationalStore _mongo;
    private readonly IHubContext<RescueHub> _hub;
    public DisasterApiController(MongoOperationalStore mongo, IHubContext<RescueHub> hub)
    {
        _mongo = mongo;
        _hub = hub;
    }
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _mongo.DisasterAlerts.Find(FilterDefinition<DisasterAlert>.Empty).ToListAsync());
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _mongo.DisasterAlerts.Find(x => x.Id == id).FirstOrDefaultAsync() is { } alert ? Ok(alert) : NotFound();
    [HttpPost]
    [Authorize(Roles = "SuperAdmin,EmergencyAuthority,RescueAgency,RescueTeam")]
    public async Task<IActionResult> Create(DisasterAlert alert)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        alert.Id = 0;
        alert.DateTime = DateTime.UtcNow;
        alert.IsActive = true;
        await _mongo.InsertAlertAsync(alert);
        await _hub.Clients.All.SendAsync("NewDisasterAlert", alert);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return CreatedAtAction(nameof(Get), new { id = alert.Id }, alert);
    }
    [HttpPut("{id:int}")]
    [Authorize(Roles = "SuperAdmin,EmergencyAuthority,RescueAgency,RescueTeam")]
    public async Task<IActionResult> Update(int id, DisasterAlert alert)
    {
        if (id != alert.Id) return BadRequest();
        if (await _mongo.DisasterAlerts.Find(x => x.Id == id).FirstOrDefaultAsync() is null)
            return NotFound();
        await _mongo.DisasterAlerts.ReplaceOneAsync(x => x.Id == id, alert);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
}
