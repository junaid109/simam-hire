-- Built by Junaid Malik · Simam Digital
-- How many units of each model can go out from each depot for every day of a period.
-- Availability is the fleet, less units out of service, less the PEAK commitment on any single day of the period:
-- two one-day bookings on different days only use one unit, which a simple overlap count would get wrong.
CREATE OR ALTER PROCEDURE hire.usp_GetAvailability
    @From       date,
    @To         date,
    @Today      date,
    @ModelId    int = NULL,
    @CategoryId int = NULL,
    @DepotId    int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @To < @From
        THROW 50010, N'The end date is before the start date.', 1;
    IF DATEDIFF(DAY, @From, @To) > 365
        THROW 50011, N'Check availability for a year or less at a time.', 1;

    DECLARE @Days int = DATEDIFF(DAY, @From, @To) + 1;

    WITH Scope AS
    (
        SELECT ModelId = m.Id, ModelCode = m.Code, ModelName = m.Name, m.IsSerialised,
               DepotId = d.Id, DepotCode = d.Code, DepotName = d.Name
        FROM hire.Models AS m
        CROSS JOIN hire.Depots AS d
        WHERE m.IsActive = 1
          AND d.IsActive = 1
          AND (@ModelId IS NULL OR m.Id = @ModelId)
          AND (@CategoryId IS NULL OR m.CategoryId = @CategoryId)
          AND (@DepotId IS NULL OR d.Id = @DepotId)
    ),
    Fleet AS
    (
        SELECT s.ModelId, s.DepotId,
               Fleet = CASE WHEN s.IsSerialised = 1 THEN ISNULL(a.Units, 0) ELSE ISNULL(bs.Quantity, 0) END,
               OutOfService = CASE WHEN s.IsSerialised = 1 THEN ISNULL(a.OutOfService, 0) ELSE 0 END
        FROM Scope AS s
        OUTER APPLY
        (
            SELECT Units = COUNT(*),
                   OutOfService = SUM(CASE
                       WHEN x.Status IN (N'InWorkshop', N'Quarantined') THEN 1
                       WHEN x.Status = N'Available' AND x.NextInspectionDue < @Today THEN 1
                       ELSE 0 END)
            FROM hire.Assets AS x
            WHERE x.ModelId = s.ModelId
              AND x.DepotId = s.DepotId
              AND x.Status <> N'Retired'
        ) AS a
        LEFT JOIN hire.BulkStock AS bs ON bs.ModelId = s.ModelId AND bs.DepotId = s.DepotId
    ),
    Daily AS
    (
        SELECT c.ModelId, c.DepotId, d.[Day],
               Committed   = SUM(CASE WHEN c.Kind = N'Contract' THEN c.Quantity ELSE 0 END),
               Provisional = SUM(CASE WHEN c.Kind = N'Provisional' THEN c.Quantity ELSE 0 END)
        FROM hire.itvf_Commitments(@From, @To, @Today) AS c
        JOIN hire.itvf_Days(@From, @Days) AS d ON d.[Day] BETWEEN c.StartDate AND c.EndDate
        GROUP BY c.ModelId, c.DepotId, d.[Day]
    ),
    Peak AS
    (
        SELECT ModelId, DepotId,
               PeakCommitted = MAX(Committed),
               PeakWithProvisional = MAX(Committed + Provisional)
        FROM Daily
        GROUP BY ModelId, DepotId
    )
    SELECT s.ModelId, s.ModelCode, s.ModelName, s.DepotId, s.DepotCode, s.DepotName,
           f.Fleet,
           f.OutOfService,
           PeakCommitted = ISNULL(p.PeakCommitted, 0),
           Available = v.Available,
           AvailableAfterProvisional = v.AfterProvisional
    FROM Scope AS s
    JOIN Fleet AS f ON f.ModelId = s.ModelId AND f.DepotId = s.DepotId
    LEFT JOIN Peak AS p ON p.ModelId = s.ModelId AND p.DepotId = s.DepotId
    CROSS APPLY
    (
        SELECT Available = IIF(f.Fleet - f.OutOfService - ISNULL(p.PeakCommitted, 0) < 0, 0,
                               f.Fleet - f.OutOfService - ISNULL(p.PeakCommitted, 0)),
               AfterProvisional = IIF(f.Fleet - f.OutOfService - ISNULL(p.PeakWithProvisional, 0) < 0, 0,
                                      f.Fleet - f.OutOfService - ISNULL(p.PeakWithProvisional, 0))
    ) AS v
    WHERE f.Fleet > 0
    ORDER BY s.ModelCode, s.DepotCode;
END;
