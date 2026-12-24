// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore;
using Simam.Hire.Domain.Hires;

namespace Simam.Hire.IntegrationTests;

/// <summary>The demo seed must finish: a half-seeded database looks fine on the home page and breaks everywhere else.</summary>
public sealed class DemoDataTests(HireApp app)
{
    [Fact]
    public async Task The_demo_seed_runs_to_the_end()
    {
        var counts = await app.WithDbAsync(async db => new
        {
            Contracts = await db.Contracts.CountAsync(),
            OnHire = await db.ContractLines.CountAsync(l => l.Status == ContractLineStatus.OnHire),
            Quotes = await db.Quotes.CountAsync(),
            Invoices = await db.Invoices.CountAsync(),
            Credits = await db.CreditNotes.CountAsync(),
            Runs = await db.InvoiceRuns.CountAsync(),
            Jobs = await db.JobRuns.CountAsync(),
            Audit = await db.AuditLog.CountAsync(),
        });

        counts.Contracts.ShouldBeGreaterThan(100);
        counts.OnHire.ShouldBeGreaterThan(10);
        counts.Quotes.ShouldBeGreaterThan(20);
        counts.Invoices.ShouldBeGreaterThan(50);
        counts.Credits.ShouldBeGreaterThan(0);
        counts.Runs.ShouldBeGreaterThan(0);
        counts.Jobs.ShouldBeGreaterThan(0);
        counts.Audit.ShouldBeGreaterThan(100);
    }

    [Fact]
    public async Task Nothing_in_the_demo_data_happened_in_the_future()
    {
        var now = DateTimeOffset.Now.AddMinutes(1);
        var future = await app.WithDbAsync(async db => new
        {
            Contracts = await db.Contracts.CountAsync(c => c.CreatedAt > now),
            Quotes = await db.Quotes.CountAsync(q => q.CreatedAt > now),
            Movements = await db.AssetMovements.CountAsync(m => m.At > now),
            Audit = await db.AuditLog.CountAsync(a => a.At > now),
            Jobs = await db.JobRuns.CountAsync(j => j.StartedAt > now),
        });
        future.ShouldBe(new { Contracts = 0, Quotes = 0, Movements = 0, Audit = 0, Jobs = 0 });
    }
}
