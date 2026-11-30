using DisasterRescueSystem.Data;
using DisasterRescueSystem.Hubs;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace DisasterRescueSystem.Controllers;

[Authorize]
public class ResourceController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IHubContext<RescueHub> _hub;
    public ResourceController(ApplicationDbContext db, IHubContext<RescueHub> hub) { _db = db; _hub = hub; }

    public async Task<IActionResult> Index() => View(await _db.Resources.AsNoTracking().Include(x => x.Agency).Include(x => x.Category).ToListAsync());

    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        ViewBag.AgencyId = new SelectList(await _db.Agencies.ToListAsync(), "Id", "Name");
        ViewBag.CategoryId = new SelectList(await _db.ResourceCategories.ToListAsync(), "Id", "Name");
        return View(new Resource());
    }

    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Resource resource)
    {
        if (!ModelState.IsValid) return await Create();
        _db.Resources.Add(resource);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        TempData["Success"] = "Resource inventory updated.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "SuperAdmin,RescueAgency")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var resource = await _db.Resources.FindAsync(id);
        if (resource is null) return NotFound();
        _db.Resources.Remove(resource);
        await _db.SaveChangesAsync();
        await _hub.Clients.All.SendAsync("AnalyticsChanged");
        return RedirectToAction(nameof(Index));
    }
}
