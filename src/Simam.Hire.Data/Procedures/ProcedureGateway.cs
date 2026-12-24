// Built by Junaid Malik · Simam Digital
using System.Data;
using System.Diagnostics;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Simam.Hire.Domain.Hires;

namespace Simam.Hire.Data.Procedures;

/// <summary>Opens connections to the Simam Hire database.</summary>
public sealed class SqlConnectionFactory(string connectionString)
{
    public string ConnectionString { get; } = connectionString;

    public async Task<SqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}

/// <summary>
/// Calls T-SQL stored procedures through Dapper and records how long each call took in
/// <c>ops.ProcedureTimings</c> (the system dashboard's timing view). Errors the procedures raise on purpose
/// (THROW 50000–50099) carry a message for the user and come back as <see cref="HireRuleException"/>.
/// </summary>
public sealed partial class ProcedureGateway(SqlConnectionFactory connections, TimeProvider clock, ILogger<ProcedureGateway> logger)
{
    private const int CommandTimeoutSeconds = 60;

    static ProcedureGateway() => DateOnlyTypeHandler.Register();

    public async Task<IReadOnlyList<T>> QueryAsync<T>(string procedure, object? parameters, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        var started = Stopwatch.GetTimestamp();
        try
        {
            var rows = (await connection.QueryAsync<T>(new CommandDefinition(
                procedure, parameters, commandType: CommandType.StoredProcedure,
                commandTimeout: CommandTimeoutSeconds, cancellationToken: cancellationToken))).AsList();
            await RecordAsync(connection, procedure, started, rows.Count, failed: false);
            return rows;
        }
        catch (SqlException ex)
        {
            await RecordAsync(connection, procedure, started, 0, failed: true);
            throw Translate(procedure, ex);
        }
    }

    public async Task<T> QuerySingleAsync<T>(string procedure, object? parameters, CancellationToken cancellationToken)
    {
        var rows = await QueryAsync<T>(procedure, parameters, cancellationToken);
        return rows.Count == 1
            ? rows[0]
            : throw new InvalidOperationException($"{procedure} returned {rows.Count} rows; expected one.");
    }

    private Exception Translate(string procedure, SqlException ex)
    {
        if (ex.Number is >= 50000 and < 50100)
        {
            return new HireRuleException(ex.Message);
        }

        LogProcedureFailed(logger, procedure, ex.Number, ex);
        return ex;
    }

    private async Task RecordAsync(SqlConnection connection, string procedure, long started, int rows, bool failed)
    {
        var elapsed = Stopwatch.GetElapsedTime(started);
        try
        {
            // Best effort: losing a timing row must never fail the user's request.
            await connection.ExecuteAsync(
                "INSERT ops.ProcedureTimings ([Procedure], At, DurationMs, [Rows], Failed) VALUES (@procedure, @at, @ms, @rows, @failed);",
                new { procedure, at = clock.GetUtcNow(), ms = (int)Math.Ceiling(elapsed.TotalMilliseconds), rows, failed });
        }
        catch (SqlException ex)
        {
            LogTimingNotRecorded(logger, procedure, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Stored procedure {Procedure} failed with SQL error {Number}")]
    private static partial void LogProcedureFailed(ILogger logger, string procedure, int number, Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not record the timing for {Procedure}")]
    private static partial void LogTimingNotRecorded(ILogger logger, string procedure, Exception ex);
}

/// <summary>Lets Dapper pass and read <see cref="DateOnly"/> as a SQL <c>date</c>.</summary>
public sealed class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
{
    private static int registered;

    public static void Register()
    {
        if (Interlocked.Exchange(ref registered, 1) == 0)
        {
            SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
            SqlMapper.AddTypeHandler(new NullableDateOnlyTypeHandler());
        }
    }

    public override DateOnly Parse(object value) => value switch
    {
        DateOnly d => d,
        DateTime dt => DateOnly.FromDateTime(dt),
        _ => throw new DataException($"Cannot convert {value.GetType().Name} to DateOnly."),
    };

    public override void SetValue(IDbDataParameter parameter, DateOnly value)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        parameter.DbType = DbType.Date;
        parameter.Value = value.ToDateTime(TimeOnly.MinValue);
    }

    private sealed class NullableDateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly?>
    {
        public override DateOnly? Parse(object value) => value is null or DBNull ? null : new DateOnlyTypeHandler().Parse(value);

        public override void SetValue(IDbDataParameter parameter, DateOnly? value)
        {
            ArgumentNullException.ThrowIfNull(parameter);
            parameter.DbType = DbType.Date;
            parameter.Value = value is { } d ? d.ToDateTime(TimeOnly.MinValue) : DBNull.Value;
        }
    }
}
