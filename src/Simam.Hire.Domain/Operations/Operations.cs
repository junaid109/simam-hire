// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Domain.Operations;

/// <summary>Roles, from least to most privileged. Stored by name.</summary>
public static class Roles
{
    /// <summary>A customer contact using the portal.</summary>
    public const string Customer = "Customer";

    /// <summary>Counter staff: quotes, contracts, check-out and check-in.</summary>
    public const string Counter = "Counter";

    /// <summary>Depot manager: everything on the counter plus invoicing, credit notes and stock.</summary>
    public const string DepotManager = "DepotManager";

    /// <summary>System administrator: users, settings, jobs and the audit log.</summary>
    public const string Administrator = "Administrator";

    public const string Staff = Counter + "," + DepotManager + "," + Administrator;

    public const string Managers = DepotManager + "," + Administrator;

    public static readonly IReadOnlyList<string> All = [Customer, Counter, DepotManager, Administrator];

    public static string Describe(string role) => role switch
    {
        Customer => "Customer contact",
        Counter => "Counter staff",
        DepotManager => "Depot manager",
        Administrator => "Administrator",
        _ => role,
    };
}

/// <summary>Someone who can sign in: depot staff, or a contact at a customer.</summary>
public class AppUser
{
    public int Id { get; set; }

    public string Email { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Role { get; set; } = Roles.Counter;

    public int? DepotId { get; set; }

    /// <summary>Set for portal users: the customer account they act for.</summary>
    public int? CustomerId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset? LastSignInAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Append-only record of a change. Written in the same transaction as the change it describes.</summary>
public class AuditEntry
{
    public long Id { get; set; }

    public DateTimeOffset At { get; set; }

    public string Actor { get; set; } = "";

    /// <summary>Verb in the past tense, for example <c>ContractCheckedOut</c>.</summary>
    public string Action { get; set; } = "";

    public string EntityType { get; set; } = "";

    public string EntityId { get; set; } = "";

    public string Summary { get; set; } = "";
}

/// <summary>A named setting the administrator can change without a release.</summary>
public class SystemSetting
{
    public string Key { get; set; } = "";

    public string Value { get; set; } = "";

    public string Description { get; set; } = "";

    public DateTimeOffset UpdatedAt { get; set; }

    public string UpdatedBy { get; set; } = "";
}

/// <summary>One execution of a background job.</summary>
public class JobRun
{
    public long Id { get; set; }

    public string JobName { get; set; } = "";

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? FinishedAt { get; set; }

    public bool Succeeded { get; set; }

    public int ItemsAffected { get; set; }

    public string? Message { get; set; }

    public string TriggeredBy { get; set; } = "";
}

/// <summary>Timing of one stored-procedure call, recorded by the Dapper gateway.</summary>
public class ProcedureTiming
{
    public long Id { get; set; }

    public string Procedure { get; set; } = "";

    public DateTimeOffset At { get; set; }

    public int DurationMs { get; set; }

    public int Rows { get; set; }

    public bool Failed { get; set; }
}
