// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Domain.Catalogue;

/// <summary>A branch that holds stock and serves customers.</summary>
public class Depot
{
    public int Id { get; set; }

    /// <summary>Short branch code shown on paperwork, for example <c>LDS</c>.</summary>
    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public string Town { get; set; } = "";

    public string Postcode { get; set; } = "";

    public string Phone { get; set; } = "";

    public bool IsActive { get; set; } = true;
}

/// <summary>A family of equipment in the catalogue, such as access platforms or compaction.</summary>
public class EquipmentCategory
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>URL segment for the portal, for example <c>access-platforms</c>.</summary>
    public string Slug { get; set; } = "";

    public string Summary { get; set; } = "";

    /// <summary>Name of the line icon drawn for this category (see <c>_CategoryIcon.cshtml</c>).</summary>
    public string Icon { get; set; } = "box";

    public int SortOrder { get; set; }

    public List<EquipmentModel> Models { get; } = [];
}

/// <summary>
/// A hireable product line in the catalogue. Serialised models are tracked unit by unit as <see cref="Asset"/>
/// rows; bulk models (barriers, props, trench sheets) are tracked as a quantity per depot in <see cref="BulkStock"/>.
/// </summary>
public class EquipmentModel
{
    public int Id { get; set; }

    public int CategoryId { get; set; }

    public EquipmentCategory? Category { get; set; }

    /// <summary>Catalogue code, for example <c>EXC-015</c>.</summary>
    public string Code { get; set; } = "";

    public string Name { get; set; } = "";

    public string Description { get; set; } = "";

    /// <summary>Key specifications as "label: value" pairs, one per line.</summary>
    public string Specifications { get; set; } = "";

    public decimal DayRate { get; set; }

    public decimal WeekRate { get; set; }

    public decimal Deposit { get; set; }

    public bool IsSerialised { get; set; } = true;

    /// <summary>Needs a trained operator or a ticket (CPCS, IPAF, PASMA) on site.</summary>
    public string? TicketRequired { get; set; }

    public bool IsActive { get; set; } = true;

    public List<Asset> Assets { get; } = [];
}

/// <summary>Lifecycle state of one serialised unit.</summary>
public enum AssetStatus
{
    Available = 0,
    OnHire = 1,
    InWorkshop = 2,
    Quarantined = 3,
    Retired = 4,
}

/// <summary>One physical, serialised unit of an <see cref="EquipmentModel"/>.</summary>
public class Asset
{
    public int Id { get; set; }

    public int ModelId { get; set; }

    public EquipmentModel? Model { get; set; }

    public int DepotId { get; set; }

    public Depot? Depot { get; set; }

    /// <summary>The fleet number painted on the machine, for example <c>EXC015-07</c>.</summary>
    public string AssetTag { get; set; } = "";

    public string SerialNumber { get; set; } = "";

    public AssetStatus Status { get; set; }

    public int? HoursMeter { get; set; }

    public DateOnly? LastInspection { get; set; }

    public DateOnly? NextInspectionDue { get; set; }

    public DateOnly PurchasedOn { get; set; }
}

/// <summary>Quantity of a non-serialised (bulk) model held at a depot.</summary>
public class BulkStock
{
    public int Id { get; set; }

    public int ModelId { get; set; }

    public EquipmentModel? Model { get; set; }

    public int DepotId { get; set; }

    public Depot? Depot { get; set; }

    public int Quantity { get; set; }
}
