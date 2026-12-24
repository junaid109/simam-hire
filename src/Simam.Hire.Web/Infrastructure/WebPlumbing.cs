// Built by Junaid Malik · Simam Digital
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Simam.Hire.Domain.Hires;

namespace Simam.Hire.Web.Infrastructure;

/// <summary>One-shot messages shown at the top of the next page.</summary>
public static class Flash
{
    public const string SuccessKey = "flash.success";
    public const string ErrorKey = "flash.error";

    public static void Success(this ITempDataDictionary tempData, string message)
    {
        ArgumentNullException.ThrowIfNull(tempData);
        tempData[SuccessKey] = message;
    }

    public static void Error(this ITempDataDictionary tempData, string message)
    {
        ArgumentNullException.ThrowIfNull(tempData);
        tempData[ErrorKey] = message;
    }
}

/// <summary>
/// A business rule said no (<see cref="HireRuleException"/>, from the domain or from a stored procedure's THROW).
/// Shows the reason and returns the user to the page they posted from, so controllers stay free of try/catch.
/// </summary>
public sealed class HireRuleExceptionFilter(ITempDataDictionaryFactory tempDataFactory) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Exception is not HireRuleException rule)
        {
            return;
        }

        tempDataFactory.GetTempData(context.HttpContext).Error(rule.Message);
        var request = context.HttpContext.Request;
        var back = request.Headers.Referer.ToString();
        var target = Uri.TryCreate(back, UriKind.Absolute, out var uri) && uri.Host == request.Host.Host
            ? uri.PathAndQuery
            : request.Path.ToString();
        context.Result = new LocalRedirectResult(target);
        context.ExceptionHandled = true;
    }
}

/// <summary>A page of results.</summary>
public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int Total)
{
    public int Pages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));

    public bool HasPrevious => PageNumber > 1;

    public bool HasNext => PageNumber < Pages;
}

public static class SecurityHeaders
{
    /// <summary>Strict defaults: no framing, no sniffing, scripts and styles from this site only.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            headers.ContentSecurityPolicy =
                "default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'self'; font-src 'self'; " +
                "frame-ancestors 'none'; form-action 'self'; base-uri 'self'";
            await next();
        });
}
