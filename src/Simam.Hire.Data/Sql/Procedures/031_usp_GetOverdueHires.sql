-- Built by Junaid Malik · Simam Digital
-- Items still out after their expected return date, worst first. Used by the counter's chase list and the nightly
-- overdue-hire job.
CREATE OR ALTER PROCEDURE hire.usp_GetOverdueHires
    @Today   date,
    @DepotId int = NULL
AS
BEGIN
    SET NOCOUNT ON;
    -- Days after the expected return before a hire counts as overdue (System > Settings).
    DECLARE @OverdueBefore date = DATEADD(DAY, -ISNULL((SELECT TRY_CAST(s.Value AS int) FROM ops.Settings AS s WHERE s.[Key] = N'Jobs.OverdueGraceDays'), 0), @Today);

    SELECT ContractLineId = cl.Id,
           ContractId = c.Id,
           ContractNumber = c.Number,
           CustomerId = cu.Id,
           CustomerName = cu.Name,
           CustomerPhone = cu.Phone,
           ModelName = m.Name,
           AssetTag = a.AssetTag,
           c.ExpectedEnd,
           DaysOverdue = DATEDIFF(DAY, c.ExpectedEnd, @Today),
           DepotCode = d.Code
    FROM hire.ContractLines AS cl
    JOIN hire.Contracts AS c ON c.Id = cl.ContractId
    JOIN hire.Customers AS cu ON cu.Id = c.CustomerId
    JOIN hire.Models AS m ON m.Id = cl.ModelId
    JOIN hire.Depots AS d ON d.Id = c.DepotId
    LEFT JOIN hire.Assets AS a ON a.Id = cl.AssetId
    WHERE cl.Status = N'OnHire'
      AND c.ExpectedEnd < @OverdueBefore
      AND (@DepotId IS NULL OR c.DepotId = @DepotId)
    ORDER BY c.ExpectedEnd, c.Number;
END;
