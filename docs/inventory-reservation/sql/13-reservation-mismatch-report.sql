SELECT s.Id AS StockId, s.DistributorReservedQuantity,
       ISNULL(SUM(CASE WHEN r.ReservationState = 0 THEN r.Quantity ELSE 0 END), 0) AS ActiveDetailQuantity
FROM inventory.Stocks AS s
LEFT JOIN inventory.DistributorOrderReservations AS r ON r.StockId = s.Id
GROUP BY s.Id, s.DistributorReservedQuantity
HAVING s.DistributorReservedQuantity <> ISNULL(SUM(CASE WHEN r.ReservationState = 0 THEN r.Quantity ELSE 0 END), 0);