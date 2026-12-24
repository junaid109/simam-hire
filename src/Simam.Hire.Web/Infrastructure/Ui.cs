// Built by Junaid Malik · Simam Digital
using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;

namespace Simam.Hire.Web.Infrastructure;

/// <summary>Formatting for views: money, dates, status words and fleet plates. en-GB throughout.</summary>
public static class Ui
{
    public static readonly CultureInfo Gb = CultureInfo.GetCultureInfo("en-GB");

    public static string Money(decimal value) => value.ToString("C2", Gb);

    public static string Money0(decimal value) => value.ToString("C0", Gb);

    public static string Date(DateOnly value) => value.ToString("d MMM yyyy", Gb);

    public static string Date(DateOnly? value) => value is { } d ? Date(d) : "—";

    public static string ShortDate(DateOnly value) => value.ToString("ddd d MMM", Gb);

    public static string When(DateTimeOffset value) => value.ToLocalTime().ToString("d MMM yyyy, HH:mm", Gb);

    public static string When(DateTimeOffset? value) => value is { } v ? When(v) : "never";

    public static string Ago(DateTimeOffset value, DateTimeOffset now)
    {
        var span = now - value;
        return span.TotalMinutes < 1 ? "just now"
            : span.TotalHours < 1 ? $"{(int)span.TotalMinutes} min ago"
            : span.TotalDays < 1 ? $"{(int)span.TotalHours} h ago"
            : span.TotalDays < 2 ? "yesterday"
            : $"{(int)span.TotalDays} days ago";
    }

    public static string Iso(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Iso(DateOnly? value) => value is { } d ? Iso(d) : "";

    public static string Number(decimal value) => value.ToString("N0", Gb);

    public static string Invariant(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>A grey status pill with words, or a red one for an alarm.</summary>
    public static IHtmlContent State(string words, bool alarm = false) =>
        new HtmlString($"<span class=\"state{(alarm ? " state-alarm" : "")}\">{HtmlEncoder.Default.Encode(words)}</span>");

    public static string Initials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "?",
            1 => parts[0][..1].ToUpperInvariant(),
            _ => (parts[0][..1] + parts[^1][..1]).ToUpperInvariant(),
        };
    }
}
