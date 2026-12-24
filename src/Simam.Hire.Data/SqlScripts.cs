// Built by Junaid Malik · Simam Digital
using System.Reflection;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Simam.Hire.Data;

/// <summary>
/// The hand-written T-SQL (functions and stored procedures) embedded from <c>Sql/</c>. Every script is
/// <c>CREATE OR ALTER</c>, so applying them again is safe; a migration that changes a procedure simply re-applies
/// the scripts (see <c>docs/sql.md</c>).
/// </summary>
public static class SqlScripts
{
    private static readonly Assembly Assembly = typeof(SqlScripts).Assembly;

    /// <summary>Every script, functions first, then procedures, each folder in file-name order.</summary>
    public static IReadOnlyList<(string Name, string Sql)> All()
    {
        var names = Assembly.GetManifestResourceNames()
            .Where(n => n.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n.Contains(".Functions.", StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(n => n, StringComparer.Ordinal)
            .ToList();

        return names.Select(n => (ShortName(n), Read(n))).ToList();
    }

    /// <summary>Applies every script inside a migration.</summary>
    public static void ApplyAll(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        foreach (var (_, sql) in All())
        {
            migrationBuilder.Sql(sql);
        }
    }

    private static string Read(string resource)
    {
        using var stream = Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing embedded script {resource}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string ShortName(string resource)
    {
        var withoutExtension = resource[..^4];
        return withoutExtension[(withoutExtension.LastIndexOf('.') + 1)..];
    }
}
