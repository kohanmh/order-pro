SELECT s.Id, s.ProductId, s.WarehouseId, s.OnHandQuantity, s.ReservedQuantity, s.DistributorReservedQuantity,
       CASE WHEN s.ReservedQuantity > s.OnHandQuantity THEN s.ReservedQuantity - s.OnHandQuantity ELSE 0 END AS ShortageQuantity
FROM inventory.Stocks AS s
INNER JOIN inventory.Warehouses AS w ON w.Id = s.WarehouseId
WHERE s.IsActive = 1 AND w.IsDistributorManaged = 1 AND s.OnHandQuantity < s.ReservedQuantity;