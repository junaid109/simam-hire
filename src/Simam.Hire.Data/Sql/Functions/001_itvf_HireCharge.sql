-- Built by Junaid Malik · Simam Digital
-- Hire charge for one unit for a number of days. Same rules as Simam.Hire.Domain.Pricing.HireCharge:
-- full weeks at the week rate, left-over days at the day rate but never more than one week rate.
-- An inline table-valued function rather than a scalar UDF, so the optimiser folds it into the calling query.
CREATE OR ALTER FUNCTION hire.itvf_HireCharge
(
    @DayRate  decimal(12, 2),
    @WeekRate decimal(12, 2),
    @Days     int
)
RETURNS TABLE
WITH SCHEMABINDING
AS
RETURN
    SELECT Charge = CAST(
        CASE
            WHEN @Days IS NULL OR @Days <= 0 THEN 0
            ELSE (@Days / 7) * @WeekRate
               + CASE WHEN (@Days % 7) * @DayRate < @WeekRate THEN (@Days % 7) * @DayRate ELSE @WeekRate END
        END AS decimal(12, 2));
