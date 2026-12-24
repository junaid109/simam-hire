-- Built by Junaid Malik · Simam Digital
-- Credits part or all of an issued invoice. Total credits can never exceed the invoice; VAT follows the invoice's own
-- rate, and the credit that clears an invoice takes exactly the VAT left on it, so pennies never drift.
CREATE OR ALTER PROCEDURE hire.usp_IssueCreditNote
    @InvoiceId int,
    @Net       decimal(12, 2),
    @Reason    nvarchar(500),
    @IssuedBy  nvarchar(200)
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @Net IS NULL OR @Net <= 0
        THROW 50031, N'A credit must be more than zero.', 1;
    IF LEN(LTRIM(RTRIM(ISNULL(@Reason, N'')))) < 5
        THROW 50033, N'Give a reason the customer will understand (at least five characters).', 1;

    BEGIN TRANSACTION;

    DECLARE @InvoiceNet decimal(12, 2), @InvoiceVat decimal(12, 2), @InvoiceNumber nvarchar(12);

    -- UPDLOCK + HOLDLOCK: two people crediting the same invoice at once queue here instead of both passing the check.
    SELECT @InvoiceNet = i.Net, @InvoiceVat = i.Vat, @InvoiceNumber = i.Number
    FROM hire.Invoices AS i WITH (UPDLOCK, HOLDLOCK)
    WHERE i.Id = @InvoiceId;

    IF @InvoiceNet IS NULL
        THROW 50030, N'That invoice does not exist.', 1;

    DECLARE @CreditedNet decimal(12, 2), @CreditedVat decimal(12, 2);
    SELECT @CreditedNet = ISNULL(SUM(Net), 0), @CreditedVat = ISNULL(SUM(Vat), 0)
    FROM hire.CreditNotes
    WHERE InvoiceId = @InvoiceId;

    IF @CreditedNet + @Net > @InvoiceNet
    BEGIN
        DECLARE @Message nvarchar(400) = CONCAT(N'Only £', FORMAT(@InvoiceNet - @CreditedNet, N'N2'),
            N' net is left to credit on ', @InvoiceNumber, N'.');
        THROW 50032, @Message, 1;
    END;

    DECLARE @Clears bit = IIF(@CreditedNet + @Net = @InvoiceNet, 1, 0);
    DECLARE @Vat decimal(12, 2) =
        CASE WHEN @Clears = 1 THEN @InvoiceVat - @CreditedVat
             WHEN @InvoiceNet = 0 THEN 0
             ELSE ROUND(@Net * @InvoiceVat / @InvoiceNet, 2) END;

    DECLARE @Number nvarchar(12) = CONCAT(N'CN-', FORMAT(NEXT VALUE FOR hire.CreditNoteNumbers, N'000000'));
    DECLARE @Ids TABLE (Id int);

    INSERT hire.CreditNotes (Number, InvoiceId, Reason, Net, Vat, Gross, IssuedAt, IssuedBy)
    OUTPUT inserted.Id INTO @Ids
    VALUES (@Number, @InvoiceId, LTRIM(RTRIM(@Reason)), @Net, @Vat, @Net + @Vat, SYSDATETIMEOFFSET(), @IssuedBy);

    UPDATE hire.Invoices
    SET Status = IIF(@Clears = 1, N'Credited', N'PartCredited')
    WHERE Id = @InvoiceId;

    INSERT ops.AuditLog (At, Actor, Action, EntityType, EntityId, Summary)
    VALUES (SYSDATETIMEOFFSET(), @IssuedBy, N'CreditNoteIssued', N'Invoice', CAST(@InvoiceId AS nvarchar(40)),
            CONCAT(@Number, N' for £', FORMAT(@Net, N'N2'), N' net against ', @InvoiceNumber, N': ', @Reason));

    COMMIT TRANSACTION;

    SELECT CreditNoteId = (SELECT TOP (1) Id FROM @Ids), Number = @Number, Net = @Net, Vat = @Vat, Gross = @Net + @Vat;
END;
