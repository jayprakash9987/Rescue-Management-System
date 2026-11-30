using DisasterRescueSystem.Data;
using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;

namespace DisasterRescueSystem.Controllers.Api;
[ApiController]
[Route("api/disasters")]
public class DisasterApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IHubContext<RescueHub> _hub;
    public DisasterApiController(ApplicationDbContext db, IHubContext<RescueHub> hub)
    {
        _db = db;
        _hub = hub;
    }
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _db.DisasterAlerts.AsNoTracking().ToListAsync());
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _db.DisasterAlerts.FindAsync(id) is { } alert ? Ok(alert) : NotFound();
    [HttpPost]
    [Authorize(Roles = "SuperAdmin,EmergencyAuthority,RescueAgency,RescueTeam")]
    public async Task<IActionResult> Create(DisasterAlert alert)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        alert.Id = 0;
        alert.DateTime = DateTime.UtcNow;
        alert.IsActive = true;
        _db.DisasterAlerts.Add(alert);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("NewDisasterAlert", alert);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return CreatedAtAction(nameof(Get), new { id = alert.Id }, alert);
    }
    [HttpPut("{id:int}")]
    [Authorize(Roles = "SuperAdmin,EmergencyAuthority,RescueAgency,RescueTeam")]
    public async Task<IActionResult> Update(int id, DisasterAlert alert)
    {
        if (id != alert.Id) return BadRequest();
        _db.Entry(alert).State = EntityState.Modified;
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
}
