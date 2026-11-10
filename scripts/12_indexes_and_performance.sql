USE SALES_DB;
GO

-- create an index on frequently queried columns 
CREATE NONCLUSTERED INDEX idx_sales_saledate ON store.sales (SaleDate);
GO

CREATE NONCLUSTERED INDEX idx_sales_customerid ON store.sales (CustomerID);
GO

-- demonstrate query performance improvement using indexes
-- Turn on statistics to see the computational impact in the messages tab
SET STATISTICS IO ON;
SET STATISTICS TIME ON;

-- Run a query targeting our indexed column
SELECT SaleID, CustomerID, SaleDate 
FROM store.sales 
WHERE SaleDate >= DATEADD(DAY, -30, GETDATE());

-- Turn statistics back off
SET STATISTICS IO OFF;
SET STATISTICS TIME OFF;
GO
