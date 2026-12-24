-- Built by Junaid Malik · Simam Digital
-- Fleet utilisation by category for a past period: serialised unit-days on hire against unit-days owned, and the hire
-- value earned inside the period (bulk items included). Days after @Today are not counted as on hire.
CREATE OR ALTER PROCEDURE hire.usp_GetUtilisation
    @From    date,
    @To      date,
    @Today   date,
    @DepotId int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @To < @From
        THROW 50013, N'The end date is before the start date.', 1;

    DECLARE @Days int = DATEDIFF(DAY, @From, @To) + 1;
    DECLARE @LastCounted date = IIF(@Today < @To, @Today, @To);

    WITH Fleet AS
    (
        SELECT m.CategoryId, Units = COUNT(*)
        FROM hire.Assets AS a
        JOIN hire.Models AS m ON m.Id = a.ModelId
        WHERE a.Status <> N'Retired'
          AND a.PurchasedOn <= @To
          AND (@DepotId IS NULL OR a.DepotId = @DepotId)
        GROUP BY m.CategoryId
    ),
    OnHire AS
    (
        SELECT m.CategoryId,
               UnitDays = SUM(CASE WHEN m.IsSerialised = 1 THEN x.Days * cl.Quantity ELSE 0 END),
               Revenue = SUM(ch.Charge * cl.Quantity)
        FROM hire.ContractLines AS cl
        JOIN hire.Contracts AS c ON c.Id = cl.ContractId
        JOIN hire.Models AS m ON m.Id = cl.ModelId
        CROSS APPLY
        (
            SELECT StartDate = IIF(cl.OnHireDate > @From, cl.OnHireDate, @From),
                   LastDay = COALESCE(cl.OffHireDate, cl.ReturnedOn, @LastCounted)
        ) AS w
        CROSS APPLY (SELECT Days = DATEDIFF(DAY, w.StartDate, IIF(w.LastDay < @LastCounted, w.LastDay, @LastCounted)) + 1) AS x
        CROSS APPLY hire.itvf_HireCharge(cl.DayRate, cl.WeekRate, x.Days) AS ch
        WHERE cl.OnHireDate IS NOT NULL
          AND cl.Status IN (N'OnHire', N'OffHired', N'Returned')
          AND cl.OnHireDate <= @LastCounted
          AND x.Days > 0
          AND (@DepotId IS NULL OR c.DepotId = @DepotId)
        GROUP BY m.CategoryId
    )
    SELECT CategoryId = cat.Id,
           CategoryName = cat.Name,
           Fleet = ISNULL(f.Units, 0),
           OwnedUnitDays = ISNULL(f.Units, 0) * @Days,
           OnHireUnitDays = ISNULL(o.UnitDays, 0),
           UtilisationPercent = CASE WHEN ISNULL(f.Units, 0) = 0 THEN NULL
                                     ELSE CAST(100.0 * ISNULL(o.UnitDays, 0) / (f.Units * @Days) AS decimal(5, 1)) END,
           HireValue = CAST(ISNULL(o.Revenue, 0) AS decimal(12, 2))
    FROM hire.Categories AS cat
    LEFT JOIN Fleet AS f ON f.CategoryId = cat.Id
    LEFT JOIN OnHire AS o ON o.CategoryId = cat.Id
    ORDER BY cat.SortOrder;
END;
