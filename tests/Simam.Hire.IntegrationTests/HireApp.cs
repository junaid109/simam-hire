// Built by Junaid Malik · Simam Digital
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Simam.Hire.Data;
using Simam.Hire.Domain.Operations;
using Simam.Hire.IntegrationTests;

[assembly: AssemblyFixture(typeof(HireApp))]

namespace Simam.Hire.IntegrationTests;

/// <summary>
/// The whole web app over a throwaway database on the <c>SimamHire</c> LocalDB instance (or the server in
/// <c>HIRE_TEST_SQL</c>). The database is migrated and seeded with the demo data, shared by every test in the run,
/// and dropped at the end. If the server can't be reached, database tests are skipped rather than failed:
/// run <c>scripts/setup-local-db.ps1</c> once to create the instance. Tests never create or start other instances.
/// </summary>
public sealed partial class HireApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string serverConnection;
    private readonly string databaseName = $"SimamHire_Test_{Guid.NewGuid():N}"[..32];

    public HireApp()
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("HIRE_TEST_SQL")
            ?? $@"Server=(localdb)\{HireDatabase.LocalDbInstance};Integrated Security=true;TrustServerCertificate=true")
        {
            InitialCatalog = "",
            ConnectTimeout = 15,
        };
        serverConnection = builder.ConnectionString;
        builder.InitialCatalog = databaseName;
        ConnectionString = builder.ConnectionString;
    }

    public string ConnectionString { get; }

    /// <summary>Why the database tests are skipped, or null when the server is there.</summary>
    public string? Unavailable { get; private set; }

    public async ValueTask InitializeAsync()
    {
        try
        {
            await using var connection = new SqlConnection(serverConnection);
            await connection.OpenAsync();
        }
        catch (SqlException ex)
        {
            Unavailable = $"SQL Server not reachable ({ex.Message.Split('\n')[0].Trim()}). Run scripts/setup-local-db.ps1, or set HIRE_TEST_SQL.";
            return;
        }

        // Starting the server migrates and seeds the throwaway database.
        using var _ = CreateClient();
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        if (Unavailable is not null)
        {
            return;
        }

        SqlConnection.ClearAllPools();
        await using var connection = new SqlConnection(serverConnection);
        await connection.OpenAsync();
        await using var drop = connection.CreateCommand();
        drop.CommandText = $"IF DB_ID(N'{databaseName}') IS NOT NULL BEGIN ALTER DATABASE [{databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{databaseName}]; END";
        await drop.ExecuteNonQueryAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Hire", ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Database:SeedDemoData", "true");
        builder.UseSetting("Auth:DemoSignIn", "true");
        builder.UseSetting("Jobs:Enabled", "false");
    }

    /// <summary>Skips the calling test when there is no database.</summary>
    public void RequireDatabase() => Assert.SkipWhen(Unavailable is not null, Unavailable ?? "");

    /// <summary>A database context for arranging and checking data.</summary>
    public async Task<T> WithDbAsync<T>(Func<HireDbContext, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        RequireDatabase();
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<HireDbContext>());
    }

    /// <summary>A client that keeps cookies and doesn't follow redirects.</summary>
    public HttpClient Anonymous()
    {
        RequireDatabase();
        return CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
    }

    /// <summary>Signs in as the first active seeded user with this role, through the real demo sign-in form.</summary>
    public async Task<HttpClient> SignedInAsAsync(string role)
    {
        RequireDatabase();
        var userId = await WithDbAsync(db => db.Users.Where(u => u.Role == role && u.IsActive).OrderBy(u => u.Id).Select(u => u.Id).FirstAsync());
        var client = Anonymous();
        var response = await client.PostFormAsync("/sign-in", "/sign-in", new() { ["userId"] = userId.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        return client;
    }

    public static Task<HttpClient> CounterAsync(HireApp app) => app.SignedInAsAsync(Roles.Counter);

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    internal static partial Regex AntiforgeryToken();
}

public static class FormPosting
{
    /// <summary>
    /// Loads <paramref name="page"/> and posts the fields to <paramref name="action"/> with the antiforgery token from
    /// that form alone, as a browser would. A token elsewhere on the page (the sign-out form has one) doesn't count.
    /// <paramref name="beforePost"/> runs while the page is open, for changes someone else makes in the meantime.
    /// </summary>
    public static async Task<HttpResponseMessage> PostFormAsync(this HttpClient client, string page, string action, Dictionary<string, string> fields, Func<Task>? beforePost = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(fields);
        var html = await client.GetStringAsync(page);
        var form = html.Split("<form ").Skip(1).Select(f => f.Split("</form>")[0]).FirstOrDefault(f => f.Contains($"action=\"{action}\"", StringComparison.OrdinalIgnoreCase));
        form.ShouldNotBeNull($"No form on {page} posts to {action}.");
        var token = HireApp.AntiforgeryToken().Match(form);
        token.Success.ShouldBeTrue($"The form on {page} that posts to {action} has no antiforgery token.");
        fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        if (beforePost is not null)
        {
            await beforePost();
        }

        using var content = new FormUrlEncodedContent(fields.SelectMany(f => AsBrowserSends(form, f.Key, f.Value)));
        using var request = new HttpRequestMessage(HttpMethod.Post, action) { Content = content };
        request.Headers.Referrer = new Uri(client.BaseAddress!, page);
        return await client.SendAsync(request);
    }

    /// <summary>
    /// A tick box has a hidden "false" beside it. A browser sends both in page order when it's ticked and the server
    /// takes the first, so the order on the page decides whether a tick is ever seen.
    /// </summary>
    private static IEnumerable<KeyValuePair<string, string>> AsBrowserSends(string form, string name, string value)
    {
        var inputs = form.Split("<input ").Skip(1).Select(i => i.Split('>')[0]).Where(i => i.Contains($"name=\"{name}\"", StringComparison.Ordinal)).ToList();
        if (!inputs.Any(i => i.Contains("type=\"checkbox\"", StringComparison.Ordinal)))
        {
            return [new(name, value)];
        }

        return inputs.Where(i => value == "true" || !i.Contains("type=\"checkbox\"", StringComparison.Ordinal))
            .Select(i => new KeyValuePair<string, string>(name, i.Contains("type=\"checkbox\"", StringComparison.Ordinal) ? "true" : "false"));
    }

    /// <summary>The flash message shown after a redirect, read from the page it redirects to.</summary>
    public static async Task<string> FollowAsync(this HttpClient client, HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(response);
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect, await response.Content.ReadAsStringAsync());
        return WebUtility.HtmlDecode(await client.GetStringAsync(response.Headers.Location));
    }
}
