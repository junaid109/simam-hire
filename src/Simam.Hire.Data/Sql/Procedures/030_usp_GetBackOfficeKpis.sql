-- Built by Junaid Malik · Simam Digital
-- The counter's day at a glance, for one depot or all of them. One row.
CREATE OR ALTER PROCEDURE hire.usp_GetBackOfficeKpis
    @Today   date,
    @DepotId int = NULL
AS
BEGIN
    SET NOCOUNT ON;
    -- Days after the expected return before a hire counts as overdue (System > Settings).
    DECLARE @OverdueBefore date = DATEADD(DAY, -ISNULL((SELECT TRY_CAST(s.Value AS int) FROM ops.Settings AS s WHERE s.[Key] = N'Jobs.OverdueGraceDays'), 0), @Today);

    WITH Live AS
    (
        SELECT cl.Id, cl.Status, cl.Quantity, cl.DayRate, cl.WeekRate, cl.OnHireDate, cl.InvoicedThrough,
               m.IsSerialised, c.HireStart, c.ExpectedEnd
        FROM hire.ContractLines AS cl
        JOIN hire.Contracts AS c ON c.Id = cl.ContractId
        JOIN hire.Models AS m ON m.Id = cl.ModelId
        WHERE cl.Status IN (N'Reserved', N'OnHire', N'OffHired')
          AND (@DepotId IS NULL OR c.DepotId = @DepotId)
    ),
    Accrued AS
    (
        SELECT Value = SUM(ch.Charge * l.Quantity)
        FROM Live AS l
        CROSS APPLY (SELECT Days = DATEDIFF(DAY, COALESCE(DATEADD(DAY, 1, l.InvoicedThrough), l.OnHireDate), @Today) + 1) AS d
        CROSS APPLY hire.itvf_HireCharge(l.DayRate, l.WeekRate, d.Days) AS ch
        WHERE l.Status = N'OnHire'
    ),
    Fleet AS
    (
        SELECT Units = COUNT(*),
               OnHire = SUM(CASE WHEN a.Status = N'OnHire' THEN 1 ELSE 0 END),
               InspectionsOverdue = SUM(CASE WHEN a.Status = N'Available' AND a.NextInspectionDue < @Today THEN 1 ELSE 0 END),
               InWorkshop = SUM(CASE WHEN a.Status IN (N'InWorkshop', N'Quarantined') THEN 1 ELSE 0 END)
        FROM hire.Assets AS a
        WHERE a.Status <> N'Retired'
          AND (@DepotId IS NULL OR a.DepotId = @DepotId)
    )
    SELECT
        ItemsOnHire        = ISNULL((SELECT SUM(Quantity) FROM Live WHERE Status = N'OnHire'), 0),
        GoingOutToday      = (SELECT COUNT(*) FROM Live WHERE Status = N'Reserved' AND HireStart = @Today),
        LateGoingOut       = (SELECT COUNT(*) FROM Live WHERE Status = N'Reserved' AND HireStart < @Today),
        DueBackToday       = (SELECT COUNT(*) FROM Live WHERE Status = N'OnHire' AND ExpectedEnd = @Today),
        OverdueReturns     = (SELECT COUNT(*) FROM Live WHERE Status = N'OnHire' AND ExpectedEnd < @OverdueBefore),
        AwaitingCollection = (SELECT COUNT(*) FROM Live WHERE Status = N'OffHired'),
        QuotesToPrice      = (SELECT COUNT(*) FROM hire.Quotes q WHERE q.Status = N'Requested' AND (@DepotId IS NULL OR q.DepotId = @DepotId)),
        QuotesWithCustomer = (SELECT COUNT(*) FROM hire.Quotes q WHERE q.Status = N'Sent' AND q.ValidUntil >= @Today AND (@DepotId IS NULL OR q.DepotId = @DepotId)),
        CustomersOnStop    = (SELECT COUNT(*) FROM hire.Customers WHERE OnStop = 1),
        FleetUnits         = ISNULL(f.Units, 0),
        FleetOnHire        = ISNULL(f.OnHire, 0),
        UtilisationPercent = CASE WHEN ISNULL(f.Units, 0) = 0 THEN CAST(0 AS decimal(5, 1))
                                  ELSE CAST(100.0 * f.OnHire / f.Units AS decimal(5, 1)) END,
        InspectionsOverdue = ISNULL(f.InspectionsOverdue, 0),
        InWorkshop         = ISNULL(f.InWorkshop, 0),
        AccruedNotInvoiced = CAST(ISNULL((SELECT Value FROM Accrued), 0) AS decimal(12, 2)),
        DamageToInvoice    = CAST(ISNULL((SELECT SUM(Amount) FROM hire.DamageCharges WHERE Status = N'Raised'), 0) AS decimal(12, 2))
    FROM Fleet AS f;
END;
