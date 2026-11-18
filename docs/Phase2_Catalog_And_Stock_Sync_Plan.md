# Phase 2 Implementation Plan — ERP Product, Category, Price & Stock Level Synchronization

> **Branch:** `feat/stores-inventory-management-system`  
> **Architecture Decision:** Direct 1-to-1 Unit4 String ID Primary Keys (`CategoryId` / `ProductId` as `NVARCHAR(50)` / `string`, matching `Supplier.SupplierId`)  
> **Scope:** Database Schema Migration (`SALES_DB`) + Domain/Application/Infrastructure Layers  
> **Status:** Design & Specification (Ready for Confirmation)

---

## 1. Architectural Overview & 1-to-1 ERP Identity

Instead of maintaining artificial auto-incrementing integer keys (`int` PKs) with separate shadow `Erp*Code` columns, `Category` and `Product` adopt **Unit4's exact alphanumeric string ID system**—mirroring how `Supplier.SupplierId` (`"CM9998"`) already works seamlessly with Unit4 ERP:

| Stores Entity / Table | Primary Key | Unit4 Source Endpoint & Field | Mapping Strategy |
| :--- | :--- | :--- | :--- |
| **`Category`** (`store.categories`) | `CategoryId` (`NVARCHAR(50)`) | `GET /v1/objects/product-groups-info` $\rightarrow$ `productGroup` | Direct 1-to-1 (`"OFFCSUPPLIES"`, `"CAPEX_CS"`). Fallback: `productGroup` from Report `34`. |
| **`Product`** (`store.products`) | `ProductId` (`NVARCHAR(50)`) | `GET /v1/objects/products` $\rightarrow$ `productId` | Direct 1-to-1 (`"ST10312"`, `"ST10341"`, `"NS2040"`). Fallback: `GET /v1/query/products`, Report `34`. |
| **`Product.Price`** | `DECIMAL(10, 2)` | `GET /v1/objects/purchase-prices` $\rightarrow$ `unitPrice` | Active price row (`unitPrice`), falling back to `inventoryInformation.averageStockValue` / `standardCost`. |
| **`Product.StockQuantity`** & **`ReservedQuantity`** | `INT` | `GET /v1/objects/stock-levels` $\rightarrow$ `stockQuantity` / `available` / `reserved` | Warehouse-aware stock quantities (prioritizing `STORE1` or summing across warehouses). Fallback: `GET /v1/query/stock-levels`. |
| **`Product.SupplierId`** | `NVARCHAR(50) NULL` (FK) | `Product.mainSupplierId` | Already `string?` FK to `store.Suppliers(SupplierId)` (`"CM9998"`). |
| **`SaleItem.ProductId`** | `NVARCHAR(50) NOT NULL` (FK) | `store.sale_items(ProductID)` | Converted from `INT` to `NVARCHAR(50)` FK referencing `store.products(ProductID)`. |

### Why Unit4's `"description"` / `"productDescription"` Maps to Local `Name`
In Unit4 Business World's domain model, master tables consistently use a two-part identity pair:
- `(Code / ID, Description)` $\equiv$ `(PK ID, Display Name)`
  - e.g., `supplierGroupId: "CM"` + `description: "Commercial Supplier"`
  - e.g., `productGroup: "OFFCSUPPLIES"` + `description: "Office Supplies"` $\rightarrow$ **`CategoryName`**
  - e.g., `productId: "ST10312"` + `productDescription: "1\" Binding Strips"` $\rightarrow$ **`ProductName`**
Because Unit4 treats `description` / `productDescription` as the entity's concise display name, mapping them to `CategoryName` (`NVARCHAR(100)`) and `ProductName` (`NVARCHAR(200)`) keeps the UI clean, while leaving the local `Description` (`NVARCHAR(255)`) free for optional extended notes or synthesized ERP context (such as GL account codes on Categories or contract/GTIN metadata on Products).

---

## 2. Database Schema Migration (`scripts/16_phase2_erp_catalog_and_stock_sync.sql`)

Because SQL Server cannot `ALTER COLUMN` on an existing `IDENTITY(1,1)` PK column referenced by foreign keys, the idempotent migration script converts `store.categories`, `store.products`, and `store.sale_items` safely inside a transaction:

### Step-by-Step SQL Migration Plan
1. **Drop Dependent Constraints & View:**
   - Drop `FK_SaleItems_Products` on `store.sale_items`.
   - Drop `FK_Products_Categories` and `FK_Products_Suppliers` on `store.products`.
   - Drop `store.vw_sales_summary` (will be recreated in step 5).
2. **Rebuild `store.categories` with `CategoryID NVARCHAR(50)` PK:**
   - Preserve any existing rows via `CAST(CategoryID AS NVARCHAR(50))`, remove `IDENTITY(1,1)`, widen `CategoryName` to `NVARCHAR(100)`, and add:
     - `LastSyncedAtUtc DATETIME2 NULL`
   - Primary Key: `CONSTRAINT PK_Categories PRIMARY KEY (CategoryID)`.
3. **Rebuild `store.products` with `ProductID NVARCHAR(50)` PK & `CategoryID NVARCHAR(50)` FK:**
   - Preserve any existing rows via `CAST(ProductID AS NVARCHAR(50))` and `CAST(CategoryID AS NVARCHAR(50))`, remove `IDENTITY(1,1)`, widen `ProductName` to `NVARCHAR(200)`, and add:
     - `UnitOfMeasure NVARCHAR(20) NULL` (e.g., `"UN"`, `"EA"`)
     - `WarehouseCode NVARCHAR(50) NULL` (e.g., `"STORE1"`)
     - `IsStocked BIT NOT NULL DEFAULT 1`
     - `ReservedQuantity INT NOT NULL DEFAULT 0`
     - `LastSyncedAtUtc DATETIME2 NULL`
   - Constraints: `PK_Products PRIMARY KEY (ProductID)`, `FK_Products_Categories`, and `FK_Products_Suppliers (ON DELETE SET NULL)`.
4. **Update `store.sale_items`:**
   - Drop constraint `FK_SaleItems_Products`, convert `ProductID` values (`CAST(ProductID AS NVARCHAR(50))`) to `NVARCHAR(50) NOT NULL`, and re-create `FK_SaleItems_Products` referencing `store.products(ProductID)`.
5. **Recreate `store.vw_sales_summary`:**
   - Recreate the sales summary view joining `store.sales`, `store.sale_items`, `store.products`, and `store.customers` against the updated string `ProductID`.

### EF Core Domain & Configuration Updates
1. **`Category.cs` & `CategoryConfiguration.cs`**:
   - `public string CategoryId { get; set; } = null!;` (`HasColumnName("CategoryId").HasMaxLength(50).ValueGeneratedNever()`)
   - `CategoryName`: `.HasMaxLength(100).IsRequired()`
   - `Description`: `.HasMaxLength(255)`
   - `LastSyncedAtUtc`: `public DateTime? LastSyncedAtUtc { get; set; }`
2. **`Product.cs` & `ProductConfiguration.cs`**:
   - `public string ProductId { get; set; } = null!;` (`HasColumnName("ProductID").HasMaxLength(50).ValueGeneratedNever()`)
   - `public string CategoryId { get; set; } = null!;` (`HasColumnName("CategoryID").HasMaxLength(50).IsRequired()`)
   - `ProductName`: `.HasMaxLength(200).IsRequired()`
   - Add `UnitOfMeasure` (`HasMaxLength(20)`), `WarehouseCode` (`HasMaxLength(50)`), `IsStocked` (`HasDefaultValue(true)`), `ReservedQuantity` (`HasDefaultValue(0)`), and `LastSyncedAtUtc`.
3. **`SaleItem.cs` & `SaleItemConfiguration.cs`**:
   - `public string ProductId { get; set; } = null!;` (`HasColumnName("ProductID").HasMaxLength(50).IsRequired()`)

---

## 3. Application Layer Design (`InventoryManagementSystem.Application`)

### A. String ID Propagation Across Repositories, Services, DTOs & Controllers
Matching [`ISupplierRepository`](file:///c:/Users/KAda/source/repos/bikers_store/src/InventoryManagementSystem.Application/Interfaces/ISupplierRepository.cs) (which uses `string supplierId` directly instead of `int`-based `IGenericRepository<T>.GetByIdAsync(int id)`):
- **`ICategoryRepository` & `CategoryRepository`:** Add/update `Task<Category?> GetByIdAsync(string categoryId);` and `Task<bool> ExistsAsync(string categoryId);` (handling `DbContext` directly or explicitly typed methods without relying on `IGenericRepository<Category>.GetByIdAsync(int)`).
- **`IProductRepository` & `ProductRepository`:** Update `GetByCategoryIdAsync(string categoryId, ...)`, `SearchProductsAsync(string? searchTerm, string? categoryId = null, ...)`, `GetWithCategoryByIdAsync(string id)`, `HasSalesAsync(string productId)`, plus `GetByIdAsync(string productId)` and `ExistsAsync(string productId)`.
- **`ICategoryService` & `CategoryService`:**
  - String IDs on `GetForEditAsync(string id)`, `SoftDeleteAsync(string id)`, `ReactivateAsync(string id)`, and `Result<string> CreateAsync(...)`.
  - Allow specifying/auto-generating clean uppercase codes for locally created categories if not synced from ERP.
  - Add `Task<Result<int>> SyncFromErpAsync(CancellationToken cancellationToken = default);`
- **`IProductService` & `ProductService`:**
  - String IDs on `SearchAndFilterAsync(string? searchTerm, string? categoryId, ...)`, `GetDetailsAsync(string id)`, `GetForEditAsync(string id)`, `GetProductLookupByIdAsync(string id)`, `SoftDeleteAsync(string id)`, `ReactivateAsync(string id)`, and `Result<string> CreateAsync(...)`.
  - Add `Task<Result<IReadOnlyList<ProductListDto>>> GetAllAsync(bool liveErp = false, int offset = 0, int limit = 50, string? warehouse = null, bool activeOnly = true, bool stockedOnly = false, CancellationToken cancellationToken = default);`
  - Add `Task<Result<ProductDetailsDto>> SyncProductFromErpAsync(string productId, CancellationToken cancellationToken = default);`
  - Add `Task<Result<CatalogSyncSummaryDto>> SyncCatalogFromErpAsync(bool activeOnly = true, bool stockedOnly = false, string? warehouse = null, int limit = 100, CancellationToken cancellationToken = default);`
- **Cross-Module Touchpoints (`DTOs`, `SaleService`, `SupplierService`, `Controllers`, `Views`, `Razor Pages`):**
  - Update `CategoryId` / `ProductId` properties from `int` to `string` across:
    - `CategoryDTOs.cs`, `ProductDTOs.cs`, `SaleDTOs.cs`, `SupplierProductDto`
    - `SaleService.cs` (`CreateAsync`, item stock checks/updates), `SupplierService.cs` (`AssignProductAsync(string supplierId, string productId)`, `UnassignProductAsync`)
    - WebAPI, MVC, and Blazor Client controllers/pages/routes (`{id}` instead of `{id:int}`, removing `Range(1, int.MaxValue)` validation attributes on `CategoryId` and replacing `productId:int` route constraints).

### B. New Unit4 Catalog DTOs (`DTOs/Unit4CatalogDTOs.cs`) & `IUnit4CatalogClient`
1. **`Unit4ProductGroupInfoDto`**: `productGroup`, `description`, `status`, `companyId`, `inventoryAccount`, `costAccount`, `saleAccount`.
2. **`Unit4ProductObjectDto`** (+ `Unit4ProductInventoryInfoDto`, `Unit4ProductPurchasePricingDto`): `productId`, `productDescription`, `productGroup`, `mainSupplierId`, `unit`, `status`, `articleId`, `gtin`, `forPurchase`, `forSale`, `inventoryInformation` (`warehouse`, `isStocked`, `averageStockValue`, `locationCode`), `purchasePricing` (`standardCost`, `contractId`).
3. **`Unit4StockLevelDto`**: `product`, `productDescription`, `warehouse`, `location`, `stockQuantity`, `available`, `reserved`, `unit`, `amount`.
4. **`Unit4PurchasePriceDto`**: `supplierProduct`, `supplierId`, `unitPrice`, `currencyCode`, `unit`, `leadTime`, `minimumOrderQuantity`, `dateFrom`, `dateTo`.
5. **`CatalogSyncSummaryDto`**: `CategoriesSynced`, `ProductsCreated`, `ProductsUpdated`, `SuppliersAutoLinked`, `CompletedAtUtc`.

```csharp
public interface IUnit4CatalogClient
{
    Task<Result<IReadOnlyList<Unit4ProductGroupInfoDto>>> GetProductGroupsAsync(
        int offset = 0, int limit = 100, string? filter = null, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Unit4ProductObjectDto>>> GetProductsAsync(
        int offset = 0, int limit = 50, string? filter = null, CancellationToken cancellationToken = default);

    Task<Result<Unit4ProductObjectDto>> GetProductAsync(
        string productId, string? companyId = null, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Unit4StockLevelDto>>> GetStockLevelsAsync(
        int offset = 0, int limit = 100, string? warehouse = null, string? productId = null, CancellationToken cancellationToken = default);

    Task<Result<IReadOnlyList<Unit4PurchasePriceDto>>> GetPurchasePricesAsync(
        int offset = 0, int limit = 100, string? productId = null, CancellationToken cancellationToken = default);
}
```

---

## 4. Infrastructure & Synchronization Strategy (`InventoryManagementSystem.Infrastructure`)

### A. `Unit4CatalogClient.cs`
- Registered via `AddHttpClient<IUnit4CatalogClient, Unit4CatalogClient>` in `DependencyInjection.cs`.
- Uses the active user's Unit4 credentials (`IUnit4SessionContext`) and `Unit4Settings.CompanyId` (`GG`).
- Supports dynamic OData `filter` construction on `/v1/objects/products`, `/v1/objects/product-groups-info`, `/v1/objects/stock-levels`, and `/v1/objects/purchase-prices`:
  - Default catalog retrieval supports **all active products** (`status eq 'N'`) with **optional filters** (`warehouse eq 'STORE1'`, `isStocked`, `productGroup eq '...'`, or search keyword).

### B. Resolution Logic on Sync (`ProductService`)
1. **Primary Key & Identity (`ProductId` = Unit4 `productId`):**
   - Look up `Product` directly by `ProductId` (`"ST10312"`); insert if absent, update if present — zero duplicate imports.
2. **Category Link (`CategoryId` = Unit4 `productGroup`):**
   - Look up `Category` by `CategoryId` (`"OFFCSUPPLIES"`). If missing locally, fetch/upsert the group from `/v1/objects/product-groups-info` (`CategoryName = description`, `IsActive = status == "N"`) so FK integrity always holds.
3. **Supplier Link (`SupplierId` = Unit4 `mainSupplierId`):**
   - If non-empty (`"CM9998"`), ensure the supplier exists in `store.Suppliers` (fetching and caching via `IUnit4SupplierClient.GetSupplierAsync` if absent), otherwise leave `null` safely.
4. **Price & Stock Resolution:**
   - **Price:** Active `/v1/objects/purchase-prices` `unitPrice` $\rightarrow$ `inventoryInformation.averageStockValue` $\rightarrow$ `purchasePricing.standardCost` $\rightarrow$ `0.00m`.
   - **Stock:** `/v1/objects/stock-levels` (prioritizing `STORE1` or summing warehouse quantities) $\rightarrow$ `StockQuantity` & `ReservedQuantity`.

---

## 5. Phased Execution Sequence
1. **Step 2A (SQL Migration & Domain/EF):** Run `scripts/16_phase2_erp_catalog_and_stock_sync.sql` against `SALES_DB`, convert `Category`, `Product`, and `SaleItem` to string IDs, and update Repositories + Services + Controllers/Views/Pages cleanly until `Stores.slnx` builds with 0 errors.
2. **Step 2B (Unit4 Catalog Client & Sync Pipeline):** Implement `Unit4CatalogDTOs`, `IUnit4CatalogClient`, `Unit4CatalogClient`, and ERP browse/sync service methods.
3. **Step 2C (Upgraded Stores UI/UX):** Redesign Products & Categories indexes/details/modals in both `Stores.Client` (Blazor WASM) and `Stores.MVC` with SKU badges (`ST10312`), smart filter pills (*All Active*, *`STORE1` / Stocked Items*, *Low Stock*, *Product Group*), unit-aware stock pills (`24 UN` / `5 Reserved`), and one-click ERP sync.
