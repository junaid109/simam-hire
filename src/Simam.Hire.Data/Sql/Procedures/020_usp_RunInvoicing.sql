-- Built by Junaid Malik · Simam Digital
-- The invoicing run. Charges every item out (or back but not fully billed) from the day after it was last invoiced
-- up to @PeriodTo, or to its off-hire date if that is sooner, plus any raised damage charges. One invoice per contract.
-- All or nothing: one transaction, and an application lock so two runs can never bill the same days twice.
-- A failed run is still recorded, with its error, after the rollback.
CREATE OR ALTER PROCEDURE hire.usp_RunInvoicing
    @PeriodTo         date,
    @Today            date,
    @RunBy            nvarchar(200),
    @VatRatePercent   decimal(5, 2),
    @PaymentTermsDays int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @PeriodTo > @Today
        THROW 50020, N'You cannot invoice ahead of today.', 1;
    IF @VatRatePercent < 0 OR @VatRatePercent > 100
        THROW 50022, N'The VAT rate must be between 0 and 100 per cent.', 1;

    DECLARE @RunId int, @StartedAt datetimeoffset = SYSDATETIMEOFFSET();

    BEGIN TRY
        BEGIN TRANSACTION;

        DECLARE @Lock int;
        EXEC @Lock = sys.sp_getapplock @Resource = N'hire.usp_RunInvoicing', @LockMode = N'Exclusive',
                                       @LockOwner = N'Transaction', @LockTimeout = 0;
        IF @Lock < 0
            THROW 50021, N'Another invoicing run is in progress. Try again when it has finished.', 1;

        INSERT hire.InvoiceRuns (PeriodTo, StartedAt, StartedBy, Status, InvoicesCreated, TotalNet)
        VALUES (@PeriodTo, @StartedAt, @RunBy, N'Running', 0, 0);
        SET @RunId = CAST(SCOPE_IDENTITY() AS int);

        CREATE TABLE #Charges
        (
            ContractId     int            NOT NULL,
            CustomerId     int            NOT NULL,
            ContractLineId int            NOT NULL,
            DamageChargeId int            NULL,
            Description    nvarchar(300)  NOT NULL,
            Quantity       int            NOT NULL,
            FromDate       date           NULL,
            ToDate         date           NULL,
            LastDay        date           NULL,
            Days           int            NOT NULL,
            Net            decimal(12, 2) NOT NULL
        );

        -- Hire days. Reads IX_ContractLines_ToInvoice (filtered to lines not yet fully invoiced).
        INSERT #Charges (ContractId, CustomerId, ContractLineId, DamageChargeId, Description, Quantity,
                         FromDate, ToDate, LastDay, Days, Net)
        SELECT c.Id, c.CustomerId, cl.Id, NULL,
               CONCAT(m.Name, IIF(a.AssetTag IS NULL, N'', CONCAT(N' (', a.AssetTag, N')')),
                      N', ', FORMAT(p.FromDate, N'dd/MM/yyyy'), N' to ', FORMAT(p.ToDate, N'dd/MM/yyyy')),
               cl.Quantity, p.FromDate, p.ToDate, w.OffHire, d.Days,
               ch.Charge * cl.Quantity
        FROM hire.ContractLines AS cl
        JOIN hire.Contracts AS c ON c.Id = cl.ContractId
        JOIN hire.Models AS m ON m.Id = cl.ModelId
        LEFT JOIN hire.Assets AS a ON a.Id = cl.AssetId
        CROSS APPLY
        (
            SELECT FromDate = COALESCE(DATEADD(DAY, 1, cl.InvoicedThrough), cl.OnHireDate),
                   OffHire = COALESCE(cl.OffHireDate, cl.ReturnedOn)
        ) AS w
        CROSS APPLY
        (
            SELECT w.FromDate,
                   ToDate = IIF(w.OffHire IS NOT NULL AND w.OffHire < @PeriodTo, w.OffHire, @PeriodTo)
        ) AS p
        CROSS APPLY (SELECT Days = DATEDIFF(DAY, p.FromDate, p.ToDate) + 1) AS d
        CROSS APPLY hire.itvf_HireCharge(cl.DayRate, cl.WeekRate, d.Days) AS ch
        WHERE cl.FullyInvoiced = 0
          AND cl.Status IN (N'OnHire', N'OffHired', N'Returned')
          AND cl.OnHireDate IS NOT NULL
          AND p.FromDate <= p.ToDate;

        -- Damage, loss, cleaning and refuelling charges raised at check-in.
        INSERT #Charges (ContractId, CustomerId, ContractLineId, DamageChargeId, Description, Quantity,
                         FromDate, ToDate, LastDay, Days, Net)
        SELECT c.Id, c.CustomerId, cl.Id, dc.Id, CONCAT(N'Charge: ', dc.Description), 1, NULL, NULL, NULL, 0, dc.Amount
        FROM hire.DamageCharges AS dc
        JOIN hire.ContractLines AS cl ON cl.Id = dc.ContractLineId
        JOIN hire.Contracts AS c ON c.Id = cl.ContractId
        WHERE dc.Status = N'Raised';

        CREATE TABLE #Invoices
        (
            ContractId int            NOT NULL PRIMARY KEY,
            CustomerId int            NOT NULL,
            PeriodFrom date           NOT NULL,
            Net        decimal(12, 2) NOT NULL,
            Vat        decimal(12, 2) NOT NULL
        );

        -- VAT on the invoice total, rounded half away from zero to the penny (ROUND does that for decimals).
        INSERT #Invoices (ContractId, CustomerId, PeriodFrom, Net, Vat)
        SELECT ContractId, MIN(CustomerId), ISNULL(MIN(FromDate), @PeriodTo), SUM(Net),
               ROUND(SUM(Net) * @VatRatePercent / 100, 2)
        FROM #Charges
        GROUP BY ContractId
        HAVING SUM(Net) > 0;

        DECLARE @Map TABLE (InvoiceId int NOT NULL, ContractId int NOT NULL PRIMARY KEY);

        INSERT hire.Invoices (Number, CustomerId, ContractId, InvoiceRunId, PeriodFrom, PeriodTo, IssuedOn, DueOn,
                              Net, Vat, Gross, Status)
        OUTPUT inserted.Id, inserted.ContractId INTO @Map (InvoiceId, ContractId)
        SELECT CONCAT(N'INV-', NEXT VALUE FOR hire.InvoiceNumbers OVER (ORDER BY i.ContractId)),
               i.CustomerId, i.ContractId, @RunId, i.PeriodFrom, @PeriodTo, @Today,
               DATEADD(DAY, @PaymentTermsDays, @Today), i.Net, i.Vat, i.Net + i.Vat, N'Issued'
        FROM #Invoices AS i;

        INSERT hire.InvoiceLines (InvoiceId, ContractLineId, DamageChargeId, Description, Quantity, ChargeableDays, Net)
        SELECT map.InvoiceId, ch.ContractLineId, ch.DamageChargeId, ch.Description, ch.Quantity, ch.Days, ch.Net
        FROM #Charges AS ch
        JOIN @Map AS map ON map.ContractId = ch.ContractId;

        -- Move every charged line on, including zero-value ones, so they are not picked up again.
        UPDATE cl
        SET InvoicedThrough = ch.ToDate,
            FullyInvoiced = IIF(ch.LastDay IS NOT NULL AND ch.ToDate >= ch.LastDay, 1, 0)
        FROM hire.ContractLines AS cl
        JOIN #Charges AS ch ON ch.ContractLineId = cl.Id AND ch.DamageChargeId IS NULL;

        UPDATE dc
        SET Status = N'Invoiced', InvoiceId = map.InvoiceId
        FROM hire.DamageCharges AS dc
        JOIN #Charges AS ch ON ch.DamageChargeId = dc.Id
        JOIN @Map AS map ON map.ContractId = ch.ContractId;

        -- A contract closes once everything is back and billed.
        UPDATE c
        SET Status = N'Closed'
        FROM hire.Contracts AS c
        WHERE c.Status IN (N'OnHire', N'PartReturned')
          AND EXISTS (SELECT 1 FROM #Charges AS ch WHERE ch.ContractId = c.Id)
          AND NOT EXISTS
          (
              SELECT 1 FROM hire.ContractLines AS cl
              WHERE cl.ContractId = c.Id
                AND cl.Status <> N'Cancelled'
                AND (cl.Status <> N'Returned' OR cl.FullyInvoiced = 0)
          );

        DECLARE @Count int = (SELECT COUNT(*) FROM @Map);
        DECLARE @TotalNet decimal(12, 2) = ISNULL((SELECT SUM(Net) FROM #Invoices), 0);

        UPDATE hire.InvoiceRuns
        SET Status = N'Completed', CompletedAt = SYSDATETIMEOFFSET(), InvoicesCreated = @Count, TotalNet = @TotalNet,
            Message = CONCAT(@Count, N' invoices, ', FORMAT(@TotalNet, N'N2'), N' net, to ', FORMAT(@PeriodTo, N'dd/MM/yyyy'))
        WHERE Id = @RunId;

        INSERT ops.AuditLog (At, Actor, Action, EntityType, EntityId, Summary)
        VALUES (SYSDATETIMEOFFSET(), @RunBy, N'InvoiceRunCompleted', N'InvoiceRun', CAST(@RunId AS nvarchar(40)),
                CONCAT(N'Invoiced to ', FORMAT(@PeriodTo, N'dd/MM/yyyy'), N': ', @Count, N' invoices, £',
                       FORMAT(@TotalNet, N'N2'), N' net.'));

        COMMIT TRANSACTION;

        SELECT RunId = @RunId, InvoicesCreated = @Count, TotalNet = @TotalNet,
               TotalVat = ISNULL((SELECT SUM(Vat) FROM #Invoices), 0);
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRANSACTION;

        DECLARE @Error nvarchar(1000) = ERROR_MESSAGE();
        INSERT hire.InvoiceRuns (PeriodTo, StartedAt, CompletedAt, StartedBy, Status, InvoicesCreated, TotalNet, Message)
        VALUES (@PeriodTo, @StartedAt, SYSDATETIMEOFFSET(), @RunBy, N'Failed', 0, 0, @Error);

        THROW;
    END CATCH;
END;
