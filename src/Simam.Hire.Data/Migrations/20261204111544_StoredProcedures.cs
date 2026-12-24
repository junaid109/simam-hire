// Built by Junaid Malik · Simam Digital
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Simam.Hire.Data.Migrations;

/// <summary>
/// Applies the hand-written T-SQL from <c>Sql/</c>: the hire-charge, day-tally and commitment functions, and the
/// availability, calendar, utilisation, invoicing, credit-note, KPI and overdue procedures.
/// </summary>
public partial class StoredProcedures : Migration
{
    private static readonly string[] Procedures =
    [
        "usp_GetOverdueHires", "usp_GetBackOfficeKpis", "usp_IssueCreditNote", "usp_RunInvoicing",
        "usp_GetUtilisation", "usp_GetAvailabilityCalendar", "usp_GetAvailability",
    ];

    private static readonly string[] Functions = ["itvf_Commitments", "itvf_Days", "itvf_HireCharge"];

    protected override void Up(MigrationBuilder migrationBuilder) => SqlScripts.ApplyAll(migrationBuilder);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var procedure in Procedures)
        {
            migrationBuilder.Sql($"DROP PROCEDURE IF EXISTS hire.{procedure};");
        }

        foreach (var function in Functions)
        {
            migrationBuilder.Sql($"DROP FUNCTION IF EXISTS hire.{function};");
        }
    }
}
