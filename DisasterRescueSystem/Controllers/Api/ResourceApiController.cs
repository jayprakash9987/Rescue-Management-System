using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers.Api;
[ApiController]
[Route("api/resources")]
[Authorize]
public class ResourceApiController : ControllerBase
{
    private readonly MongoOperationalStore _mongo;
    private readonly IHubContext<RescueHub> _hub;
    public ResourceApiController(MongoOperationalStore mongo, IHubContext<RescueHub> hub) { _mongo = mongo; _hub = hub; }
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _mongo.GetResourcesWithRelationsAsync());
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _mongo.Resources.Find(x => x.Id == id).FirstOrDefaultAsync() is { } resource ? Ok(resource) : NotFound();
    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpPost]
    public async Task<IActionResult> Create(Resource resource)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        resource.Id = 0;
        await _mongo.InsertResourceAsync(resource);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return CreatedAtAction(nameof(Get), new { id = resource.Id }, resource);
    }
    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, Resource resource)
    {
        if (id != resource.Id) return BadRequest();
        var existing = await _mongo.Resources.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (existing is null) return NotFound();
        existing.Name = resource.Name;
        existing.AvailableQuantity = resource.AvailableQuantity;
        existing.AllocatedQuantity = resource.AllocatedQuantity;
        existing.DeployedQuantity = resource.DeployedQuantity;
        existing.AgencyId = resource.AgencyId;
        existing.ResourceCategoryId = resource.ResourceCategoryId;
        await _mongo.Resources.ReplaceOneAsync(x => x.Id == id, existing);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var resource = await _mongo.Resources.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (resource is null) return NotFound();
        await _mongo.Resources.DeleteOneAsync(x => x.Id == id);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return NoContent();
    }
}
