# Phase 3 Implementation Plan — Stock Replenishment, Requisitions & Purchase Orders

> **Branch:** `feat/stores-inventory-management-system`  
> **Scope:** SQL Server Schema (`SALES_DB`) + Domain + Application + Infrastructure + `Stores.WebAPI` + `Stores.MVC` + `Stores.Client` (Blazor WASM)  
> **Dependencies:** Phase 1 (`Suppliers` with Unit4 `SupplierId`), Phase 2 (`Category` & `Product` on 1-to-1 Unit4 string IDs)  
> **Status:** Active Implementation

---

## 1. Unit4 WebAPI Live Preview Findings (`companyId=GG`)

Live probing of the Unit4 Business World `v1` preview tenant (`companyId=GG`) confirmed the exact endpoints, payload structures, and query guardrails required for Store replenishment:

| Flow / Capability | Unit4 Endpoint | Live Behaviour & Mapping Rules |
| :--- | :--- | :--- |
| **Fast PO Line Discovery (`STORE1`)** | `GET /v1/query/purchase-orders?companyId=GG&filter=warehouse eq 'STORE1'&orderBy=orderNumber desc&limit=25` | Fast index-backed projection returning recent `STORE1` PO numbers (e.g., `13039217`, `13038701`), `lineNumber`, `productId` (`ST10306`, `ST10164`, `ST10087`), `quantity`, `deliveredNumber`, `currencyAmount`, `currencyCode`, and `lineStatus`. |
| **Recent Full PO Header Listing** | `GET /v1/objects/purchase-orders?companyId=GG&orderBy=orderNumber desc&limit=25` | Returns full header + buyer/seller/delivery + line graphs for recent company POs (e.g., `13039445`). |
| **Single PO Hydration** | `GET /v1/purchase-orders/{orderNumber}?companyId=GG` | Returns `Agresso.PaS.PurchaseOrder.PublicApi.Web.Http.PurchaseOrderDto` with complete `orderBuyerInformation`, `orderDeliveryInformation`, and `orderLineInformation`. |
| **Create PO in Unit4** | `POST /v1/purchase-orders` | Creates a Purchase Order from `PurchaseOrderDto`. Required schema fields: `orderDate`, `orderNumber`, `orderStatus`, `orderType`, line `lineStatus`, and delivery `deliveryDateTypeContent`. |
| **Cancel / Close PO** | `DELETE /v1/purchase-orders/{orderNumber}?companyId=GG` | Closes/cancels an open Purchase Order in Unit4 ERP. |
| **Requisition Query (Bounded)** | `GET /v1/objects/requisitions?companyId=GG&filter=orderNumber ge {minOrderNumber}&orderBy=orderNumber desc&limit=20` | Unfiltered `/v1/objects/requisitions` and `/v1/query/requisitions` time out scanning 12+ years of history. Bounding `filter=orderNumber ge 18022650` triggers an index seek and completes in `< 2s` (returning recent requisitions such as `18022719`, `18022717`). |
| **Create Requisition** | `POST /v1/me/purchasing/requisitions` | Creates a user requisition from `RequisitionDto` (`requisitionName`, `description`, `details`). |

### Verified `STORE1` Purchase Order Template (`PO 13039217`, `2026-07-09`)
- **Header Defaults:**
  - `companyId = "GG"`, `orderType = "10"`, `orderStatus = "O"`, `treatmentCode = "10"`, `transactionType = "PO"`, `ledgerType = "P"`, `invoiceControl = 4`, `paymentMethod = "IE"`, `paymentTermsId = "30"`, `currencyCode = "KES"` (or `"USD"`), `orderBuyerInformation = { buyerCompanyID: "GG" }`, `orderDeliveryInformation = { deliveryAddressId: 2530, deliveryDateTypeContent: "D", deliveryMethod: "N/A", deliveryTerms: "FOB" }`.
- **Line Defaults (`STORE1`):**
  - `warehouse = "STORE1"`, `account = "41000"` (Inventory Asset Account), `taxCode = "0"`, `taxSystem = "I0"`, `unit = "UN"`, `lineStatus = "O"`, `percentageSplit = 100.0`, and accounting dimensions:
    - `lineDimension2 = { attributeId: "DE", dimValue: "STORE1" }` (`attId2 = "DE"`)
    - `lineDimension5 = { attributeId: "A28", dimValue: "ICRAF" }` (`attId5 = "A28"`)
    - `lineDimension7 = { attributeId: "23", dimValue: "GBL030" }` (`attId7 = "23"`)

---

## 2. Database Schema Extensions (`scripts/17_phase3_replenishment_and_purchase_orders.sql`)

### A. `store.products` Replenishment Thresholds
- `ReorderLevel INT NOT NULL CONSTRAINT DF_Products_ReorderLevel DEFAULT 10`
- `TargetStockLevel INT NOT NULL CONSTRAINT DF_Products_TargetStockLevel DEFAULT 50`
- A stocked, active product enters the **Low-Stock Replenishment Queue** whenever `AvailableQuantity (= MAX(0, StockQuantity - ReservedQuantity)) <= ReorderLevel`.

### B. `store.purchase_orders`
- Primary Key: `OrderNumber BIGINT NOT NULL` (`PK_PurchaseOrders`, supporting both Unit4 ERP `130xxxxx` order numbers and local sequential `9000xxxx` order numbers).
- Foreign Key: `SupplierId NVARCHAR(50) NOT NULL` $\rightarrow$ `store.Suppliers(SupplierId)` (`FK_PurchaseOrders_Suppliers`).
- Tracks currency, exchange rate, warehouse (`STORE1`), delivery address/dates, requestedBy, responsible buyer, ERP sync state (`IsSyncedToErp`, `ErpSyncStatus`, `ErpSyncMessage`, `LastSyncedAtUtc`), and originating `RequisitionNumber`.

### C. `store.purchase_order_lines`
- Primary Key: `PurchaseOrderLineId INT IDENTITY(1,1)` (`PK_PurchaseOrderLines`).
- Foreign Keys:
  - `OrderNumber BIGINT NOT NULL` $\rightarrow$ `store.purchase_orders(OrderNumber) ON DELETE CASCADE` (`FK_PurchaseOrderLines_Orders`)
  - `ProductId NVARCHAR(50) NOT NULL` $\rightarrow$ `store.products(ProductID)` (`FK_PurchaseOrderLines_Products`)
- Unique constraint: `IX_PurchaseOrderLines_OrderNumber_LineNumber` on `(OrderNumber, LineNumber)`.
- Tracks `Quantity`, `DeliveredQuantity`, `UnitPrice`, `CurrencyAmount`, `WarehouseCode`, `UnitOfMeasure`, `AccountCode` (`41000`), `TaxCode` (`0`), `LineStatus` (`O`/`F`/`T`/`C`), and `RequisitionNumber`.

---

## 3. Application, API & UI Workflow

1. **Low-Stock Replenishment Queue (`GET /api/purchaseorders/replenishment-suggestions`)**:
   - Evaluates active stocked products where `AvailableQuantity <= ReorderLevel`, grouped/ordered by urgency (Out-of-Stock first, then lowest available quantity).
   - Recommends `RecommendedQuantity = MAX(1, TargetStockLevel - AvailableQuantity)`.
   - Provides one-click **"Raise Purchase Order"** actions (for single items, grouped by Supplier, or bulk selected items) that pre-fill `PurchaseOrders/Create` with the supplier, unit price, UoM, and recommended order quantities.
2. **Purchase Order Creation & ERP Submission (`POST /api/purchaseorders`)**:
   - Assigns next local `9000xxxx` number or uses ERP-returned `OrderNumber` when `SubmitToErp = true` (`POST /v1/purchase-orders` using verified `STORE1` Buyer/Delivery/LineDimension defaults).
   - Saves PO and lines transactionally in `SALES_DB`, recording `IsSyncedToErp` and `ErpSyncStatus`/`ErpSyncMessage` cleanly even if Unit4 returns a validation `400`/`422`.
3. **Bi-Directional ERP Sync (`POST /api/purchaseorders/sync` & `POST /api/purchaseorders/{orderNumber}/sync`)**:
   - Queries `/v1/query/purchase-orders` (filtered by warehouse such as `STORE1`) + `/v1/objects/purchase-orders`, hydrates full POs via `/v1/purchase-orders/{orderNumber}`, auto-provisions any missing local `Suppliers` and `Products`/`Categories` to preserve SQL FK integrity, and upserts headers + lines without EF navigation graph conflicts.
4. **Bounded Requisitions Feed (`GET /api/purchaseorders/requisitions/live`)**:
   - Surfaces live Unit4 Requisitions from `/v1/objects/requisitions?filter=orderNumber ge {minOrderNumber}` with linked `purchaseOrder` numbers and line accounting details.
