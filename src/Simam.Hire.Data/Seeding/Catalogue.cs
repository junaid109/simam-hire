// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Data.Seeding;

/// <summary>
/// The demo catalogue for Kestrelmoor Hire, a fictional tool and plant hire firm. Rates are pounds excluding VAT,
/// in line with typical UK hire prices in 2026. Product names are generic: no manufacturer is named.
/// </summary>
internal static class DemoCatalogue
{
    public sealed record DepotSeed(string Code, string Name, string Town, string Postcode, string Phone);

    public sealed record CategorySeed(string Slug, string Name, string Icon, string Summary);

    public sealed record ModelSeed(
        string Category,
        string Code,
        string Name,
        decimal Day,
        decimal Week,
        decimal Deposit,
        string Description,
        string Specs,
        string? Ticket = null,
        bool Serialised = true,
        int[]? UnitsPerDepot = null);

    // Phone numbers are from Ofcom's ranges reserved for drama and fiction; they never connect.
    public static readonly DepotSeed[] Depots =
    [
        new("LDS", "Leeds Hunslet", "Leeds", "LS10 1QX", "0113 496 0180"),
        new("SHF", "Sheffield Attercliffe", "Sheffield", "S9 3TY", "0114 496 0420"),
        new("MCR", "Manchester Trafford Park", "Manchester", "M17 1PL", "0161 496 0735"),
        new("YRK", "York Clifton Moor", "York", "YO30 4XB", "01632 960 512"),
    ];

    public static readonly CategorySeed[] Categories =
    [
        new("access-platforms", "Access platforms", "access", "Scissor lifts, boom lifts, towers and podiums for safe work at height."),
        new("earthmoving", "Earthmoving", "digger", "Micro to midi excavators and site dumpers for groundworks and landscaping."),
        new("compaction", "Compaction", "compact", "Plates, rammers and rollers for sub-base, trenches and tarmac."),
        new("power-lighting", "Power and lighting", "power", "Petrol and diesel generators and LED lighting towers."),
        new("breaking-drilling", "Breaking and drilling", "drill", "Breakers, SDS hammers and diamond core drilling."),
        new("cutting", "Cutting", "cut", "Disc cutters and floor saws for concrete, block and asphalt."),
        new("lifting-handling", "Lifting and handling", "lift", "Telehandlers, pallet trucks and material lifts."),
        new("heating-drying", "Heating and drying", "heat", "Dehumidifiers and indirect heaters for drying out and winter working."),
        new("site-safety", "Site and safety", "fence", "Fencing, barriers, props and trench sheets, hired by the piece."),
    ];

    public static readonly ModelSeed[] Models =
    [
        new("access-platforms", "ACC-SC19", "19ft electric scissor lift", 85, 205, 250,
            "Narrow, non-marking electric scissor lift that fits through a standard double door. Ideal for fit-out, ceilings and M&E work indoors.",
            "Working height: 7.6 m\nPlatform capacity: 230 kg (2 people)\nWidth: 0.81 m\nWeight: 1,350 kg\nPower: 24 V battery", "IPAF 3a", true, [4, 3, 3, 2]),
        new("access-platforms", "ACC-SC26", "26ft electric scissor lift", 110, 265, 300,
            "Full-height indoor scissor lift with a roll-out deck extension for reaching over obstacles.",
            "Working height: 9.9 m\nPlatform capacity: 450 kg (2 people)\nWidth: 1.17 m\nWeight: 2,200 kg\nPower: 24 V battery", "IPAF 3a", true, [3, 2, 2, 1]),
        new("access-platforms", "ACC-BM45", "45ft articulated boom lift", 245, 590, 600,
            "Diesel 4x4 articulated boom for outdoor work over obstacles: cladding, steel erection and tree work.",
            "Working height: 15.7 m\nOutreach: 7.5 m\nPlatform capacity: 230 kg\nWeight: 6,800 kg\nPower: diesel, 4x4", "IPAF 3b", true, [2, 1, 2, 0]),
        new("access-platforms", "ACC-TW55", "5.5m alloy mobile tower", 58, 140, 100,
            "Single-width aluminium tower with guardrails and stabilisers, delivered with a build guide.",
            "Platform height: 5.5 m\nPlatform: 1.8 m x 0.85 m\nSafe working load: 275 kg\nAssembly: 3T method", "PASMA", true, [5, 4, 4, 3]),
        new("access-platforms", "ACC-PD01", "Podium step", 18, 40, 30,
            "Folding podium with a guarded platform and lockable castors for plastering, decorating and first-fix.",
            "Platform height: 1.0 m\nSafe working load: 150 kg\nWeight: 32 kg", null, true, [8, 6, 6, 4]),

        new("earthmoving", "EXC-008", "0.8t micro excavator", 95, 230, 300,
            "Fits through a 750 mm gateway with tracks retracted. Supplied with 300 mm, 450 mm and ditching buckets.",
            "Operating weight: 0.8 t\nDig depth: 1.7 m\nMinimum width: 0.7 m\nFuel: diesel", "CPCS A59 or equivalent", true, [3, 2, 2, 2]),
        new("earthmoving", "EXC-015", "1.5t mini excavator", 110, 265, 400,
            "Zero-tail swing mini digger with blade, quick hitch and three buckets. The workhorse of small groundworks.",
            "Operating weight: 1.6 t\nDig depth: 2.3 m\nWidth: 0.99 m\nFuel: diesel", "CPCS A59 or equivalent", true, [4, 3, 3, 2]),
        new("earthmoving", "EXC-030", "3t mini excavator", 145, 350, 500,
            "Rubber-tracked mini excavator with hydraulic quick hitch, piped for a breaker.",
            "Operating weight: 3.0 t\nDig depth: 2.8 m\nWidth: 1.55 m\nFuel: diesel", "CPCS A59 or equivalent", true, [3, 2, 2, 1]),
        new("earthmoving", "EXC-080", "8t midi excavator", 235, 565, 900,
            "Midi excavator for drainage and site strip. Supplied with a tilt-rotator-ready hitch and a grading bucket.",
            "Operating weight: 8.2 t\nDig depth: 4.6 m\nWidth: 2.3 m\nFuel: diesel", "CPCS A59", true, [1, 1, 1, 0]),
        new("earthmoving", "DMP-010", "1t high-tip dumper", 72, 175, 250,
            "Pedestrian tracked dumper with a high-tip skip, for barrowing spoil through tight access.",
            "Payload: 1,000 kg\nTip height: 1.3 m\nWidth: 0.79 m\nFuel: petrol", null, true, [3, 2, 2, 2]),
        new("earthmoving", "DMP-030", "3t swivel-skip dumper", 105, 255, 450,
            "Site dumper with a swivel skip, ROPS frame, seat-belt interlock and beacon.",
            "Payload: 3,000 kg\nSkip: 180-degree swivel\nWeight: 2,400 kg\nFuel: diesel", "CPCS A09", true, [2, 2, 2, 1]),

        new("compaction", "CMP-PL60", "60kg plate compactor", 28, 68, 60,
            "Petrol vibrating plate for block paving, sub-base and patching. Water tank for tarmac work.",
            "Plate: 500 mm x 450 mm\nCentrifugal force: 10 kN\nWeight: 60 kg\nFuel: petrol", null, true, [6, 4, 4, 3]),
        new("compaction", "CMP-RM01", "Trench rammer", 42, 100, 80,
            "Four-stroke trench rammer for backfilling narrow trenches and around services.",
            "Shoe: 280 mm\nImpact force: 14 kN\nWeight: 67 kg\nFuel: petrol", null, true, [3, 2, 2, 1]),
        new("compaction", "CMP-RL80", "800mm twin-drum roller", 78, 190, 300,
            "Pedestrian double-drum vibrating roller for paths, car parks and patch repairs.",
            "Drum width: 800 mm\nWeight: 750 kg\nFuel: diesel", null, true, [2, 1, 1, 1]),

        new("power-lighting", "PWR-G30", "3kVA petrol generator", 32, 78, 80,
            "Portable site generator with 110 V and 230 V outlets and an RCD.",
            "Output: 3 kVA\nOutlets: 1 x 110 V 16 A, 1 x 230 V 16 A\nRun time: 9 hours\nFuel: petrol", null, true, [6, 4, 4, 3]),
        new("power-lighting", "PWR-G20K", "20kVA diesel generator", 78, 190, 400,
            "Super-silent towable diesel generator for site cabins and events. Bunded fuel tank.",
            "Output: 20 kVA, 3-phase\nNoise: 62 dB(A) at 7 m\nRun time: 24 hours\nFuel: diesel", null, true, [2, 1, 2, 1]),
        new("power-lighting", "PWR-LT01", "LED lighting tower", 68, 165, 300,
            "Towable 4 x 300 W LED lighting tower with a 9 m mast; runs a week on one tank.",
            "Mast height: 9 m\nLighting: 4 x 300 W LED\nCoverage: about 5,000 sq m\nFuel: diesel", null, true, [3, 2, 2, 1]),

        new("breaking-drilling", "BRK-HB01", "Heavy breaker 110V", 36, 88, 60,
            "30 kg class electric breaker with low vibration handles, supplied with a point and a chisel.",
            "Impact energy: 45 J\nWeight: 30 kg\nPower: 110 V\nVibration: 4.9 m/s²", null, true, [6, 4, 4, 3]),
        new("breaking-drilling", "BRK-SD01", "SDS-max combi hammer 110V", 26, 62, 40,
            "Rotary hammer for drilling and light breaking in concrete and masonry.",
            "Drilling: up to 45 mm\nImpact energy: 9 J\nWeight: 6.9 kg\nPower: 110 V", null, true, [8, 6, 5, 4]),
        new("breaking-drilling", "BRK-CD01", "Diamond core drill rig", 58, 140, 150,
            "Rig-mounted wet core drill for service holes through slabs and walls. Bits charged on wear.",
            "Bit range: 52 mm to 250 mm\nPower: 110 V, 2.8 kW\nMounting: anchor or vacuum base", null, true, [2, 1, 1, 1]),

        new("cutting", "CUT-DC01", "300mm petrol disc cutter", 32, 78, 80,
            "Handheld cut-off saw for kerbs, block and pipe. Water suppression kit included and required.",
            "Blade: 300 mm\nCutting depth: 100 mm\nWeight: 10 kg\nFuel: two-stroke", null, true, [5, 4, 3, 2]),
        new("cutting", "CUT-FS01", "450mm floor saw", 72, 175, 200,
            "Walk-behind floor saw for cutting concrete and asphalt for trenches and expansion joints.",
            "Blade: 450 mm\nCutting depth: 160 mm\nWeight: 92 kg\nFuel: petrol", null, true, [2, 1, 1, 1]),

        new("lifting-handling", "LFT-TH07", "7m telehandler", 185, 450, 900,
            "Compact 3 t telescopic handler with pallet forks. Operator ticket required.",
            "Lift height: 7 m\nMax capacity: 3,000 kg\nWeight: 6,300 kg\nFuel: diesel", "CPCS A17", true, [1, 1, 1, 1]),
        new("lifting-handling", "LFT-PT01", "2.5t pallet truck", 16, 38, 40,
            "Manual pallet truck for moving palletised materials on level floors.",
            "Capacity: 2,500 kg\nFork length: 1,150 mm\nWeight: 75 kg", null, true, [4, 3, 3, 2]),

        new("heating-drying", "HTG-DH01", "Building dryer (dehumidifier)", 26, 62, 60,
            "Refrigerant dehumidifier for drying screeds, plaster and flood-damaged buildings.",
            "Extraction: up to 50 litres a day\nPower: 230 V\nWeight: 38 kg", null, true, [8, 6, 6, 5]),
        new("heating-drying", "HTG-IH01", "Indirect diesel heater", 52, 125, 150,
            "Indirect-fired heater that ducts clean, dry heat into marquees, warehouses and new builds.",
            "Output: 30 kW\nRun time: 14 hours\nPower: 230 V\nFuel: diesel", null, true, [3, 2, 3, 2]),

        new("site-safety", "SFT-FP01", "Temporary fence panel 3.5m", 0.60m, 1.50m, 0,
            "Mesh fence panel with block and clip. Hired by the panel; delivery and erection quoted separately.",
            "Panel: 3.5 m x 2.0 m\nWeight: 16 kg\nAccessories: block and clip included", null, false, [400, 250, 300, 150]),
        new("site-safety", "SFT-PB01", "Pedestrian barrier 2m", 0.50m, 1.20m, 0,
            "Interlocking plastic pedestrian barrier for footways and excavations.",
            "Length: 2.0 m\nHeight: 1.0 m\nWeight: 9 kg", null, false, [300, 200, 200, 120]),
        new("site-safety", "SFT-AP01", "Steel prop (size 3)", 0.40m, 0.95m, 0,
            "Adjustable steel prop for temporary support of lintels, slabs and formwork.",
            "Range: 2.0 m to 3.3 m\nSafe working load: up to 1.5 t (depends on extension)", null, false, [250, 150, 180, 80]),
        new("site-safety", "SFT-TS01", "Trench sheet 3m", 0.70m, 1.75m, 0,
            "Overlapping steel trench sheet for shoring excavations with props or frames.",
            "Length: 3.0 m\nWidth: 0.33 m\nWeight: 35 kg", null, false, [200, 120, 150, 60]),
    ];
}
