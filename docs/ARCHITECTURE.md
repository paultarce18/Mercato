# Mercato – Architecture & Technical Requirements

> Developer-facing companion to `REQUIREMENTS.md` (what the system does) and `PLAN.md`
> (how and when it is built). This file describes **how the system is structured**: deployables,
> projects, modules, dependencies, data flow, data ownership and cross-cutting concerns.
> Diagrams are Mermaid (rendered by GitHub and VS Code).
> Status: **v0.3** (Phase 3: API core built; §5.3 and §6 describe the application layer as built). Updated whenever a phase changes the structure.
> Last updated: 2026-12-08

Technical requirement IDs: `TR-<nn>`. Architecture tests (Phase 11) enforce the ones marked ⚙.

---

## 1. Architectural style in one paragraph

Mercato is a **modular monolith** built with **Clean Architecture** layering, whose three
integration-heavy modules (Payments, Shipping, Notifications) are later **extracted into
services** that communicate through **Kafka events** behind a **YARP gateway**. The monolith
keeps a single SQL Server database; each extracted service owns its own store. Cross-service
workflows (the order saga) are coordinated by a **Worker** that consumes events, and all
publication goes through an **outbox** so no event is lost. The style is chosen to show the
real-world path from a well-structured monolith to microservices, not to start distributed.

---

## 2. System context

```mermaid
flowchart LR
    Customer([Customer / Vendor / Warehouse /\nCourier / Support / Admin])
    Browser[Angular SPA<br/>web/mercato-web]
    Mercato[(Mercato platform)]
    Sim[Mercato.Simulator<br/>console tool]
    IdP[Keycloak<br/>Phase 7]

    Customer --> Browser
    Browser -- HTTPS JSON / SignalR --> Mercato
    Browser -- OIDC login --> IdP
    Mercato -- token validation --> IdP
    Sim -- webhooks & external events --> Mercato
```

External parties (payment provider, warehouse scanners, couriers, e-mail) do not exist; the
Simulator plays all of them by calling the same endpoints / topics a real integration would.

---

## 3. Deployables (container view, final state after Phase 9)

```mermaid
flowchart TB
    subgraph Edge
        GW[Mercato.Gateway<br/>YARP: routing, rate limit, edge JWT check]
    end
    subgraph Core["Core (modular monolith)"]
        API[Mercato.Api<br/>ASP.NET Core Web API]
        WK[Mercato.Worker<br/>saga + scheduled jobs]
        SQL[(SQL Server<br/>mercato)]
    end
    subgraph Services["Extracted services (Phase 8–9)"]
        PAY[Mercato.Payments]
        SHP[Mercato.Shipping]
        NOT[Mercato.Notifications]
        PSQL[(SQL Server<br/>payments)]
        PG[(PostgreSQL<br/>shipping)]
        RD[(Redis)]
    end
    KAFKA{{Kafka}}
    WEB[Angular SPA]

    WEB --> GW
    GW --> API
    GW --> PAY
    GW --> SHP
    GW --> NOT
    API --> SQL
    WK --> SQL
    API -- outbox --> KAFKA
    WK <--> KAFKA
    PAY <--> KAFKA
    SHP <--> KAFKA
    NOT <--> KAFKA
    PAY --> PSQL
    SHP --> PG
    NOT --> RD
    API -. cache / locks .-> RD
    WK -. distributed lock .-> RD
```

| Deployable | Kind | Phase | Store | Responsibility |
|---|---|---|---|---|
| `Mercato.Api` | ASP.NET Core Web API | 1 (shell), 3 | SQL Server `mercato` | HTTP API for Identity, Catalog, Inventory, Ordering |
| `Mercato.Worker` | Worker Service | 1 (shell), 8 | SQL Server `mercato` | order saga, outbox publisher, scheduled jobs |
| `Mercato.Gateway` | YARP reverse proxy | 9 | – | single entry point, routing, rate limiting, edge token validation |
| `Mercato.Payments` | Web API + consumer | 8 | SQL Server `payments` | authorise / capture / refund via simulated provider; webhooks |
| `Mercato.Shipping` | Web API + consumer | 9 | PostgreSQL `shipping` | shipments, courier tracking |
| `Mercato.Notifications` | Web API + consumer + SignalR hub | 9 | Redis | consume events, e-mail (logged), push |
| `web/mercato-web` | Angular SPA (static files) | 1 (skeleton), 5 | – | UI for all roles |
| `tools/Mercato.Simulator` | console | 8 | – | external-system simulation, demo data |

Until Phase 8 only `Api`, `Worker`, SQL Server (and from Phase 6 Seq) run; the Angular app
calls `Mercato.Api` directly. Until Phase 9 there is no gateway.

---

## 4. Projects and the dependency rule

### 4.1 Core solution projects (Phase 1)

```mermaid
flowchart BT
    Domain[Mercato.Domain<br/>entities, value objects, domain events,<br/>domain exceptions, invariants]
    Contracts[Mercato.Contracts<br/>integration events, DTOs,<br/>versioned, no logic]
    Application[Mercato.Application<br/>commands/queries + handlers,<br/>validators, ports (interfaces),<br/>module facades]
    Infrastructure[Mercato.Infrastructure<br/>EF Core DbContext, repositories,<br/>outbox, Kafka, clock, e-mail,<br/>simulated payment adapter]
    Api[Mercato.Api<br/>endpoints, middleware,<br/>auth, OpenAPI, DI composition]
    Worker[Mercato.Worker<br/>saga, outbox publisher,<br/>scheduled jobs, DI composition]

    Application --> Domain
    Application --> Contracts
    Infrastructure --> Application
    Api --> Application
    Api --> Infrastructure
    Worker --> Application
    Worker --> Infrastructure
```

Arrows mean "references" (and therefore "may use types from"). Compile-time enforcement: a
project cannot use a type from a project it does not reference.

| ID | Rule | ⚙ |
|---|---|---|
| TR-01 | `Mercato.Domain` references **no** project and no framework package except the BCL. No EF Core, no ASP.NET, no MediatR. | ⚙ |
| TR-02 | `Mercato.Contracts` references nothing and contains only plain records/classes (events, DTOs) and enums. No logic. | ⚙ |
| TR-03 | `Mercato.Application` references Domain and Contracts only. It defines the **ports** (interfaces) that Infrastructure implements, e.g. `IOrderRepository`, `IPaymentGateway`, `IUnitOfWork`, `TimeProvider`. | ⚙ |
| TR-04 | `Mercato.Infrastructure` references Application (and transitively Domain, Contracts). It never references Api or Worker. | ⚙ |
| TR-05 | `Mercato.Api` and `Mercato.Worker` are **composition roots**: they wire DI and host the process. They contain no business logic. | ⚙ |
| TR-06 | Extracted services (`services/*`) reference **only** `Mercato.Contracts` — never Domain, Application or Infrastructure. | ⚙ |
| TR-07 | Tests reference the project under test; integration tests may reference Api/Worker (`WebApplicationFactory`). | |
| TR-08 | Shared build settings live in `Directory.Build.props` (target framework, nullable, implicit usings, analyzers, warnings as errors); package versions live in `Directory.Packages.props` (Central Package Management). Individual `.csproj` files contain no versions and no analyzer settings. | |

### 4.2 Repository layout

```
C:\MERCATO Repo\
├─ Mercato.sln(x), global.json, Directory.Build.props, Directory.Packages.props
├─ .editorconfig, .gitattributes, .gitignore, CLAUDE.md, README.md
├─ docs/            PLAN.md, DECISIONS.md, REQUIREMENTS.md, ARCHITECTURE.md, Rules/
├─ src/             Mercato.Domain, Mercato.Contracts, Mercato.Application,
│                   Mercato.Infrastructure, Mercato.Api, Mercato.Worker, Mercato.Gateway (P9)
├─ services/        Mercato.Payments (P8), Mercato.Shipping (P9), Mercato.Notifications (P9)
├─ tests/           Mercato.Domain.Tests, Mercato.Application.Tests,
│                   Mercato.Api.IntegrationTests, Mercato.Architecture.Tests
├─ tools/           Mercato.Simulator (P8)
├─ web/mercato-web/ Angular app (own package.json; not part of the .sln)
├─ deploy/          compose/ (P6), k8s/ (P13), azure/ (P14)
└─ .github/workflows/  (P12), azure-pipelines.yml (P12)
```

---

## 5. Modules inside the monolith

A **module** is a business area (see `REQUIREMENTS.md` §4). Inside the monolith a module is
not a project but a **folder with the same name in each layer**, so the code of one area is
easy to find and easy to extract later.

```
Mercato.Domain/            Mercato.Application/        Mercato.Infrastructure/
├─ Common/                 ├─ Common/                  ├─ Persistence/
│  ├─ Entity.cs            │  ├─ Behaviours/ (validation, logging, transaction)
│  ├─ AggregateRoot.cs     │  ├─ Abstractions/ (ICommand, IQuery, IUnitOfWork, ...)
│  ├─ Money.cs             │  └─ Exceptions/           │  ├─ MercatoDbContext.cs
│  ├─ DomainEvent.cs       ├─ Identity/                │  ├─ Configurations/<Module>/
│  └─ MercatoException.cs  ├─ Catalog/                 │  ├─ Repositories/<Module>/
├─ Identity/               │  ├─ Products/             │  └─ Migrations/
├─ Catalog/                │  │  ├─ CreateProduct/     ├─ Messaging/ (outbox, Kafka producer/consumer)
│  ├─ Vendor.cs            │  │  │  ├─ CreateProductCommand.cs
│  ├─ Product.cs           │  │  │  ├─ CreateProductHandler.cs
│  ├─ Category.cs          │  │  │  └─ CreateProductValidator.cs
│  └─ Review.cs            │  │  └─ GetProductById/    ├─ Identity/ (Identity stores, JWT)
├─ Inventory/              │  └─ Vendors/              ├─ Payments/ (simulated provider adapter)
│  ├─ InventoryItem.cs     ├─ Inventory/               ├─ Time/ (SystemTimeProvider)
│  └─ StockHold.cs         ├─ Ordering/                └─ DependencyInjection.cs
├─ Ordering/               ├─ Payments/   (→ service P8)
│  ├─ Cart.cs              ├─ Shipping/   (→ service P9)
│  ├─ Order.cs             └─ Notifications/ (→ service P9)
│  ├─ VendorOrder.cs
│  ├─ OrderItem.cs
│  └─ Return.cs
├─ Payments/      Payment.cs
├─ Shipping/      Shipment.cs
└─ Notifications/ Notification.cs
```

Conventions:

| ID | Rule | ⚙ |
|---|---|---|
| TR-10 | One folder per module in Domain, Application and Infrastructure; the folder name is the namespace leaf (`Mercato.Domain.Ordering`). | |
| TR-11 | Application code is organised **by feature** (vertical slice inside the module): one folder per use case holding command/query, handler and validator. | |
| TR-12 | **Modules do not reference each other's domain types.** Cross-module needs go through (a) an application-layer interface owned by the calling module and implemented by the other (`IStockReservationService`), or (b) a domain/integration event. Ordering never touches `InventoryItem` directly. | ⚙ |
| TR-13 | Each aggregate root is the only entry point to its aggregate; repositories exist per aggregate root only. | |
| TR-14 | Aggregates per module: Identity → `User`; Catalog → `Vendor`, `Product` (with `Review`), `Category`; Inventory → `InventoryItem` (with `StockHold`); Ordering → `Cart`, `Order` (with `VendorOrder`, `OrderItem`), `Return`; Payments → `Payment`; Shipping → `Shipment`; Notifications → `Notification`. Refined in Phase 2. | |
| TR-15 | Every vendor-owned aggregate carries `VendorId`; tenancy is enforced by an application behaviour/global query filter, never left to the UI (`REQUIREMENTS.md` BR-02). | |

### 5.1 V1 aggregate catalogue (Phase 2)

Refinement of TR-14, derived from `REQUIREMENTS-V1.md` (nouns → entities, rules → methods; see
`LearningProcess.md` §1.3). Cross-module references are ids only (TR-12): `Product.VendorId` is
a `Guid`, never a `Vendor` property. `User` is deferred to Phase 4 (ASP.NET Core Identity owns
it); until then `CustomerId` / `UserId` are plain `Guid`s.

| Module / schema | Aggregate root | Inside the aggregate | Key data | Rules it owns |
|---|---|---|---|---|
| `catalog` | **Vendor** | – | Name, ContactEmail, IsActive | BR-12: deactivate, never delete |
| `catalog` | **Category** | – | Name, IsActive | FR-CT-06: flat list |
| `catalog` | **Product** | – | VendorId, CategoryId, Name, Description, Sku, Price (`Money`), ImageUrl, IsActive | FR-CT-02; SKU unique per vendor; BR-12 |
| `inventory` | **InventoryItem** | `StockHold` (CartId, Quantity, ExpiresAt) | ProductId, VendorId, OnHand, Reserved, RowVersion | FR-IN-06: `Available = OnHand − Reserved − active holds ≥ 0`; BR-05/06: `Hold()`, `ReleaseExpired(now)`, `ConvertHoldToReservation()`, `Ship()` decrements stock |
| `ordering` | **Cart** | `CartItem` (ProductId, VendorId, ProductName, UnitPrice, Quantity, HoldExpiresAt) | CustomerId, Status (`Active` / `CheckedOut`) | FR-CA-01: one active cart per customer; FR-CA-04: expired item flagged |
| `ordering` | **Order** | `VendorOrder` (VendorId, Status, Subtotal) → `OrderItem` (ProductId, name and unit price snapshot, Quantity) | CustomerId, OrderNumber, Status, ShippingAddress (value object), Total | FR-OR-03: split per vendor at creation; BR-04: prices frozen; FR-OR-07: state machine `Placed → Paid / Rejected`, `Pending → Shipped → Delivered`, `Completed` when all delivered |
| `payments` | **Payment** | – | OrderId, Amount, Status (Pending / Succeeded / Declined), ProviderReference | FR-PA-01/04 |
| `shipping` | **Shipment** | – | VendorOrderId, VendorId, TrackingNumber, Status (Created / Delivered) | FR-SH-02/03 |
| `notifications` | **Notification** | – | UserId, Type, Message, CreatedAt | FR-NO-01 |

Shared building blocks in `Mercato.Domain/Common`: `Entity` (Guid v7 id, equality by type + id),
`AggregateRoot` (domain-event list), `DomainEvent` (abstract record), `Money` (amount + currency,
a `record` — value equality comes from the record, so no separate `ValueObject` base class),
`Guard` (argument checks) and `MercatoException` (base of domain exceptions). The §5 tree is the
plan; these are the files as built. As built in Phase 2: enums, events and exceptions sit in
`Enums` / `Events` / `Exceptions` subfolders (`Mercato.Domain.Ordering.Events`); EF configurations
are one flat `Persistence/Configurations/` folder (not per module); `Persistence/Seeding/` holds
the development seeder. See `DBArchitecture.md` for the database.

### 5.2 Worked example: one order through every table

One purchase followed end to end: which method runs at each step and which rows it writes.

Reading notes:
- Ids are readable placeholders; real ids are Guid v7 (TR-45).
- Only the relevant columns are shown. `Money` is stored as two columns, `…Amount` and
  `…Currency` (TR-44); here it is shown as one EUR value.
- Payments and Shipping tables are shown in the monolith until they are extracted
  (Phase 8–9, §8).
- In V1 an Application handler coordinates the steps. From Phase 8 the Worker saga drives
  steps 3–6 through events (§7).

**Cast:** customer Ana; vendors TechShop and BookWorld; three products.

#### Step 0 — Starting data (Admin creates vendors, vendors create products and set stock)

```
catalog.Vendors                 catalog.Products (CategoryId omitted)
Id        | IsActive            Id    | VendorId  | Name        | Sku     | Price | IsActive
TechShop  | 1                   mouse | TechShop  | MX Master 3 | MX-3    | 40.00 | 1
BookWorld | 1                   hub   | TechShop  | USB-C hub   | HUB-C   | 25.00 | 1
                                book  | BookWorld | Clean Code  | CC-2008 | 35.00 | 1

inventory.InventoryItems
Id    | ProductId | VendorId  | OnHand | Reserved
inv-m | mouse     | TechShop  | 10     | 0
inv-h | hub       | TechShop  | 5      | 0
inv-b | book      | BookWorld | 3      | 0
```

#### Step 1 — Ana fills her cart (10:00–10:05)

Each "add to cart" is its own request and transaction:
1. `inventoryItem.Hold(cartId, quantity, now)`. This throws `InsufficientStockException` when
   not enough is available.
2. `cart.SetItem(productId, vendorId, name, price, quantity, holdExpiresAt)`. The hold expires
   15 minutes after it was placed.

```
ordering.Carts                  ordering.CartItems
Id     | CustomerId | Status    Id  | CartId (FK) | ProductId | VendorId  | ProductName | UnitPrice | Quantity | HoldExpiresAt
cart-1 | Ana        | Active    ci1 | cart-1      | mouse     | TechShop  | MX Master 3 | 40.00     | 1        | 10:15
                                ci2 | cart-1      | hub       | TechShop  | USB-C hub   | 25.00     | 2        | 10:16
                                ci3 | cart-1      | book      | BookWorld | Clean Code  | 35.00     | 1        | 10:20

inventory.StockHolds
Id | InventoryItemId (FK) | CartId | Quantity | ExpiresAt
h1 | inv-m                | cart-1 | 1        | 10:15
h2 | inv-h                | cart-1 | 2        | 10:16
h3 | inv-b                | cart-1 | 1        | 10:20
```

`InventoryItems` rows do not change: `Reserved` counts placed orders only, and held units are
calculated from the active holds. For the hub, `Available = OnHand − Reserved − held = 5 − 0 − 2 = 3`.
`CartItems` copies the name and price because Ordering does not read Catalog (TR-12).

#### Step 2 — Checkout (10:10)

The handler loads `cart-1` and the three `InventoryItem`s, then:
1. `cart.Checkout(orderNumber, address, now)` checks that the cart is not empty and that no hold
   has expired. It turns the items into `OrderLine`s and calls `Order.Place`.
2. `Order.Place` groups the lines by `VendorId`, creating one `VendorOrder` per vendor. It
   computes `Total` and raises `OrderPlaced`.
3. `inventoryItem.ConvertHoldToReservation(cart-1, now)` runs for each item.

A single `SaveChanges` writes all of the following in one transaction:

```
ordering.Orders
Id   | OrderNumber | CustomerId | Status | Total  | ShippingCity | PlacedAt
1001 | MER-1001    | Ana        | Placed | 125.00 | Bucharest    | 10:10

ordering.VendorOrders                       ordering.OrderItems
Id | OrderId (FK) | VendorId  | Status      Id | VendorOrderId (FK) | ProductId | ProductName | UnitPrice | Quantity
A  | 1001         | TechShop  | Pending     i1 | A                  | mouse     | MX Master 3 | 40.00     | 1
B  | 1001         | BookWorld | Pending     i2 | A                  | hub       | USB-C hub   | 25.00     | 2
                                            i3 | B                  | book      | Clean Code  | 35.00     | 1

ordering.Carts: cart-1 Active → CheckedOut   (CartItems kept; Ana's next cart is a new row)

inventory.StockHolds: h1, h2, h3 deleted      inventory.InventoryItems
                                              Id    | OnHand | Reserved
                                              inv-m | 10     | 1
                                              inv-h | 5      | 2
                                              inv-b | 3      | 1
```

`Total` = TechShop subtotal 90.00 (40 + 2 × 25) + BookWorld subtotal 35.00 = 125.00.
Subtotals are calculated in code and have no column. Name and price are now frozen in
`OrderItems` (BR-04): a later price change on the product does not affect this order.

#### Step 3 — Payment (10:10–10:11)

`Payment.Create(1001, 125.00, now)` creates a pending payment. When the provider's webhook
arrives, `payment.MarkSucceeded("psp_7f3a")` raises `PaymentSucceeded`. The handler then calls
`order.MarkPaid()`, which raises `OrderPaid`.

```
payments.Payments
Id  | OrderId | Amount | Status    | ProviderReference
P-1 | 1001    | 125.00 | Pending   | NULL          ← 10:10, inserted
P-1 | 1001    | 125.00 | Succeeded | psp_7f3a      ← 10:11, same row updated

ordering.Orders: 1001  Placed → Paid
```

The customer pays once, for the whole order, not once per vendor.

#### Step 4 — Vendors ship, each its own part (Monday, Tuesday)

TechShop's order list is `VendorOrders WHERE VendorId = TechShop`, so it sees only `A`, never
Ana's book (tenancy, BR-02). Marking `A` shipped:
1. `order.MarkVendorOrderShipped(A)` is allowed only when the order is `Paid`. It raises
   `VendorOrderShipped`.
2. `Shipment.Create(A, TechShop, "TRK-111", now)` creates the shipment.
3. On the inventory side, `inv-m.Ship(1)` and `inv-h.Ship(2)` run: the units leave the
   warehouse.

On Tuesday, BookWorld does the same for `B`.

```
ordering.VendorOrders                shipping.Shipments
Id | Status                          Id  | VendorOrderId | VendorId  | TrackingNumber | Status  | ShippedAt
A  | Pending → Shipped   (Mon)       S-1 | A             | TechShop  | TRK-111        | Created | Mon
B  | Pending → Shipped   (Tue)       S-2 | B             | BookWorld | TRK-222        | Created | Tue

inventory.InventoryItems
Id    | OnHand | Reserved
inv-m | 9      | 0
inv-h | 3      | 0
inv-b | 2      | 0
```

#### Step 5 — Deliveries (Wednesday, Friday)

On Wednesday the courier reports S-1 delivered:
1. `shipment.MarkDelivered(now)` raises `ShipmentDelivered(S-1, A)`.
2. `order.MarkVendorOrderDelivered(A)` moves `A` to `Delivered`.
3. `B` is not delivered yet, so the order stays `Paid`.

On Friday S-2 is delivered and `B` moves to `Delivered`. All vendor orders are now delivered,
so the order becomes `Completed`.

#### Step 6 — Final state

```
ordering.Orders        1001  Completed       payments.Payments    P-1  Succeeded
ordering.VendorOrders  A Delivered, B Delivered
shipping.Shipments     S-1 Delivered, S-2 Delivered
inventory.InventoryItems  inv-m 9/0, inv-h 3/0, inv-b 2/0   (OnHand/Reserved)
```

Along the way, events such as `OrderPaid`, `VendorOrderShipped` and `ShipmentDelivered` are what
notifications react to (rows in `Notifications`: UserId, Type, Message; FR-NO-01).

#### Variations

| What happens | Methods | Rows |
|---|---|---|
| Ana waits past 10:15 before checkout | Hold-expiry job: `inventoryItem.ReleaseExpiredHolds(now)`. Then `cart.Checkout` throws `CartItemHoldExpiredException` | `h1` deleted; `ci1` stays but `IsHoldExpiredAt(now)` is true; Ana must add the mouse again (FR-CA-04) |
| Payment declined | `payment.MarkDeclined(reason)` → `order.Reject()` → `inventoryItem.ReleaseReservation(qty)` per item | `Payments.Status = Declined`, `FailureReason` set; `Orders.Status = Rejected`; `Reserved` back to 0; no `Shipment` is ever created |
| Vendor changes the hub price to 30.00 after checkout | `product.ChangePrice(...)` | `Products` row changes; `OrderItems.i2` still says 25.00 (BR-04) |

#### How the tables connect

```
Real foreign keys (same aggregate, cascade delete: children live and die with the root)
  ordering.Carts           ◄── CartItems.CartId
  ordering.Orders          ◄── VendorOrders.OrderId ◄── OrderItems.VendorOrderId
  inventory.InventoryItems ◄── StockHolds.InventoryItemId

Real foreign keys (same module, restrict: the parent cannot be deleted while used)
  catalog.Vendors    ◄── Products.VendorId
  catalog.Categories ◄── Products.CategoryId

Ids only, no foreign key (other module, TR-12); kept consistent by the handlers and events
  Carts.CustomerId, Orders.CustomerId                            → User      (Identity)
  CartItems / OrderItems / InventoryItems .ProductId             → Product   (Catalog)
  CartItems / VendorOrders / InventoryItems / Shipments .VendorId → Vendor    (Catalog)
  StockHolds.CartId                                              → Cart      (Ordering)
  Payments.OrderId                                               → Order     (Ordering)
  Shipments.VendorOrderId                                        → VendorOrder (Ordering)
```

### 5.3 Application, Infrastructure and Api as built (Phase 3)

The §5 tree is the plan; this is what Phase 3 produced (ADR-026…034).

```
Mercato.Application/
├─ DependencyInjection.cs            AddApplication(): MediatR + behaviours, validators, TimeProvider,
│                                    cross-module port implementations
├─ Common/
│  ├─ Abstractions/                  IUnitOfWork (SaveChangesAsync, DiscardChanges)
│  ├─ Behaviours/                    LoggingBehaviour → ValidationBehaviour → ConcurrencyRetryBehaviour
│  ├─ Exceptions/                    NotFoundException, ConcurrencyConflictException, DuplicateException
│  └─ Models/                        PagedResult<T>
├─ Catalog/
│  ├─ Categories/                    ICategoryRepository, ICategoryQueries, CreateCategory/, ListCategories/
│  ├─ Vendors/                       IVendorRepository, IVendorQueries, CreateVendor/
│  └─ Products/                      IProductRepository, IProductQueries, CreateProduct/, UpdateProduct/,
│                                    ChangeProductPrice/, SetProductActive/, GetProductById/, ListProducts/
├─ Inventory/                        IInventoryItemRepository, IProductLookup (port to Catalog),
│                                    StockReservation (implements Ordering's port), SetStock/
├─ Ordering/                         IProductCatalog, IStockReservation, IPaymentService, IShippingService
│  ├─ Carts/                         ICartRepository, ICartQueries, SetCartItem/, RemoveCartItem/, GetCart/, Checkout/
│  ├─ Orders/                        IOrderRepository, IOrderQueries, OrderNumberGenerator, ListOrders/, GetOrder/
│  └─ VendorOrders/                  ShipVendorOrder/
├─ Payments/                         PaymentService (implements Ordering's port), IPaymentGateway, IPaymentRepository
└─ Shipping/                         ShippingService (implements Ordering's port), IShipmentRepository

Mercato.Infrastructure/
├─ DependencyInjection.cs            AddInfrastructure(): DbContext, repositories, query classes, gateway
├─ Payments/SimulatedPaymentGateway.cs
└─ Persistence/
   ├─ MercatoDbContext.cs            also IUnitOfWork; translates concurrency and unique-index errors
   ├─ Configurations/  Migrations/  Seeding/
   ├─ Repositories/                  one per aggregate root (write side, tracked aggregates)
   └─ Queries/                       one per query port (read side), plus ProductLookup, ProductCatalog

Mercato.Api/
├─ Program.cs                        composition root: registrations, pipeline order
├─ Controllers/                      one controller per resource + request records
├─ ErrorHandling/GlobalExceptionHandler.cs
└─ Middleware/CorrelationIdMiddleware.cs
```

One use case = one folder with the message (command or query), its handler, a validator where
input needs checking, and DTOs for reads (TR-11). Handlers, validators and behaviours are found
by assembly scanning; ports are registered by hand.

**Write side:** command → validator → handler → repository (tracked aggregate) → domain method →
`IUnitOfWork.SaveChangesAsync` called by the handler (ADR-029). **Read side:** query → handler →
query port → DTO; lists are SQL projections, the cart and the order detail load the aggregate
with `AsNoTracking` because they need its calculated values (ADR-028 and its noted exception).

**Cross-module calls (TR-12)** go through ports owned by the calling module and exchange plain
values (ADR-031, ADR-032):

| Caller | Port | Answered by |
|---|---|---|
| Inventory | `IProductLookup` | Infrastructure query on the catalog |
| Ordering | `IProductCatalog` | Infrastructure query on the catalog |
| Ordering | `IStockReservation` | Inventory (`StockReservation` → `InventoryItem`) |
| Ordering | `IPaymentService` | Payments (`PaymentService` → `Payment`, `IPaymentGateway`) |
| Ordering | `IShippingService` | Shipping (`ShippingService` → `Shipment`) |

No port saves. All repositories share the request's `MercatoDbContext`, so one save writes the
changes of several modules in one transaction (cart + stock hold; order + reservations +
payment; vendor order + stock + shipment). After a module is extracted that transaction no
longer exists and the same steps become events and a saga (§7, §12).

**Until Phase 4** the caller's identity comes from the request: `vendorId` in the body of
`POST /products`, `customerId` and `vendorId` in the URLs of cart, order and vendor-order
endpoints (ADR-030, ADR-032).

---

## 6. Request flow (synchronous)

```mermaid
sequenceDiagram
    participant UI as Angular
    participant GW as Gateway (P9)
    participant EP as Api endpoint
    participant MW as Middleware pipeline
    participant H as Application handler
    participant D as Domain aggregate
    participant R as Repository (EF Core)
    participant DB as SQL Server

    UI->>GW: POST /api/v1/orders (JWT)
    GW->>EP: forward (edge token check, rate limit)
    EP->>MW: correlation id, request log, exception handling, auth
    MW->>H: PlaceOrderCommand (validated by FluentValidation behaviour)
    H->>R: load Cart, InventoryItems
    R->>DB: SELECT
    H->>D: cart.Checkout(address, clock) → Order (raises OrderPlaced domain event)
    H->>R: add Order, write OutboxMessage(OrderPlaced v1)
    R->>DB: single transaction (UnitOfWork)
    H-->>EP: OrderId
    EP-->>UI: 201 Created + Location
```

| ID | Rule |
|---|---|
| TR-20 | **CQRS, in-process:** every use case is a command (writes) or a query (reads) with exactly one handler. Mediator: MediatR (ADR-026). Queries bypass the domain and read via EF projections behind query ports (ADR-028). |
| TR-21 | **Pipeline behaviours** (cross-cutting around handlers): validation (FluentValidation), logging, transaction/unit-of-work for commands, tenancy enforcement. |
| TR-22 | **Middleware** (cross-cutting around HTTP): correlation ID, request logging, global exception → ProblemDetails, authentication/authorisation, rate limiting (gateway from P9). |
| TR-23 | **API shape:** REST, versioned by URL segment (`/api/v1`), `Asp.Versioning`, OpenAPI document per version, RFC 9457 ProblemDetails for all errors, pagination via `page`/`pageSize` with total count. |
| TR-24 | Domain events are raised inside aggregates and dispatched after the aggregate is saved (same transaction); integration events are written to the **outbox table** in the same transaction and published by the Worker. |

**As built in Phase 3.** Behaviours, in order: logging, validation, concurrency retry. There is
no transaction behaviour: the handler calls `SaveChangesAsync` itself (ADR-029), and tenancy is
checked in handlers and queries until authentication exists. Middleware, in order: correlation
ID, Serilog request logging, exception handler, HTTPS redirection, controllers. Controllers, not
minimal APIs (ADR-027). Domain events are raised by the aggregates but not dispatched yet; that
arrives with the outbox in Phase 8 (ADR-034).

---

## 7. Event flow (asynchronous, Phase 8+)

```mermaid
sequenceDiagram
    participant API as Mercato.Api
    participant DB as SQL Server (orders + outbox)
    participant WK as Worker (outbox publisher + saga)
    participant K as Kafka
    participant PAY as Payments service
    participant SIM as Simulator

    API->>DB: Order + OutboxMessage(OrderPlaced) in one tx
    WK->>DB: poll outbox
    WK->>K: publish OrderPlaced v1 (topic: orders)
    K->>PAY: OrderPlaced
    PAY->>PAY: authorise with simulated provider (pending)
    SIM->>PAY: webhook: authorised
    PAY->>K: PaymentAuthorized v1 (topic: payments)
    K->>WK: PaymentAuthorized
    WK->>DB: saga: Order → PaymentAuthorized, split VendorOrders, release→reserve stock
    WK->>K: VendorOrderCreated v1 ×n
    K->>PAY: (ignored)
    Note over WK: on PaymentDeclined → Order Rejected, holds released (compensation)
```

| ID | Rule |
|---|---|
| TR-30 | **Outbox pattern** for every publisher: event rows written transactionally with the state change; a background publisher pushes them to Kafka and marks them sent. At-least-once delivery. |
| TR-31 | **Idempotent consumers:** every event carries an `EventId`; consumers record processed IDs and skip duplicates. |
| TR-32 | **Saga in the Worker** (orchestration): the order lifecycle (`REQUIREMENTS.md` §5.1) is driven by events, with persisted saga state and explicit compensation steps. |
| TR-33 | **Topics** by module: `orders`, `payments`, `shipping`, `notifications`; key = aggregate id so events of one order stay ordered within a partition. |
| TR-34 | **Contracts versioning:** events and DTOs live in `Mercato.Contracts` under `V1/`, `V2/` namespaces; a breaking change adds a new version and the producer publishes both until consumers migrated. Never edit a published contract in place. |
| TR-35 | Scheduled jobs (hold expiry, payouts, abandoned carts, index rebuild) run in the Worker (`BackgroundService` or Quartz); when the Worker runs with 2+ replicas (P13) a **Redis distributed lock** guarantees a job runs once. |

---

## 8. Data ownership

```mermaid
flowchart LR
    subgraph mercato["SQL Server: mercato (monolith)"]
        U[Users, Roles]
        V[Vendors, Products, Categories, Reviews]
        I[InventoryItems, StockHolds]
        O[Carts, Orders, VendorOrders, OrderItems, Returns]
        OB[Outbox, ProcessedEvents, SagaState]
    end
    subgraph payments["SQL Server: payments"]
        P[Payments, ProviderTransactions, Webhooks]
    end
    subgraph shipping["PostgreSQL: shipping"]
        S[Shipments, TrackingEvents]
    end
    subgraph redis["Redis"]
        N[Notifications feed]
        C[Cache, locks, hold timers]
    end
```

| ID | Rule |
|---|---|
| TR-40 | One database per deployable owner; **no cross-database joins and no shared tables**. A service that needs another's data gets it from events (local copy) or an API call through the gateway. |
| TR-41 | Monolith schema: one EF Core `MercatoDbContext`, one schema per module (`identity.`, `catalog.`, `inventory.`, `ordering.`) so extraction later is a schema move, not a table hunt. |
| TR-42 | EF Core **code-first**, migrations in `Mercato.Infrastructure/Persistence/Migrations`, applied by the API at startup in Development and by a migration step in pipelines/compose otherwise. |
| TR-43 | Concurrency: `rowversion` on `InventoryItem` (optimistic); the last-unit race is resolved by a retried `UPDATE … WHERE available >= @qty` inside the hold transaction. Redis locks are added only where the DB cannot help (multi-instance jobs). |
| TR-44 | Money: `decimal(18,2)` + ISO currency code value object; UTC `datetime2` for all timestamps; soft delete (`IsActive`) for business records. |
| TR-45 | IDs: `Guid` (v7, sequential) primary keys; human-facing order numbers generated separately. |

---

## 9. Cross-cutting concerns

| Concern | Decision | Phase |
|---|---|---|
| **Authentication** | P4: ASP.NET Core Identity + own JWT (access 15 min, refresh 7 days, rotation). P7: Keycloak OIDC, Authorization Code + PKCE in Angular; API validates Keycloak JWTs; service-to-service via client-credentials tokens. | 4, 7 |
| **Authorisation** | Role claims → ASP.NET policies (`RequireVendor`, `RequireSupport`…); resource-based checks for ownership; vendor tenancy enforced in Application (TR-15). | 4 |
| **Validation** | FluentValidation on commands/queries via pipeline behaviour → 400 ProblemDetails with field errors; checks that need stored data (existence, uniqueness) use `MustAsync` against query ports; state-dependent rules stay in the domain (409). | 3 |
| **Errors** | Domain and application exceptions derive from `MercatoException`; `GlobalExceptionHandler` maps to RFC 9457 ProblemDetails: validation → 400, `NotFoundException` → 404, every other `MercatoException` (business rule, concurrency conflict, duplicate) → 409, rest → 500 with trace id and no internals. `Forbidden` → 403 arrives with Phase 4. | 3 |
| **Logging** | `ILogger<T>` + Serilog, configured in `appsettings`; console sink with the correlation id in every line (Seq sink from Phase 6); request logging middleware and a logging behaviour per use case; identifiers only, no payloads; levels per `GeneralRules.md` §8. | 3 |
| **Tracing/metrics** | OpenTelemetry: ASP.NET, HttpClient, EF Core, Kafka instrumentation; OTLP exporter (Aspire dashboard or Jaeger locally). | 10 |
| **Resilience** | Polly via `Microsoft.Extensions.Http.Resilience` for outgoing HTTP; retry with jitter; circuit breaker for the simulated provider. | 10 |
| **Caching** | Redis (`IDistributedCache` / `HybridCache`) for catalog reads; explicit invalidation on product change. | 10 |
| **Health** | `/health/live`, `/health/ready` (DB, Kafka, Redis checks) per deployable. | 10 |
| **Configuration** | `appsettings.json` (defaults) → `appsettings.{Env}.json` → environment variables → `dotnet user-secrets` in Development. No secrets in Git (GR-31). | 1–3 |
| **API docs** | OpenAPI document per API version (`/openapi/v1.json`) and the Scalar page (`/scalar`), both in Development only. | 3 |
| **Real-time** | SignalR hub in Notifications service; Angular client with token auth. | 9 |

---

## 10. Frontend architecture (Angular)

| ID | Rule |
|---|---|
| TR-50 | Standalone components, signals for state, `inject()` DI, OnPush change detection. No NgModules. |
| TR-51 | Folder layout: `core/` (auth, interceptors, guards, API clients), `shared/` (UI components, pipes), `features/<area>/` (catalog, cart, checkout, orders, vendor, warehouse, support, admin) — each feature lazy-loaded by route. |
| TR-52 | API access through typed client services generated or hand-written against the OpenAPI document; one `HttpInterceptor` adds the token and refreshes it; another maps ProblemDetails to UI errors. |
| TR-53 | Auth: P4–6 custom JWT flow; P7 `angular-oauth2-oidc` with PKCE against Keycloak. Role guards on routes; role-aware navigation. |
| TR-54 | Angular Material for UI; responsive layout; environment files for API base URL. |
| TR-55 | Unit tests with the Angular CLI test runner; optional Playwright e2e against docker-compose. |

---

## 11. Environments

| Environment | How it runs | Phase |
|---|---|---|
| **Local dev** | API/Worker from Visual Studio (`dotnet run`), SQL Server/Kafka/Redis/Seq from `deploy/compose/infra.yml`, Angular via `ng serve`. | 2, 6 |
| **Local full stack** | `docker compose up` in `deploy/compose/`: all infra + all apps, multi-stage Dockerfiles. | 6 |
| **Local Kubernetes** | Helm chart in `deploy/k8s/` on Docker Desktop / kind; Worker scaled to 2 to demonstrate the distributed lock. | 13 |
| **Azure** | Bicep in `deploy/azure/`: Container Apps (API, Worker, services, gateway), Azure SQL free tier, Static Web Apps (Angular), Event Hubs (Kafka protocol) or Kafka container; GitHub Actions deploy. | 14 |
| **CI** | GitHub Actions: build + test on PR, image build + push to GHCR on main, one workflow per deployable with path filters; Azure Pipelines mirror. | 12 |

---

## 12. Evolution path: monolith → services

```mermaid
flowchart LR
    P1["P1–7<br/>Api + Worker<br/>one DB<br/>all modules in-process"]
    P8["P8<br/>Kafka + outbox<br/>Worker saga<br/>Payments extracted"]
    P9["P9<br/>Gateway<br/>Shipping + Notifications extracted<br/>service-to-service auth"]
    P1 --> P8 --> P9
```

Extraction recipe (applied three times): the module already talks to the rest only via
Application interfaces and events (TR-12) → move its Domain/Application/Infrastructure folders
into a new project under `services/` → replace the in-process interface implementation in the
monolith with an event-based one → move its tables to the service's own database → route its
endpoints through the gateway. Nothing else changes.

---

## 13. Quality gates

| ID | Requirement | Phase |
|---|---|---|
| TR-60 | Build with analyzers `latest-recommended`, warnings as errors, nullable enabled, in every project (via `Directory.Build.props`). | 1 |
| TR-61 | Architecture tests (`Mercato.Architecture.Tests`, NetArchTest or ArchUnitNET) fail the build on any violation of TR-01…06 and TR-12. | 11 |
| TR-62 | Unit tests for Domain and Application without a database; integration tests with Testcontainers SQL Server (and Kafka from P8); test naming and levels per `GeneralRules.md` §10. | 11 |
| TR-63 | PR gate in CI: build, test, (later) container build. No direct pushes to `main` once CI exists. | 12 |

---

## 14. Open technical questions

- ~~Mediator: MediatR vs. hand-written `ISender`~~ — resolved in Phase 3: MediatR (ADR-026).
- ~~Controllers vs. minimal APIs~~ — resolved in Phase 3: controllers with `Asp.Versioning.Mvc` (ADR-027).
- Scheduled jobs: plain `BackgroundService` with `PeriodicTimer` vs. Quartz.NET — Phase 8.
- Angular API client: NSwag/openapi-generator vs. hand-written — Phase 5.
- Keycloak vs. Entra ID for the cloud deployment — Phase 14.

---

## 15. V1 footprint

`REQUIREMENTS-V1.md` does **not** change this architecture; it only reduces what is built inside
it. Everything in §1–§13 applies to V1 unchanged. The V1 footprint:

| Area | V1 | Grows to (final) |
|---|---|---|
| Aggregates | `User`, `Vendor`, `Category`, `Product`, `InventoryItem`+`StockHold`, `Cart`, `Order`+`VendorOrder`+`OrderItem`, `Payment`, `Shipment`, `Notification` | + `Return`, `Review`, `Payout` |
| Order states | `Placed`, `Paid`, `Rejected`, `Completed`; VendorOrder `Pending`, `Shipped`, `Delivered` | + `PaymentAuthorized`, `Picked`, `Cancelled`, `ReturnRequested`, `Refunded` |
| Payments port | `IPaymentGateway.ChargeAsync` (one step) | `AuthorizeAsync`, `CaptureAsync`, `RefundAsync`, `VoidAsync` |
| Shipping | vendor action "mark shipped" → `Shipment`; one courier event `delivered` | pick/pack steps, full tracking events |
| Roles | `Customer`, `Vendor`, `Admin` used; `WarehouseOperator`, `Courier`, `SupportAgent` defined but unused | all six with their endpoints and screens |
| Worker jobs | hold expiry; outbox publisher; saga | + payouts, abandoned carts, index rebuild |
| Events (Contracts V1) | `OrderPlaced`, `PaymentSucceeded`, `PaymentDeclined`, `VendorOrderShipped`, `ShipmentDelivered` | + authorised/captured/refunded, return events, … |

Adding an increment from `REQUIREMENTS-V1.md` §8 means adding handlers, states and events to
existing modules — never a new layer, project type or communication style.
