// Built by Junaid Malik · Simam Digital
using System.Data;
using Microsoft.Data.SqlClient;

namespace Simam.Hire.Legacy;

/// <summary>
/// Data access the way the counter app always did it: ADO.NET straight from the forms, parameterised SQL, DataTables.
/// Set <c>HIRE_LEGACY_SQL</c> to point it at a different database.
/// </summary>
internal static class Db
{
    private const string DefaultConnectionString =
        @"Server=(localdb)\SimamHire;Database=SimamHire;Trusted_Connection=True;TrustServerCertificate=True";

    public static string ConnectionString =>
        Environment.GetEnvironmentVariable("HIRE_LEGACY_SQL") is { Length: > 0 } custom ? custom : DefaultConnectionString;

    /// <summary>The Windows user name, written as the person who did the work. The old app had no sign-in.</summary>
    public static string CurrentUser => Environment.UserName + " (counter PC)";

    public static SqlConnection Open()
    {
        var connection = new SqlConnection(ConnectionString);
        connection.Open();
        return connection;
    }

    public static DataTable Query(string sql, params SqlParameter[] parameters)
    {
        using var connection = Open();
        using var command = new SqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        using var adapter = new SqlDataAdapter(command);
        var table = new DataTable { Locale = System.Globalization.CultureInfo.CurrentCulture };
        adapter.Fill(table);
        return table;
    }

    public static SqlParameter P(string name, object? value) => new(name, value ?? DBNull.Value);

    public static void Audit(SqlConnection connection, SqlTransaction transaction, string action, string entityType, string entityId, string summary)
    {
        const string sql = """
            INSERT ops.AuditLog (At, Actor, Action, EntityType, EntityId, Summary)
            VALUES (SYSDATETIMEOFFSET(), @actor, @action, @type, @id, @summary);
            """;
        using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.AddRange(
        [
            P("@actor", CurrentUser), P("@action", action), P("@type", entityType), P("@id", entityId),
            P("@summary", summary.Length > 1000 ? summary[..1000] : summary),
        ]);
        command.ExecuteNonQuery();
    }

    public static void Execute(SqlConnection connection, SqlTransaction transaction, string sql, params SqlParameter[] parameters)
    {
        using var command = new SqlCommand(sql, connection, transaction);
        command.Parameters.AddRange(parameters);
        command.ExecuteNonQuery();
    }

    /// <summary>Recalculates a contract's status from its lines, as the old stored-in-the-form logic did.</summary>
    public static void RefreshContractStatus(SqlConnection connection, SqlTransaction transaction, int contractId)
    {
        const string sql = """
            UPDATE hire.Contracts
            SET Status = CASE
                WHEN NOT EXISTS (SELECT 1 FROM hire.ContractLines WHERE ContractId = @id AND Status <> N'Returned' AND Status <> N'Cancelled') THEN N'Closed'
                WHEN EXISTS (SELECT 1 FROM hire.ContractLines WHERE ContractId = @id AND Status = N'Returned') THEN N'PartReturned'
                WHEN EXISTS (SELECT 1 FROM hire.ContractLines WHERE ContractId = @id AND Status IN (N'OnHire', N'OffHired')) THEN N'OnHire'
                ELSE N'Open' END
            WHERE Id = @id;
            """;
        Execute(connection, transaction, sql, P("@id", contractId));
    }

    public static void ShowError(IWin32Window owner, Exception ex) =>
        MessageBox.Show(owner, "Database error:\r\n\r\n" + ex.Message, "Kestrelmoor Hire Counter", MessageBoxButtons.OK, MessageBoxIcon.Error);
}
