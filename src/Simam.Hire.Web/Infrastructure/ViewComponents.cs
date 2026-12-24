// Built by Junaid Malik · Simam Digital
using Microsoft.AspNetCore.Mvc;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Web.Features.Catalogue;

namespace Simam.Hire.Web.Infrastructure;

/// <summary>The back office's depot filter. The choice is kept in a cookie (see site.js).</summary>
public sealed class DepotSwitchViewComponent(CatalogueService catalogue, ICurrentUser user) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() =>
        View((await catalogue.DepotsAsync(HttpContext.RequestAborted), user.OfficeDepotId));
}

/// <summary>Side navigation for the back office, with live counts for the counter's queues.</summary>
public sealed class OfficeNavViewComponent(IHireProcedures procedures, ICurrentUser user) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() =>
        View(await procedures.GetBackOfficeKpisAsync(user.OfficeDepotId, HttpContext.RequestAborted));
}
