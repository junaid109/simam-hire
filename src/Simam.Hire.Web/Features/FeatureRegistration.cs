// Built by Junaid Malik · Simam Digital
using Simam.Hire.Web.Features.Billing;
using Simam.Hire.Web.Features.Catalogue;
using Simam.Hire.Web.Features.Contracts;
using Simam.Hire.Web.Features.Customers;
using Simam.Hire.Web.Features.Dashboard;
using Simam.Hire.Web.Features.Portal;
using Simam.Hire.Web.Features.Quotes;
using Simam.Hire.Web.Features.Stock;
using Simam.Hire.Web.Features.SystemAdmin;

namespace Simam.Hire.Web.Features;

public static class FeatureRegistration
{
    /// <summary>Plain service classes, one per feature. Controllers call these and nothing else.</summary>
    public static IServiceCollection AddHireFeatures(this IServiceCollection services)
    {
        services.AddScoped<CatalogueService>();
        services.AddScoped<QuoteService>();
        services.AddScoped<ContractService>();
        services.AddScoped<CustomerService>();
        services.AddScoped<BillingService>();
        services.AddScoped<StockService>();
        services.AddScoped<OfficeDashboardService>();
        services.AddScoped<SystemService>();
        services.AddScoped<PortalService>();
        return services;
    }
}
