using DisasterRescueSystem.Data;
using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Controllers.Api;

[ApiController]
[Route("api/agencies")]
public class AgencyApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IHubContext<RescueHub> _hub;
    public AgencyApiController(ApplicationDbContext db, IHubContext<RescueHub> hub) { _db = db; _hub = hub; }
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _db.Agencies.AsNoTracking().ToListAsync());
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _db.Agencies.FindAsync(id) is { } agency ? Ok(agency) : NotFound();
    [HttpPost]
    public async Task<IActionResult> Create(Agency agency)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        agency.Id = 0;
        agency.RegisteredAtUtc = DateTime.UtcNow;
        _db.Agencies.Add(agency);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return CreatedAtAction(nameof(Get), new { id = agency.Id }, agency);
    }
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, Agency agency)
    {
        if (id != agency.Id) return BadRequest();
        var existing = await _db.Agencies.FindAsync(id);
        if (existing is null) return NotFound();
        agency.RegisteredAtUtc = existing.RegisteredAtUtc;
        _db.Entry(existing).CurrentValues.SetValues(agency);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var agency = await _db.Agencies.FindAsync(id);
        if (agency is null) return NotFound();
        _db.Agencies.Remove(agency);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
}
