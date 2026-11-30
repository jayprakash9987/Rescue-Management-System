using DisasterRescueSystem.Data;
using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Controllers.Api;
[ApiController]
[Route("api/resources")]
[Authorize]
public class ResourceApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IHubContext<RescueHub> _hub;
    public ResourceApiController(ApplicationDbContext db, IHubContext<RescueHub> hub) { _db = db; _hub = hub; }
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _db.Resources.AsNoTracking().Include(x => x.Category).Include(x => x.Agency).ToListAsync());
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _db.Resources.FindAsync(id) is { } resource ? Ok(resource) : NotFound();
    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpPost]
    public async Task<IActionResult> Create(Resource resource)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        resource.Id = 0;
        _db.Resources.Add(resource);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return CreatedAtAction(nameof(Get), new { id = resource.Id }, resource);
    }
    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, Resource resource)
    {
        if (id != resource.Id) return BadRequest();
        var existing = await _db.Resources.FindAsync(id);
        if (existing is null) return NotFound();
        _db.Entry(existing).CurrentValues.SetValues(resource);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var resource = await _db.Resources.FindAsync(id);
        if (resource is null) return NotFound();
        _db.Resources.Remove(resource);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
}
