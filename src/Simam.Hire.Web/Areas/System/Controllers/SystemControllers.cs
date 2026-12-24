// Built by Junaid Malik · Simam Digital
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Simam.Hire.Domain.Operations;
using Simam.Hire.Web.Features.SystemAdmin;
using Simam.Hire.Web.Infrastructure;
using Simam.Hire.Web.Infrastructure.Jobs;

namespace Simam.Hire.Web.Areas.System.Controllers;

/// <summary>Base for system management: administrators only.</summary>
[Area("System")]
[Authorize(Roles = Roles.Administrator)]
public abstract class SystemController : Controller;

public sealed class DashboardController(SystemService system) : SystemController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await system.DashboardAsync(ct));
}

public sealed class HealthController(SystemService system) : SystemController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await system.HealthAsync(ct));
}

public sealed class JobsController(SystemService system, JobRunner runner, ICurrentUser user) : SystemController
{
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["History"] = await system.JobHistoryAsync(ct);
        return View(await system.JobsAsync(ct));
    }

    [HttpPost]
    public async Task<IActionResult> Run(string name, CancellationToken ct)
    {
        if (!JobCatalogue.Names.Contains(name))
        {
            return NotFound();
        }

        var run = await runner.RunAsync(name, user.Name, ct);
        if (run.Succeeded)
        {
            TempData.Success($"{name} finished: {run.Message}");
        }
        else
        {
            TempData.Error($"{name} failed: {run.Message}");
        }

        return RedirectToAction(nameof(Index));
    }
}

public sealed class TimingsController(SystemService system) : SystemController
{
    public async Task<IActionResult> Index(int hours = 24, CancellationToken ct = default) => View(await system.TimingsAsync(hours, ct));
}

public sealed class UsersController(SystemService system) : SystemController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await system.UsersAsync(ct));

    public async Task<IActionResult> Create(CancellationToken ct) => View("Edit", await system.UserFormAsync(new UserEditModel(), null, ct));

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] UserEditModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View("Edit", await system.UserFormAsync(form, null, ct));
        }

        await system.SaveUserAsync(null, form, ct);
        TempData.Success($"{form.DisplayName} added.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var form = await system.EditFormAsync(id, ct);
        return form is null ? NotFound() : View(await system.UserFormAsync(form, id, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, [Bind(Prefix = "Form")] UserEditModel form, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(await system.UserFormAsync(form, id, ct));
        }

        await system.SaveUserAsync(id, form, ct);
        TempData.Success($"{form.DisplayName} saved.");
        return RedirectToAction(nameof(Index));
    }
}

public sealed class AuditController(SystemService system) : SystemController
{
    public async Task<IActionResult> Index(string? q, string? action, int page = 1, CancellationToken ct = default) =>
        View(await system.AuditAsync(q, action, page, ct));
}

public sealed class SettingsController(SystemService system) : SystemController
{
    public async Task<IActionResult> Index(CancellationToken ct) => View(await system.SettingsAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Update(string key, string? value, CancellationToken ct)
    {
        await system.UpdateSettingAsync(key, value, ct);
        TempData.Success($"{key} saved.");
        return RedirectToAction(nameof(Index));
    }
}
