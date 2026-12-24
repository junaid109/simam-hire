// Built by Junaid Malik · Simam Digital
using Simam.Hire.Domain.Customers;
using Simam.Hire.Domain.Operations;

namespace Simam.Hire.Data.Seeding;

/// <summary>
/// Demo customers and users. Every company and person here is invented. Email addresses use the reserved
/// <c>.example</c> domain and phone numbers come from Ofcom's drama ranges, so nothing can reach a real person.
/// </summary>
internal static class DemoPeople
{
    public sealed record CustomerSeed(
        string Name,
        AccountType Type,
        string Contact,
        string Domain,
        string Phone,
        string Address,
        string Town,
        string Postcode,
        decimal CreditLimit,
        string HomeDepot,
        string? OnStopReason = null);

    public static readonly CustomerSeed[] Customers =
    [
        new("Hartwell Groundworks Ltd", AccountType.Credit, "Priya Raman", "hartwell-groundworks.example", "0113 496 0221", "Unit 4, Cross Green Way", "Leeds", "LS9 0SE", 25000, "LDS"),
        new("Brindle & Sons Builders", AccountType.Credit, "Tom Ashworth", "brindlebuilders.example", "0113 496 0347", "18 Kirkstall Road", "Leeds", "LS4 2AZ", 12000, "LDS"),
        new("Copperbeech Facilities Management", AccountType.Credit, "Grace Okonjo", "copperbeech-fm.example", "0161 496 0412", "2 Wharfside Way", "Manchester", "M17 1AF", 40000, "MCR"),
        new("Ashdown Rail Services", AccountType.Credit, "Liam Doherty", "ashdownrail.example", "0114 496 0158", "Station Yard, Brightside Lane", "Sheffield", "S9 2RX", 60000, "SHF"),
        new("Greyfriars Roofing Co", AccountType.Credit, "Hannah Kowalski", "greyfriars-roofing.example", "01632 960 233", "7 Layerthorpe", "York", "YO31 7UZ", 8000, "YRK"),
        new("Lowmoor Landscapes", AccountType.Credit, "Marcus Bell", "lowmoorlandscapes.example", "0113 496 0590", "Lowmoor Farm, Thorner Lane", "Leeds", "LS14 3JD", 6000, "LDS"),
        new("Tannery Lane Developments", AccountType.Credit, "Aisha Siddiqui", "tannerylane.example", "0161 496 0644", "Tannery Lane Works", "Salford", "M5 4QQ", 35000, "MCR"),
        new("Pennycress Electrical Contractors", AccountType.Credit, "Owen Pritchard", "pennycress-electrical.example", "0114 496 0712", "41 Effingham Street", "Sheffield", "S4 7YP", 15000, "SHF"),
        new("Northgate Drainage Solutions", AccountType.Credit, "Chloe Fairburn", "northgatedrainage.example", "0113 496 0803", "Unit 12, Howley Park", "Morley", "LS27 0BN", 20000, "LDS"),
        new("Quarry Bank Events", AccountType.Credit, "Ravi Chandran", "quarrybank-events.example", "0161 496 0876", "The Old Mill, Styal Road", "Wilmslow", "SK9 4HP", 18000, "MCR"),
        new("Riverside Shopfitting Ltd", AccountType.Credit, "Ellie Marsh", "riversideshopfitting.example", "01632 960 411", "3 Foss Islands Road", "York", "YO31 7UL", 10000, "YRK"),
        new("Moorcroft Housing Association", AccountType.Credit, "Daniel Osei", "moorcroft-housing.example", "0114 496 0931", "Moorcroft House, Castle Square", "Sheffield", "S1 2GH", 30000, "SHF"),
        new("Kingfisher Plumbing & Heating", AccountType.Credit, "Sophie Lindqvist", "kingfisher-ph.example", "0113 496 0964", "22 Roundhay Road", "Leeds", "LS7 1AB", 5000, "LDS",
            "Two invoices over 60 days. Hold until the statement is cleared."),
        new("Wexcombe Civil Engineering", AccountType.Credit, "Ibrahim Haddad", "wexcombe-civils.example", "0161 496 0918", "Barton Dock Road", "Manchester", "M41 7BQ", 75000, "MCR"),
        new("Holly Bank Interiors", AccountType.Credit, "Megan Thwaite", "hollybank-interiors.example", "01632 960 388", "14 Clifton Moor Gate", "York", "YO30 4WY", 7500, "YRK"),
        new("Saltaire Stone Restoration", AccountType.Credit, "Adam Kerrigan", "saltaire-stone.example", "0113 496 0712", "Victoria Mills Yard", "Shipley", "BD18 3LA", 9000, "LDS"),
        new("Don Valley Scaffolding", AccountType.Credit, "Beth Hollis", "donvalleyscaffolding.example", "0114 496 0867", "Sheffield Road Depot", "Rotherham", "S60 1DX", 22000, "SHF"),
        new("Castlefield Property Maintenance", AccountType.Credit, "Nathan Briggs", "castlefield-pm.example", "0161 496 0539", "9 Potato Wharf", "Manchester", "M3 4BD", 12000, "MCR",
            "Credit limit exceeded. Accounts reviewing."),
        new("J. Whitaker (private)", AccountType.Cash, "Jo Whitaker", "mail.example", "07700 900 314", "5 Elmfield Terrace", "Leeds", "LS6 4BG", 0, "LDS"),
        new("Ferrier Garden Services", AccountType.Cash, "Callum Ferrier", "ferrier-gardens.example", "07700 900 582", "Rose Cottage, Main Street", "Haxby", "YO32 2HN", 0, "YRK"),
        new("A. Nowak (private)", AccountType.Cash, "Agnieszka Nowak", "mail.example", "07700 900 147", "61 Abbeydale Road", "Sheffield", "S7 1FE", 0, "SHF"),
        new("Thornbury Joinery", AccountType.Credit, "Peter Lamb", "thornbury-joinery.example", "01632 960 655", "Unit 2, Hospital Fields Road", "York", "YO10 4DZ", 6000, "YRK"),
        new("Ardwick Demolition Ltd", AccountType.Credit, "Kayode Adeyemi", "ardwick-demolition.example", "0161 496 0702", "Pin Mill Brow", "Manchester", "M12 6LR", 45000, "MCR"),
        new("Meanwood Community Trust", AccountType.Credit, "Fiona Galbraith", "meanwood-trust.example", "0113 496 0438", "The Valley Centre", "Leeds", "LS6 4HZ", 3000, "LDS"),
    ];

    public sealed record UserSeed(string Name, string Email, string Role, string? Depot, string? CustomerName = null);

    public const string StaffDomain = "kestrelmoor-hire.example";

    public static readonly UserSeed[] Users =
    [
        new("Chris Lomas", $"chris.lomas@{StaffDomain}", Roles.Administrator, "LDS"),
        new("Daniel Hughes", $"daniel.hughes@{StaffDomain}", Roles.DepotManager, "LDS"),
        new("Fatima Begum", $"fatima.begum@{StaffDomain}", Roles.DepotManager, "MCR"),
        new("Gareth Pryce", $"gareth.pryce@{StaffDomain}", Roles.DepotManager, "SHF"),
        new("Sam Whitfield", $"sam.whitfield@{StaffDomain}", Roles.Counter, "LDS"),
        new("Rachel Ng", $"rachel.ng@{StaffDomain}", Roles.Counter, "SHF"),
        new("Kieran Walsh", $"kieran.walsh@{StaffDomain}", Roles.Counter, "MCR"),
        new("Leah Sutcliffe", $"leah.sutcliffe@{StaffDomain}", Roles.Counter, "YRK"),
        new("Priya Raman", "priya.raman@hartwell-groundworks.example", Roles.Customer, null, "Hartwell Groundworks Ltd"),
        new("Grace Okonjo", "grace.okonjo@copperbeech-fm.example", Roles.Customer, null, "Copperbeech Facilities Management"),
        new("Marcus Bell", "marcus.bell@lowmoorlandscapes.example", Roles.Customer, null, "Lowmoor Landscapes"),
    ];

    public static IReadOnlyList<string> StaffAt(string depot) =>
        Users.Where(u => u.Depot == depot && u.Role is Roles.Counter or Roles.DepotManager).Select(u => u.Name).ToList();
}
