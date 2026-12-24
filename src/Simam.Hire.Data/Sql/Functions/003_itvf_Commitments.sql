-- Built by Junaid Malik · Simam Digital
-- Everything that holds stock between @From and @To, with the dates it is held for.
--   Contract     reserved, on hire or called off. Reserved lines hold from the contract start; lines that are out hold
--                from the check-out date. An overdue line is assumed back today; a called-off line is held until it
--                is collected (the day after its off-hire date, or today if collection is late).
--   Provisional  accepted quotes that have not become contracts yet. Shown separately: the counter decides.
-- Reads IX_ContractLines_Live (filtered to live lines) and IX_Quotes_Status_DepotId.
CREATE OR ALTER FUNCTION hire.itvf_Commitments
(
    @From  date,
    @To    date,
    @Today date
)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT cl.ModelId,
           c.DepotId,
           cl.Quantity,
           w.StartDate,
           w.EndDate,
           Kind = N'Contract'
    FROM hire.ContractLines AS cl
    JOIN hire.Contracts AS c ON c.Id = cl.ContractId
    CROSS APPLY
    (
        SELECT StartDate = CASE WHEN cl.Status = N'Reserved' THEN c.HireStart ELSE cl.OnHireDate END,
               EndDate = CASE
                   WHEN cl.Status = N'OffHired' AND DATEADD(DAY, 1, cl.OffHireDate) >= @Today THEN DATEADD(DAY, 1, cl.OffHireDate)
                   WHEN cl.Status = N'OffHired' THEN @Today
                   WHEN c.ExpectedEnd < @Today THEN @Today
                   ELSE c.ExpectedEnd
               END
    ) AS w
    WHERE cl.Status IN (N'Reserved', N'OnHire', N'OffHired')
      AND w.StartDate <= @To
      AND w.EndDate >= @From

    UNION ALL

    SELECT ql.ModelId,
           q.DepotId,
           ql.Quantity,
           q.HireStart,
           q.HireEnd,
           N'Provisional'
    FROM hire.QuoteLines AS ql
    JOIN hire.Quotes AS q ON q.Id = ql.QuoteId
    WHERE q.Status = N'Accepted'
      AND q.HireStart <= @To
      AND q.HireEnd >= @From;
