# Phase 2 Implementation Plan — ERP Product, Category, Price & Stock Level Synchronization

> **Branch:** `feat/stores-inventory-management-system`  
> **Scope:** Database Schema Migration (`SALES_DB`) + Domain/Application/Infrastructure Layers  
> **Status:** Design & Specification (Ready for Review)

---

## 1. Architectural Overview

Live probe verification against `companyId=GG` confirmed that Unit4 Requisition XP product search (`/v1/purchasing/productsearch/categories`, `/v1/purchasing/products`, `/v1/products`) is unconfigured (`404`/`500`), whereas Unit4 Business World's object & query APIs return fast, strongly typed `200 OK` payloads containing complete catalog, category, supplier-link, price, and warehouse stock data:

| Stores Target | Primary Unit4 ERP Endpoint(s) | Fallback / Supplement |
| :--- | :--- | :--- |
| **Categories** (`store.categories`) | `GET /v1/objects/product-groups-info?companyId={id}` | `productGroup` from Report `34` |
| **Products** (`store.products`) | `GET /v1/objects/products?companyId={id}&offset={o}&limit={l}` (`filter` optional) | `GET /v1/query/products`, IB Report `34` |
| **Unit Prices** (`Product.Price`) | `GET /v1/objects/purchase-prices?companyId={id}` (`unitPrice`) | `inventoryInformation.averageStockValue` or `purchasePricing.standardCost` |
| **Stock Levels** (`Product.StockQuantity`, `ReservedQuantity`) | `GET /v1/objects/stock-levels?companyId={id}` (`stockQuantity`, `available`, `reserved`, `warehouse`) | `GET /v1/query/stock-levels` |

Because `Product.SupplierId` (`string?`) already shares a foreign key with `store.Suppliers(SupplierId)` (`ON DELETE SET NULL`), products synced from Unit4 with a populated `mainSupplierId` (e.g. `"CM9998"`) link directly into Phase 1's Supplier infrastructure.

---

## 2. Database Schema Migration (`scripts/16_phase2_erp_catalog_and_stock_sync.sql`)

To keep existing local integer keys (`CategoryID`, `ProductID`) and `store.sale_items` foreign keys completely intact while supporting deterministic Unit4 upserts, extend `store.categories` and `store.products` with nullable Unit4 correlation columns and filtered unique indexes:

### A. Table `store.categories`
| Column | Change | Purpose |
| :--- | :--- | :--- |
| `CategoryName` | Alter `NVARCHAR(50)` → `NVARCHAR(100)` | Prevents truncation on full Unit4 `ProductGroupInfo.description` strings (e.g., `"Computer and Software - Capital Expenditure Assets"`, `"Plant,Machinery and Equipment - Capital Expenditure Assets"`). |
| `ErpGroupCode` | Add `NVARCHAR(50) NULL` | Stores Unit4 `productGroup` code (e.g. `"OFFCSUPPLIES"`, `"AUD_LEGAL"`). |
| `LastSyncedAtUtc` | Add `DATETIME2 NULL` | Audit timestamp of the last sync from Unit4 ERP. |
| Index | `CREATE UNIQUE NONCLUSTERED INDEX UX_Categories_ErpGroupCode ON store.categories(ErpGroupCode) WHERE ErpGroupCode IS NOT NULL` | Enforces idempotent ERP category upserts while allowing local-only categories (`NULL`). |

### B. Table `store.products`
| Column | Change | Purpose |
| :--- | :--- | :--- |
| `ProductName` | Alter `NVARCHAR(100)` → `NVARCHAR(200)` | Prevents truncation on longer Unit4 `productDescription` strings. |
| `ErpProductCode` | Add `NVARCHAR(50) NULL` | Stores Unit4 `productId` (e.g. `"ST10312"`, `"ST10341"`, `"NS2040"`). |
| `UnitOfMeasure` | Add `NVARCHAR(20) NULL` | Stores Unit4 `unit` (e.g. `"UN"`, `"EA"`). |
| `WarehouseCode` | Add `NVARCHAR(50) NULL` | Stores Unit4 warehouse code (e.g. `"STORE1"` from `inventoryInformation.warehouse` / `StockLevel.warehouse`). |
| `ReservedQuantity` | Add `INT NOT NULL DEFAULT 0` | Tracks `StockLevel.reserved` separately from available/on-hand `StockQuantity`. |
| `LastSyncedAtUtc` | Add `DATETIME2 NULL` | Audit timestamp of the last ERP product/stock sync. |
| Index | `CREATE UNIQUE NONCLUSTERED INDEX UX_Products_ErpProductCode ON store.products(ErpProductCode) WHERE ErpProductCode IS NOT NULL` | Enforces idempotent ERP product upserts without disrupting `store.sale_items` FKs. |

### C. EF Core Domain & Configuration Updates
1. **`Category.cs` & `CategoryConfiguration.cs`**:
   - Add `public string? ErpGroupCode { get; set; }` and `public DateTime? LastSyncedAtUtc { get; set; }`.
   - Update `CategoryName` `.HasMaxLength(100)`, configure `ErpGroupCode` (`HasMaxLength(50)` + `HasFilter("[ErpGroupCode] IS NOT NULL").IsUnique()`), and `LastSyncedAtUtc`.
2. **`Product.cs` & `ProductConfiguration.cs`**:
   - Add `ErpProductCode`, `UnitOfMeasure`, `WarehouseCode`, `ReservedQuantity`, and `LastSyncedAtUtc`.
   - Update `ProductName` `.HasMaxLength(200)`, configure `ErpProductCode` (`HasMaxLength(50)` + `HasFilter("[ErpProductCode] IS NOT NULL").IsUnique()`), `UnitOfMeasure` (`HasMaxLength(20)`), `WarehouseCode` (`HasMaxLength(50)`), and `ReservedQuantity` (`HasDefaultValue(0)`).

---

## 3. Application Layer Design (`InventoryManagementSystem.Application`)

### A. New ERP DTOs (`DTOs/Unit4CatalogDTOs.cs`)
Strongly typed System.Text.Json DTOs matching the observed Unit4 schemas:
1. **`Unit4ProductGroupInfoDto`**:
   - `productGroup`, `description`, `status` (`"N"` = active, `"C"` = closed), `companyId`, `inventoryAccount`, `costAccount`, `saleAccount`.
2. **`Unit4ProductObjectDto`** + nested **`Unit4ProductInventoryInfoDto`** & **`Unit4ProductPurchasePricingDto`**:
   - Top-level: `productId`, `productDescription`, `productGroup`, `mainSupplierId`, `unit`, `status`, `articleId`, `gtin`, `forPurchase`, `forSale`.
   - `inventoryInformation`: `warehouse`, `isStocked`, `averageStockValue`, `locationCode`.
   - `purchasePricing`: `standardCost`, `contractId`.
3. **`Unit4StockLevelDto`**:
   - `product`, `productDescription`, `warehouse`, `location`, `stockQuantity`, `available`, `reserved`, `unit`, `amount`.
4. **`Unit4PurchasePriceDto`**:
   - `supplierProduct`, `supplierId`, `unitPrice`, `currencyCode`, `unit`, `leadTime`, `minimumOrderQuantity`, `dateFrom`, `dateTo`.

### B. Updated Local Category & Product DTOs
- Extend **`CategoryListDto`** and **`CategoryEditDto`** with optional `ErpGroupCode` and `LastSyncedAtUtc`.
- Extend **`ProductListDto`** and **`ProductDetailsDto`** with `ErpProductCode`, `UnitOfMeasure`, `WarehouseCode`, `ReservedQuantity`, and `LastSyncedAtUtc`.
- Add **`CatalogSyncSummaryDto`** (`int CategoriesSynced`, `int ProductsCreated`, `int ProductsUpdated`, `int SuppliersAutoLinked`, `DateTime CompletedAtUtc`) for sync feedback in UI/API.

### C. New & Extended Interfaces
1. **`IUnit4CatalogClient`**:
   ```csharp
   public interface IUnit4CatalogClient
   {
       Task<Result<IReadOnlyList<Unit4ProductGroupInfoDto>>> GetProductGroupsAsync(
           int offset = 0, int limit = 100, string? filter = null, CancellationToken cancellationToken = default);

       Task<Result<IReadOnlyList<Unit4ProductObjectDto>>> GetProductsAsync(
           int offset = 0, int limit = 50, string? filter = null, CancellationToken cancellationToken = default);

       Task<Result<IReadOnlyList<Unit4StockLevelDto>>> GetStockLevelsAsync(
           int offset = 0, int limit = 100, string? warehouse = null, string? productId = null, CancellationToken cancellationToken = default);

       Task<Result<IReadOnlyList<Unit4PurchasePriceDto>>> GetPurchasePricesAsync(
           int offset = 0, int limit = 100, string? productId = null, CancellationToken cancellationToken = default);
   }
   ```
2. **Repository Extensions**:
   - **`ICategoryRepository`**: `Task<Category?> GetByErpGroupCodeAsync(string erpGroupCode, CancellationToken cancellationToken = default);`
   - **`IProductRepository`**: `Task<Product?> GetByErpProductCodeAsync(string erpProductCode, CancellationToken cancellationToken = default);`
3. **Service Extensions**:
   - **`ICategoryService`**:
     - `Task<Result<IReadOnlyList<CategoryListDto>>> GetErpGroupsAsync(CancellationToken cancellationToken = default);`
     - `Task<Result<int>> SyncFromErpAsync(CancellationToken cancellationToken = default);`
   - **`IProductService`**:
     - `Task<Result<IReadOnlyList<ProductListDto>>> GetLiveErpAsync(int offset = 0, int limit = 50, string? filter = null, bool stockedOnly = false, CancellationToken cancellationToken = default);`
     - `Task<Result<ProductDetailsDto>> SyncProductFromErpAsync(string erpProductCode, CancellationToken cancellationToken = default);`
     - `Task<Result<CatalogSyncSummaryDto>> SyncCatalogFromErpAsync(string? warehouseFilter = "STORE1", int limit = 100, CancellationToken cancellationToken = default);`

---

## 4. Infrastructure & Synchronization Strategy (`InventoryManagementSystem.Infrastructure`)

### A. `Unit4CatalogClient.cs`
- Inject `HttpClient`, `IOptions<Unit4Settings>`, `IUnit4SessionContext`, and `ILogger<Unit4CatalogClient>` (matching `Unit4SupplierClient.cs`), sharing authentication header and `companyId` resolution logic (either via a small internal `Unit4HttpClientHelper` or base class so auth header logic isn't duplicated).
- Register via `AddHttpClient<IUnit4CatalogClient, Unit4CatalogClient>` in `DependencyInjection.cs`.
- Construct clean OData `filter` clauses safely when optional filters are supplied:
  - Products: e.g. `warehouse` / `productGroup` or `startswith(productId,'ST')` / custom filter.
  - Stock levels: `warehouse eq 'STORE1'` and/or `product eq '{productId}'`.
  - Purchase prices: `supplierProduct eq '{productId}'`.

### B. Price, Stock, Category & Supplier Resolution Logic (`ProductService`)
When syncing or projecting a `Unit4ProductObjectDto` into a local `Product`:
1. **Category Resolution (`CategoryId`):**
   - Look up local `Category` by `ErpGroupCode == erpProduct.ProductGroup`.
   - If missing, fetch matching group metadata via `_unit4CatalogClient.GetProductGroupsAsync(filter: $"productGroup eq '{code}'")` (or create using the code as fallback name) and insert the `Category` with `IsActive = status == "N"` before linking `CategoryId`.
2. **Supplier Resolution (`SupplierId`):**
   - If `mainSupplierId` is non-empty:
     - Check `_unitOfWork.Suppliers.ExistsAsync(mainSupplierId)`.
     - If not yet cached locally, call `_unit4SupplierClient.GetSupplierAsync(mainSupplierId)` and persist the local shadow `Supplier` row (matching Phase 1's pattern). If Unit4 doesn't return that supplier, leave `SupplierId = null` to preserve FK integrity instead of failing the product sync.
3. **Price Resolution (`Price`):**
   - Query active `Unit4PurchasePriceDto` records (`dateFrom <= now <= dateTo` where `unitPrice > 0`).
   - Fallback chain: `purchasePrice.UnitPrice` → `erpProduct.InventoryInformation?.AverageStockValue` → `erpProduct.PurchasePricing?.StandardCost` → existing local `Price` (on update) or `0.00m`.
   - *(Note on existing `ProductCreateDto` / `ProductEditDto`)*: `[Range(0.01, ...)]` validation applies to manual forms; ERP sync maps observed values directly onto entities and handles `$0.00` items gracefully in sync/details views.
4. **Stock Resolution (`StockQuantity`, `ReservedQuantity`, `WarehouseCode`):**
   - Query `GetStockLevelsAsync(productId: erpProduct.ProductId)` (preferring `warehouse == "STORE1"` if present, otherwise summing integer-rounded quantities across warehouses).
   - Set `StockQuantity = (int)Math.Floor(stockLevel.Available > 0 ? stockLevel.Available : stockLevel.StockQuantity)` and `ReservedQuantity = (int)Math.Floor(stockLevel.Reserved)`.

---

## 5. Planned Next Execution Phases (Once Plan Approved)
1. **Commit Phase 1 Dynamic Supplier Groups + Architecture Docs** before starting Phase 2 implementation.
2. **Step 2A (DB & Domain):** Execute `scripts/16_phase2_erp_catalog_and_stock_sync.sql` against `SALES_DB` and update Domain Entities + EF Configurations.
3. **Step 2B (Application & Infrastructure):** Implement `Unit4CatalogDTOs`, `IUnit4CatalogClient`, `Unit4CatalogClient`, Repository extensions, and `CategoryService`/`ProductService` sync logic, plus `Unit4Settings` / `.env` warehouse config (`Unit4__DefaultWarehouse=STORE1`).
4. **Step 2C (WebAPI, Blazor Client & MVC UI):** Expose sync & live ERP browse endpoints in `CategoriesController` / `ProductsController` and add "Browse Live Unit4 Catalog / Sync Store Items" UI controls.
