-- Built by Junaid Malik · Simam Digital
-- One row per calendar day from @From, @Days rows (up to 1,000). A stacked-CTE tally: no numbers table to maintain,
-- no recursion, and no reads.
CREATE OR ALTER FUNCTION hire.itvf_Days
(
    @From date,
    @Days int
)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    WITH E1(n) AS (SELECT 1 FROM (VALUES (1), (1), (1), (1), (1), (1), (1), (1), (1), (1)) AS v(n)),
         E3(n) AS (SELECT 1 FROM E1 AS a CROSS JOIN E1 AS b CROSS JOIN E1 AS c),
         N(i)  AS (SELECT TOP (CASE WHEN @Days > 0 THEN @Days ELSE 0 END)
                          ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1
                   FROM E3)
    SELECT [Day] = DATEADD(DAY, CAST(i AS int), @From)
    FROM N;
