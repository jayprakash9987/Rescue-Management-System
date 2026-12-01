using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers.Api;
[ApiController]
[Route("api/locations")]
public class LocationApiController : ControllerBase
{
    private readonly MongoOperationalStore _mongo;
    public LocationApiController(MongoOperationalStore mongo) => _mongo = mongo;
    [HttpGet] public async Task<IActionResult> GetAll() => Ok(await _mongo.AgencyLocations.Find(FilterDefinition<AgencyLocation>.Empty).ToListAsync());
    [HttpPost]
    public async Task<IActionResult> Create(AgencyLocation location) { location.UpdatedAt = DateTime.UtcNow; await _mongo.InsertLocationAsync(location); return CreatedAtAction(nameof(Get), new { id = location.Id }, location); }
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id) => await _mongo.AgencyLocations.Find(x => x.Id == id).FirstOrDefaultAsync() is { } location ? Ok(location) : NotFound();
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, AgencyLocation location)
    { if (id != location.Id) return BadRequest(); if (await _mongo.AgencyLocations.Find(x => x.Id == id).FirstOrDefaultAsync() is null) return NotFound(); location.UpdatedAt = DateTime.UtcNow; await _mongo.AgencyLocations.ReplaceOneAsync(x => x.Id == id, location); return NoContent(); }
}
