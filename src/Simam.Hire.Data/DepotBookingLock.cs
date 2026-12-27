// Built by Junaid Malik · Simam Digital
using System.Data;
using Dapper;
using Simam.Hire.Data.Procedures;
using Simam.Hire.Domain.Hires;

namespace Simam.Hire.Data;

/// <summary>
/// Lets one booking at a time check and take stock at a depot, so two counters can't both book the last unit.
/// The lock belongs to a transaction on its own connection and goes when the holder is disposed; it blocks other
/// bookings at that depot and nothing else.
/// </summary>
public sealed class DepotBookingLock(SqlConnectionFactory connections)
{
    private const int WaitMilliseconds = 10_000;

    public async Task<IAsyncDisposable> HoldAsync(int depotId, CancellationToken ct)
    {
        var connection = await connections.OpenAsync(ct);
        try
        {
            var transaction = await connection.BeginTransactionAsync(ct);
            var parameters = new DynamicParameters(new { Resource = $"hire.booking.{depotId}", LockMode = "Exclusive", LockOwner = "Transaction", LockTimeout = WaitMilliseconds });
            parameters.Add("Result", dbType: DbType.Int32, direction: ParameterDirection.ReturnValue);
            await connection.ExecuteAsync(new CommandDefinition("sp_getapplock", parameters, transaction, commandType: CommandType.StoredProcedure, cancellationToken: ct));
            if (parameters.Get<int>("Result") < 0)
            {
                throw new HireRuleException("Another booking is being saved at this depot. Try again in a moment.");
            }

            // Closing the connection rolls the empty transaction back, which releases the lock.
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
