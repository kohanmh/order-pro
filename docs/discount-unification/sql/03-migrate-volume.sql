-- Copy valid legacy volume bounds into the independent columns.
SET NOCOUNT ON;

UPDATE engagement.DiscountTiers
SET
    MinQuantity = CASE
        WHEN CalculationBasis IN (N'Unit', N'Piece') AND ThresholdFrom IS NOT NULL AND ThresholdFrom <> 0
            THEN CONVERT(int, ThresholdFrom)
        ELSE MinQuantity
    END,
    MaxQuantity = CASE
        WHEN CalculationBasis IN (N'Unit', N'Piece') AND ThresholdTo IS NOT NULL AND ThresholdTo <> 0
            THEN CONVERT(int, ThresholdTo)
        ELSE MaxQuantity
    END,
    MinCartons = CASE
        WHEN CalculationBasis = N'Carton' AND ThresholdFrom IS NOT NULL AND ThresholdFrom <> 0
            THEN ThresholdFrom
        ELSE MinCartons
    END,
    MaxCartons = CASE
        WHEN CalculationBasis = N'Carton' AND ThresholdTo IS NOT NULL AND ThresholdTo <> 0
            THEN ThresholdTo
        ELSE MaxCartons
    END,
    MinAmount = CASE
        WHEN CalculationBasis IN (N'Amount', N'Rial') AND ThresholdFrom IS NOT NULL AND ThresholdFrom <> 0
            THEN CONVERT(bigint, ThresholdFrom)
        ELSE MinAmount
    END,
    MaxAmount = CASE
        WHEN CalculationBasis IN (N'Amount', N'Rial') AND ThresholdTo IS NOT NULL AND ThresholdTo <> 0
            THEN CONVERT(bigint, ThresholdTo)
        ELSE MaxAmount
    END
WHERE CalculationBasis IS NOT NULL;

UPDATE engagement.DiscountTierProducts
SET MinQuantity = NULL,
    MaxQuantity = NULL,
    IsRequired = 0;
