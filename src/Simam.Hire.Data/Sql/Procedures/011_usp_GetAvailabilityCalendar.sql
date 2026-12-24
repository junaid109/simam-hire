-- Built by Junaid Malik · Simam Digital
-- Day-by-day availability for every model at one depot: the back-office availability calendar.
CREATE OR ALTER PROCEDURE hire.usp_GetAvailabilityCalendar
    @DepotId    int,
    @From       date,
    @Days       int,
    @Today      date,
    @CategoryId int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @Days < 1 OR @Days > 42
        THROW 50012, N'The calendar shows between 1 and 42 days.', 1;

    DECLARE @To date = DATEADD(DAY, @Days - 1, @From);

    WITH Models AS
    (
        SELECT m.Id, m.Code, m.Name, m.IsSerialised, CategoryName = cat.Name, cat.SortOrder
        FROM hire.Models AS m
        JOIN hire.Categories AS cat ON cat.Id = m.CategoryId
        WHERE m.IsActive = 1
          AND (@CategoryId IS NULL OR m.CategoryId = @CategoryId)
    ),
    Fleet AS
    (
        SELECT m.Id AS ModelId,
               Fleet = CASE WHEN m.IsSerialised = 1 THEN ISNULL(a.Units, 0) ELSE ISNULL(bs.Quantity, 0) END,
               OutOfService = ISNULL(a.OutOfService, 0)
        FROM Models AS m
        OUTER APPLY
        (
            SELECT Units = COUNT(*),
                   OutOfService = SUM(CASE
                       WHEN x.Status IN (N'InWorkshop', N'Quarantined') THEN 1
                       WHEN x.Status = N'Available' AND x.NextInspectionDue < @Today THEN 1
                       ELSE 0 END)
            FROM hire.Assets AS x
            WHERE x.ModelId = m.Id AND x.DepotId = @DepotId AND x.Status <> N'Retired'
        ) AS a
        LEFT JOIN hire.BulkStock AS bs ON bs.ModelId = m.Id AND bs.DepotId = @DepotId
    ),
    Daily AS
    (
        SELECT c.ModelId, d.[Day],
               Committed   = SUM(CASE WHEN c.Kind = N'Contract' THEN c.Quantity ELSE 0 END),
               Provisional = SUM(CASE WHEN c.Kind = N'Provisional' THEN c.Quantity ELSE 0 END)
        FROM hire.itvf_Commitments(@From, @To, @Today) AS c
        JOIN hire.itvf_Days(@From, @Days) AS d ON d.[Day] BETWEEN c.StartDate AND c.EndDate
        WHERE c.DepotId = @DepotId
        GROUP BY c.ModelId, d.[Day]
    )
    SELECT ModelId = m.Id, ModelCode = m.Code, ModelName = m.Name, m.CategoryName,
           d.[Day],
           f.Fleet,
           f.OutOfService,
           Committed = ISNULL(dl.Committed, 0),
           Provisional = ISNULL(dl.Provisional, 0),
           Available = IIF(f.Fleet - f.OutOfService - ISNULL(dl.Committed, 0) < 0, 0,
                           f.Fleet - f.OutOfService - ISNULL(dl.Committed, 0))
    FROM Models AS m
    JOIN Fleet AS f ON f.ModelId = m.Id
    CROSS JOIN hire.itvf_Days(@From, @Days) AS d
    LEFT JOIN Daily AS dl ON dl.ModelId = m.Id AND dl.[Day] = d.[Day]
    WHERE f.Fleet > 0
    ORDER BY m.SortOrder, m.Code, d.[Day];
END;
