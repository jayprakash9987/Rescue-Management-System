using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.SignalR;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers;

[Authorize]
public class ResourceController : Controller
{
    private readonly MongoOperationalStore _mongo;
    private readonly IHubContext<RescueHub> _hub;
    public ResourceController(MongoOperationalStore mongo, IHubContext<RescueHub> hub) { _mongo = mongo; _hub = hub; }

    public async Task<IActionResult> Index() => View(await _mongo.GetResourcesWithRelationsAsync());

    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.AgencyId = new SelectList(await _mongo.Agencies.Find(FilterDefinition<Agency>.Empty).ToListAsync(), "Id", "Name");
        ViewBag.CategoryId = new SelectList(await _mongo.ResourceCategories.Find(FilterDefinition<ResourceCategory>.Empty).ToListAsync(), "Id", "Name");
        return View(new Resource());
    }

    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Resource resource)
    {
        if (!ModelState.IsValid) return await Create();
        await _mongo.InsertResourceAsync(resource);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = "Resource inventory updated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var resource = await _mongo.Resources.Find(x => x.Id == id).FirstOrDefaultAsync();
        if (resource is null) return NotFound();
        await _mongo.Resources.DeleteOneAsync(x => x.Id == id);
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return RedirectToAction(nameof(Index));
    }
}
