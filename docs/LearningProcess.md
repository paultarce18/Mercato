# Mercato – Learning Notes

> Explanations captured during the phases, for re-reading later and for interview preparation.
> Append a section per topic; keep each one self-contained.

---

## 1. Where the layers and modules come from (Phase 1)

**Question:** How does one come up with Domain / Application / Infrastructure / Api / Worker /
Contracts and the modules (Identity, Catalog, Inventory, Ordering, Payments, Shipping,
Notifications)? Is it a standard? How is a use case turned into this structure?

**Short answer:** the structure was not invented for Mercato. It is two standard cuts that the
industry converged on over ~20 years, applied to a problem of a familiar shape ("business
application with a database, an API and rules that must stay correct"). The project-specific
thinking is only *where the boundaries lie* and *what the rules are*; the rest is pattern.

### 1.1 Cut 1 — horizontal, by "reason to change": the layers

Origin: **Clean Architecture** (Robert C. Martin, 2012) = **Onion Architecture** (Jeffrey
Palermo, 2008) = **Hexagonal / Ports & Adapters** (Alistair Cockburn, 2005). All three say one
thing: *business rules must not depend on technical details.*

The questions that drive the cut:

| Question | Answer → layer |
|---|---|
| If we swapped SQL Server for PostgreSQL, what should **not** need to change? | **Domain** (entities, rules) and **Application** (use cases). Whatever would change is **Infrastructure**. |
| If we replaced the REST API with gRPC or a CLI, what should not change? | Everything except the entry point. So **Api** / **Worker** are thin outer shells (composition roots). |
| Can I test the rule "an order cannot ship before payment" without a database? | If not, the rule sits in the wrong layer. |

The dependency direction (outer → inner, never inner → outer) is just the enforcement of these
answers, done by the compiler through project references.

**Contracts** is a small extra from the microservices world: when two processes exchange
messages, the message shapes need a home that *both* can reference without either depending
on the other's internals.

### 1.2 Cut 2 — vertical, by "what changes together": the modules

Origin: **Domain-Driven Design** (Eric Evans, 2003), specifically **bounded contexts**, packaged
today as the **modular monolith**.

The questions that drive the cut:

- Which nouns and rules are always touched together? Product, price, category → Catalog.
  Order, cart, order items → Ordering. They rarely change in the same ticket as each other.
- Does the same word mean different things in different places? A "product" in the catalog has
  a description and images; a "product" in a shipment is a SKU and a weight. Two meanings →
  two modules, each with its own type.
- Who asks for changes? Vendors drive catalog changes; finance drives payments; operations
  drives shipping. Different stakeholders → different modules.
- Could this become its own service one day, or a bought component? Payments and Shipping:
  classic yes.

The layers are the same for every module; the modules are the same across every layer.
That is why the folder tree in `ARCHITECTURE.md` §5 is a grid.

### 1.3 From a use case to the structure — the method

Take one sentence from `REQUIREMENTS-V1.md` and walk it through four steps.

Example: **"Adding to cart places a timed hold on that quantity; held stock is not available
to others."** (FR-IN-02)

1. **Nouns → candidate entities.** Cart, product, quantity, hold, stock. Ask of each: does it
   have identity and a lifecycle? Cart yes, Hold yes, Stock (per product) yes. Quantity no — it
   is a value. → `Cart`, `StockHold`, `InventoryItem`.
2. **Verbs → use cases.** "Add to cart", "place hold", "release hold". Each use case becomes one
   Application handler, e.g. `AddItemToCartHandler`. That is what a button or an endpoint calls.
3. **Rules → domain methods.** "Held stock is not available to others" is a rule about
   `InventoryItem`: `inventoryItem.Hold(quantity, cartId, expiresAt)` throws if
   `available < quantity`. "Timed" means the hold carries an expiry — a property on `StockHold`.
   Rules live on the entity that owns the data they protect.
4. **What the use case needs from the outside → ports.** To do its job the handler must *load*
   the cart and the inventory item, *know the time* (for the expiry) and *save*. Each of those is
   a question to the outside world, so each becomes an interface in Application:
   `ICartRepository`, `IInventoryRepository`, `TimeProvider`, `IUnitOfWork`. Infrastructure
   answers them with EF Core and the system clock. The interfaces were not designed up front;
   the use case *told us* which ones it needs.

Then the module question: `Cart` belongs to Ordering, `InventoryItem` to Inventory. The
handler in Ordering needs to touch Inventory. Rule TR-12 says not through Inventory's entity
directly, so the use case needs one more port — `IStockReservationService` — which Inventory
implements. That interface exists *only because the use case crossed a module boundary*; it was
discovered, not planned.

Do this for five or six use cases and the folder tree in `ARCHITECTURE.md` §5 writes itself.
The aggregate list in TR-14 is the union of step 1 across the V1 requirements.

### 1.4 Why it looks like the details were "already known"

After the method has been applied a few times, the layering becomes a reflex and all the real
thinking goes into the two project-specific things: where the module boundaries lie, and what
the rules are. Those are the items in `ARCHITECTURE.md` marked as proposals to confirm.

### 1.5 How to make it stick

- Phase 2 is this method applied for real: take the V1 requirements one by one, derive entities
  and rules, and watch handlers and ports appear from the use cases rather than from a diagram.
- Reading: Vlad Khononov, *Learning Domain-Driven Design* (O'Reilly, 2021) — short and modern,
  covers bounded contexts and the layering together. Robert C. Martin, *Clean Architecture*
  (2017) — the classic for cut 1.
- A test to apply to any design: for every class ask **"what would make me change this
  file?"** If the answer contains two unrelated things ("the price rule changed" *and* "we moved
  to PostgreSQL"), the cut is in the wrong place.

### 1.6 Vocabulary

| Term | Meaning here |
|---|---|
| Layer | Horizontal cut by reason to change (Domain, Application, Infrastructure, entry points). |
| Module / bounded context | Vertical cut by what changes together (Catalog, Ordering, …). |
| Entity / aggregate | An object with identity and lifecycle; an aggregate is the entity that guards a group of them (`Order` guards `VendorOrder` and `OrderItem`). |
| Value object | Data without identity (a quantity, a money amount). |
| Use case / handler | One action a user or the system can take; one class in Application. |
| Port | An interface Application declares for something it needs from outside (repository, clock, payment gateway). |
| Adapter | The Infrastructure implementation of a port (EF Core repository, system clock). |
| Composition root | The entry-point project that wires ports to adapters (DI) — `Mercato.Api`, `Mercato.Worker`. |
| Contract | A message or DTO shape shared between processes (`Mercato.Contracts`). |

---

## 2. Where Entity, AggregateRoot and Money come from (Phase 2)

**Question:** I would never have come up with base classes like `Entity` and `AggregateRoot`.
How does one arrive at them, and how can I learn to do it? Why does everything have an `Id`?

**Short answer:** nobody invents them from first principles. They are **extracted** from
duplication, the way any base class is, and then named by the industry (Evans, *DDD*, 2003;
Vernon, *Implementing DDD*, 2013). Seeing the finished classes without the problem that
produced them is what makes them feel abstract.

### 2.1 The three rounds that produce the classes

1. **Plain classes.** `Vendor`, `Category`, `Product` each get their own `Id`, an
   empty-id check and a factory that generates a Guid. By the third class the duplication is
   obvious (K-08: extract on the third occurrence). The extracted part is `Entity`.
2. **Equality.** Two `Product` objects loaded separately from the DB are not `==` although
   they are the same row; `HashSet` and `Contains` misbehave. The fix, compare by type + id,
   is needed by every entity, so it moves into `Entity`.
3. **Events.** `cart.Checkout()` must lead to a payment and a notification, but the handler
   may not call four modules (TR-12). Instead the aggregate *records* "OrderPlaced happened"
   and others react after saving. The recorded list is `AggregateRoot`. Only aggregate roots
   announce things (an `OrderItem` never does), so it is a second class, not part of `Entity`.

`Money` follows the same path: `decimal Price`, `decimal UnitPrice`, `decimal Total` all need
the same rules (non-negative, two decimals, never add EUR to USD), so one type owns them.

### 2.2 Why everything has an Id

The business reason comes first: two things must be distinguishable even when their values
look the same (two vendors named "Müller"), and a thing stays *the same thing* when its
values change (a product after a price change). That is what "entity" means: identity outlives
values. The database primary key, `Equals` and references across modules (`Product.VendorId`)
are consequences of that. Things without identity (a `Money` amount, an address) are value
objects and carry no `Id`.

### 2.3 How to learn this

- **Write the naive version first.** When something feels repetitive or awkward, that is the
  signal; the pattern is only the name of the fix.
- **Ask "what would I lose if I deleted this class?"** Without `Entity`: `Id` and `Equals`
  copied into every class. Without `AggregateRoot`: no way to announce events without calling
  other modules. If no concrete loss can be named, the class should not exist (K-02).
- **Read one source:** Khononov, *Learning Domain-Driven Design*, ch. 6 ("Tackling Complex
  Business Logic"), after having touched `Vendor`.
- Most of the difficulty of this project is business logic (where stock holds live, what
  happens when a hold expires mid-checkout), not these ~150 lines of infrastructure.

### 2.4 Vocabulary

| Term | Meaning here |
|---|---|
| Entity | Object with identity that outlives its values; base class `Entity` provides `Id` and equality. |
| Aggregate root | Entity that guards a group of related entities and records domain events (`AggregateRoot`). |
| Value object | Data without identity, compared by value, immutable (`Money`, implemented as a `record`). |
| Domain event | Something that happened inside an aggregate, raised with `Raise(...)`, dispatched after save. |

---

## 3. What a `public sealed record` is (Phase 2)

**Question:** `public sealed record` classes are new to me. What are they and why are they used?

**Short answer:** a `record` is a class for which the compiler generates *value-based* equality, a
readable `ToString()` and copy-with-changes (`with`). `sealed` (nothing can inherit from it) and
`public` are independent keywords and mean what they always mean.

### 3.1 Equality by values

```csharp
class  MoneyClass  { decimal Amount; string Currency; }
record MoneyRecord { decimal Amount; string Currency; }

new MoneyClass(10, "EUR")  == new MoneyClass(10, "EUR")   // false: two different objects
new MoneyRecord(10, "EUR") == new MoneyRecord(10, "EUR")  // true: same values
```

A class compares *which object* it is; a record compares *what it contains*. That is right for
things where two with the same content are interchangeable (an amount, an address, an event) and
wrong for things with identity (two products with the same name are still two products, which is
why `Entity` overrides `Equals` to compare ids).

### 3.2 The one-line (positional) form

```csharp
public sealed record OrderPaid(Guid OrderId) : DomainEvent;
```

is shorthand for a record with a constructor taking `orderId`, a read-only property `OrderId`,
inheriting from the `DomainEvent` record, and no body. Create it with `new OrderPaid(order.Id)`,
read it with `evt.OrderId`.

### 3.3 Records with a body

`Money` and `ShippingAddress` are records written the long way: a normal constructor that
validates, get-only properties. They get value equality and still enforce their rules, and since
the values cannot change afterwards there is never a half-valid instance.

### 3.4 Rule of thumb

- No identity and never changes (value object, event, small data carrier such as `OrderLine`):
  **record**. Less code, no accidental mutation, correct equality.
- Has identity and a lifecycle (`Entity`, `AggregateRoot`): **class**.

### 3.5 Vocabulary

| Term | Meaning here |
|---|---|
| `record` | Class with generated value equality, `ToString()` and `with`. |
| Positional record | One-line form `record Name(Type Property, ...)` that generates constructor and properties. |
| `sealed` | Nothing can inherit from the type; the default for concrete classes in this code base. |
| `init` | Property that can be set only while the object is being created. |

---

## 4. Foreign keys, cascading, unique indexes and join tables in `ProductConfiguration` (Phase 2)

**Question:** What do Index, Foreign Key, Join Table, UNIQUE INDEX, cascading and non-cascading
mean, explained on Mercato's own `ProductConfiguration`?

**Short answer:** each line of an `IEntityTypeConfiguration` becomes a piece of SQL in the
migration. Foreign keys keep references valid, the delete behaviour decides what a parent delete
does to its children, indexes make lookups fast, a unique index also forbids duplicates, and a
join table is how a relational database stores a many-to-many relationship.

### 4.1 What the configuration generates

```sql
CREATE TABLE catalog.Products (
    Id            UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,   -- ValueGeneratedNever: Guid v7 from our code
    VendorId      UNIQUEIDENTIFIER NOT NULL,
    CategoryId    UNIQUEIDENTIFIER NOT NULL,
    Name          NVARCHAR(200)  NOT NULL,
    Description   NVARCHAR(2000) NOT NULL,
    Sku           NVARCHAR(50)   NOT NULL,
    ImageUrl      NVARCHAR(2048) NULL,
    IsActive      BIT NOT NULL,
    PriceAmount   DECIMAL(18,2) NOT NULL,                  -- OwnsOne(Price)
    PriceCurrency NCHAR(3)      NOT NULL,
    CONSTRAINT FK_Products_Vendors_VendorId
        FOREIGN KEY (VendorId)   REFERENCES catalog.Vendors(Id)    ON DELETE NO ACTION,
    CONSTRAINT FK_Products_Categories_CategoryId
        FOREIGN KEY (CategoryId) REFERENCES catalog.Categories(Id) ON DELETE NO ACTION
);

CREATE UNIQUE INDEX IX_Products_VendorId_Sku ON catalog.Products(VendorId, Sku);
CREATE        INDEX IX_Products_CategoryId   ON catalog.Products(CategoryId);
```

### 4.2 Foreign key

`HasOne<Vendor>().WithMany().HasForeignKey(product => product.VendorId)` means: every
`Products.VendorId` must exist as a `Vendors.Id`. The database rejects a product pointing at a
vendor that does not exist, so no product can be orphaned.

`HasOne<Vendor>()` has no navigation property: `Product` holds only `VendorId`, not a `Vendor`
object (aggregates reference each other by id, TR-15). EF still creates the real constraint.

Foreign keys exist only **inside** a module (TR-12). Product → Vendor and Product → Category are
both Catalog, so they get one. `CartItem.ProductId` (Ordering) and `StockHold.CartId`
(Inventory) cross module boundaries: plain Guid columns, no FK; the application keeps them
consistent.

### 4.3 Non-cascading delete (`Restrict`)

`.OnDelete(DeleteBehavior.Restrict)` becomes `ON DELETE NO ACTION`. Deleting a vendor that
still has products fails with error 547.

EF Core's **default for a required FK is `Cascade`**. Without the explicit `Restrict`, deleting a
vendor would silently delete all its products. BR-12 says business records are never deleted
(vendors and products are deactivated instead), so `Restrict` is the database's safety net
against a buggy query or a manual delete in SSMS.

### 4.4 Cascading delete

`ON DELETE CASCADE`: deleting the parent deletes its children automatically. Right when the
child has no meaning without the parent. Mercato's candidates are the parent/child pairs inside
one aggregate: `Cart` → `CartItem`, `InventoryItem` → `StockHold`, `Order` → `VendorOrder` →
`OrderItem`.

Rule of thumb for this code base: **inside an aggregate, cascade; between aggregates, restrict
(or no FK at all across modules).**

A third option, `ON DELETE SET NULL`, keeps the children and clears the link; it needs a
nullable FK column. SQL Server refuses schemas with multiple cascade paths to one table
(error 1785); the fix is to make one of the paths non-cascading.

### 4.5 Unique index

`HasIndex(product => new { product.VendorId, product.Sku }).IsUnique()` is a **composite**
unique index: the *pair* must be unique.

| VendorId | Sku | Insert allowed? |
|---|---|---|
| Vendor A | `PK-200` | yes |
| Vendor B | `PK-200` | yes, different vendor |
| Vendor A | `PK-200` | no, error 2601 (duplicate key) |

It has to live in the database: a single `Product` cannot see the other products, and an
application-side "does this SKU exist?" check races when two requests insert the same SKU at the
same moment. The handler catches the `DbUpdateException` and turns it into a "SKU already exists"
error.

### 4.6 Join table

Relational tables cannot store a list in a column, so a many-to-many relationship needs a third
table. Mercato V1 has none: a product has exactly one category and one vendor (one-to-many, an
FK column on `Products`). If a product could belong to several categories, `CategoryId` would
move into:

```sql
CREATE TABLE catalog.ProductCategories (
    ProductId  UNIQUEIDENTIFIER NOT NULL REFERENCES catalog.Products(Id)   ON DELETE CASCADE,
    CategoryId UNIQUEIDENTIFIER NOT NULL REFERENCES catalog.Categories(Id) ON DELETE CASCADE,
    PRIMARY KEY (ProductId, CategoryId)
);
```

One row = one link. The composite primary key prevents the same link twice. Cascade is right on
both sides: a link whose product or category is gone is meaningless.

### 4.7 Two more concepts in the same file

- **Owned type** (`OwnsOne(product => product.Price, ...)`): `Money` has no identity and no
  table; its `Amount` and `Currency` become columns of `Products` (TR-44).
- **Guid v7 with `ValueGeneratedNever()`**: the primary key is the clustered index (rows are
  stored sorted by it). Random Guids (v4) insert all over it and fragment it; v7 Guids are
  time-ordered, so new rows append at the end (TR-45).

### 4.8 Vocabulary

| Term | Meaning here |
|---|---|
| Foreign key | Constraint: a column's value must exist as the primary key of another table. |
| Referential integrity | The guarantee foreign keys give: no reference points at nothing. |
| `Cascade` | Deleting the parent deletes its children. |
| `Restrict` / `NoAction` | Deleting a parent that still has children fails. |
| `SetNull` | Deleting the parent clears the children's FK column. |
| Unique index | Index that also forbids two rows with the same key value(s). |
| Composite key / index | Key or index made of more than one column; the combination counts. |
| Join table | Third table holding pairs of FKs; models many-to-many. |
| Owned type | Value object stored as columns of its owner's table. |

---

## 5. What an index is, by example (Phase 2)

**Question:** I still don't get indexes. Examples?

**Short answer:** an index is a separate, **sorted** copy of one or more columns, each entry
pointing back to its row. Because it is sorted, SQL Server can jump to the right place instead
of reading the whole table, like the index at the back of a book or a phone book sorted by
surname.

### 5.1 Without an index: table scan

```sql
SELECT * FROM catalog.Products WHERE CategoryId = @cranes;
```

With 1,000,000 products and no index on `CategoryId`, SQL Server reads **every row** and checks
each one. That is a **table scan**: a cookbook without an index, flipping every page.

### 5.2 With an index: index seek

`IX_Products_CategoryId` (EF creates it automatically for the FK) is a sorted list:

| CategoryId (sorted) | → row |
|---|---|
| Cranes | 1 |
| Cranes | 5 |
| Electronics | 4 |
| Parts | 2 |
| Parts | 3 |

SQL Server jumps to where "Cranes" starts, reads the matching entries, stops at "Electronics"
and fetches only rows 1 and 5. That is an **index seek**. The real structure is a B-tree, so
even a million rows take about 3–4 page reads to find the starting point, instead of thousands.

### 5.3 An index helps only queries on its own columns

```sql
SELECT * FROM catalog.Products WHERE Name = 'Winch';   -- scan: nothing is sorted by Name
```

A phone book sorted by surname cannot find "everyone whose number ends in 42". If name search
gets slow, add an index on `Name`.

### 5.4 Composite index and the leftmost-column rule

`IX_Products_VendorId_Sku` is sorted by `VendorId`, then by `Sku` within each vendor (surname,
then first name):

| VendorId | Sku | → row |
|---|---|---|
| Vendor A | HB-10 | 2 |
| Vendor A | PK-200 | 1 |
| Vendor A | PK-300 | 5 |
| Vendor B | OF-9 | 1000000 |
| Vendor B | RC-1 | 4 |

```sql
WHERE VendorId = @a AND Sku = 'PK-200'   -- seek: both columns ("Miller, Anna")
WHERE VendorId = @a                      -- seek: first column only ("all Millers")
WHERE Sku = 'PK-200'                     -- scan: second column only ("all Annas")
```

A composite index helps only when the query filters on its **first** column. That is also why
EF did not create a separate `IX_Products_VendorId`: this index already covers it.

### 5.5 Unique = index + rule

Because the index is sorted, "does Vendor A already have `PK-200`?" is one lookup. A unique
index does that check on every insert and rejects duplicates (§4.5).

### 5.6 The cost

Every index is a sorted copy that must stay sorted. Inserting one product writes the row **and**
an entry in each index. Indexes make **reads faster and writes slower** and use disk space.
Index the columns used in `WHERE`, `JOIN ... ON` and `ORDER BY`; a catalog (read often, written
rarely) benefits; a write-heavy log table wants few indexes.

### 5.7 Clustered vs non-clustered

The primary key `Id` is the **clustered** index: the table rows themselves are stored sorted by
it, which is why `WHERE Id = @id` is always fast. A table has only one clustered index (rows can
be stored in one order only). All others are **non-clustered**: separate sorted lists pointing
back to the rows.

### 5.8 See it in SSMS

```sql
SET STATISTICS IO ON;
SELECT * FROM catalog.Products WHERE Name = 'Winch';         -- note "logical reads"
SELECT * FROM catalog.Products WHERE CategoryId = @someId;   -- compare
```

Turn on *Include Actual Execution Plan* (Ctrl+M) before running: the first shows a scan, the
second an **Index Seek** with far fewer logical reads. With a handful of rows the difference is
invisible; insert ~100,000 test rows and it becomes obvious.

### 5.9 Vocabulary

| Term | Meaning here |
|---|---|
| Index | Separate sorted structure (B-tree) over one or more columns, pointing back to rows. |
| Table scan | Reading every row because no index fits the query. |
| Index seek | Jumping straight to matching entries through an index. |
| Clustered index | The table itself, stored sorted by this key (the primary key by default). |
| Non-clustered index | A separate sorted list with pointers to the rows. |
| Leftmost-column rule | A composite index helps only queries that filter on its first column. |
| Logical reads | Pages read to answer a query; the number to compare. |

---

## 6. What a JOIN is, and what it returns (Phase 2)

**Question:** What is the JOIN operation? Is its result like a table?

**Short answer:** a JOIN combines rows from two or more tables by matching a column in one to a
column in the other, usually following a foreign key. The result is a table-shaped **result
set** (rows and columns) that exists only while the query runs; nothing new is stored.

### 6.1 Why it is needed

`Products` stores `CategoryId`, not the category name. The name lives in one place, so renaming
a category updates one row, not thousands of products. To *show* a product with its category
name, a JOIN puts them back together.

Sample data:

| Categories.Id | Name |
|---|---|
| C1 | Cranes |
| C2 | Parts |
| C3 | Electronics |

| Products.Id | Name | CategoryId | VendorId |
|---|---|---|---|
| P1 | Crane Arm | C1 | V1 |
| P2 | Hook Block | C2 | V1 |
| P3 | Winch | C2 | V2 |
| P4 | Loader Crane | C1 | V2 |

| Vendors.Id | Name |
|---|---|
| V1 | Palfinger Store |
| V2 | Lift Parts SRL |
| V3 | New Vendor Ltd |

### 6.2 INNER JOIN: only rows with a match on both sides

```sql
SELECT p.Name AS Product, c.Name AS Category
FROM catalog.Products p
INNER JOIN catalog.Categories c ON c.Id = p.CategoryId;
```

| Product | Category |
|---|---|
| Crane Arm | Cranes |
| Hook Block | Parts |
| Winch | Parts |
| Loader Crane | Cranes |

`p` and `c` are aliases; `ON` is the matching rule (here exactly the FK). Electronics is missing
because no product matches it.

### 6.3 LEFT JOIN: everything from the left table, matches if any

```sql
SELECT v.Name AS Vendor, COUNT(p.Id) AS ProductCount
FROM catalog.Vendors v
LEFT JOIN catalog.Products p ON p.VendorId = v.Id
GROUP BY v.Name;
```

| Vendor | ProductCount |
|---|---|
| Palfinger Store | 2 |
| Lift Parts SRL | 2 |
| New Vendor Ltd | 0 |

Unmatched right-side columns come back as `NULL`. With INNER JOIN the new vendor would disappear
from an admin page. RIGHT JOIN is the mirror image (rare); FULL OUTER JOIN keeps unmatched rows
from both sides.

### 6.4 Several joins: the catalog list (FR-CT-04)

```sql
SELECT p.Name, p.PriceAmount, p.PriceCurrency, c.Name AS Category, v.Name AS Vendor
FROM catalog.Products p
INNER JOIN catalog.Categories c ON c.Id = p.CategoryId
INNER JOIN catalog.Vendors    v ON v.Id = p.VendorId
WHERE p.IsActive = 1 AND c.Id = @categoryId
ORDER BY p.Name
OFFSET 0 ROWS FETCH NEXT 20 ROWS ONLY;
```

Each JOIN adds another table's columns to the row.

### 6.5 Joins and indexes

To evaluate `ON c.Id = p.CategoryId` quickly, both sides need an index: `Categories.Id` is the
primary key, `Products.CategoryId` has the FK index. That is the main reason EF indexes every
foreign key: **FK columns are what you join on.**

### 6.6 The result is a (virtual) table

- **Nothing is stored.** The source tables are unchanged; run the query tomorrow after a rename
  and the result shows the new name.
- **Rows repeat data.** One row per match, so the "one" side of a one-to-many is copied onto
  each matching row ("Cranes" appears twice; a vendor with 500 products appears 500 times).
- **It can be queried further.** A CTE names a result for the rest of one statement:

  ```sql
  WITH ProductsWithCategory AS (
      SELECT p.Name AS Product, c.Name AS Category
      FROM catalog.Products p
      INNER JOIN catalog.Categories c ON c.Id = p.CategoryId
  )
  SELECT Category, COUNT(*) AS Products
  FROM ProductsWithCategory
  GROUP BY Category;
  ```

- **A view stores the query, not the data.** `CREATE VIEW catalog.ProductsWithCategory AS
  SELECT ...` can then be queried like a table; the JOIN is re-run each time.
- **In C# each row becomes an object** in the list EF Core returns.

### 6.7 The same in EF Core

`Product` has no `Category` navigation property, so the join is explicit:

```csharp
var products = await (
    from product in db.Products
    join category in db.Categories on product.CategoryId equals category.Id
    where product.IsActive
    select new { product.Name, Category = category.Name }
).ToListAsync();
```

EF translates it into the INNER JOIN of §6.2. Left joins: `.LeftJoin(...)` in recent EF Core,
or `join ... into g from x in g.DefaultIfEmpty()` in older versions.

Joins stay **inside a module** (TR-12). Joining `catalog.Products` to `ordering.CartItems` in one
query would couple the modules; Ordering gets product data through an interface or keeps a copy
taken at order time.

### 6.8 Vocabulary

| Term | Meaning here |
|---|---|
| JOIN | Combines rows of two tables whose columns match the `ON` condition. |
| INNER JOIN | Keeps only rows with a match on both sides. |
| LEFT JOIN | Keeps all rows of the left table; missing right-side values are `NULL`. |
| Result set | The table-shaped result of a query; not stored. |
| Alias | Short name for a table in a query (`catalog.Products p`). |
| CTE | `WITH name AS (...)`: a named result usable like a table within one statement. |
| View | A stored query that can be selected from like a table. |

---

## 7. DTOs and repositories (Phase 3 topic, asked during Phase 2)

**Question:** Shouldn't the project have DTOs and repositories? What are they, and do we need
them?

**Short answer:** yes, both, and both are already planned in `ARCHITECTURE.md` (TR-02, TR-03,
TR-13, TR-20). They belong to **Phase 3** (Application layer and API). Phase 2 only builds the
domain and the database, so neither exists yet. The Phase 3 handlers will show which repository
methods and which DTO shapes are actually needed (§1.3).

### 7.1 DTO (Data Transfer Object)

A plain data shape whose only job is to cross a boundary: no behaviour, usually a `record`.

```csharp
public sealed record ProductDto(Guid Id, string Name, decimal Price, string Currency, bool IsActive);
```

Domain classes are never sent out through the API:

- **Leaking internals:** `Product` has private setters, methods and `DomainEvents`; `Order` →
  `VendorOrder` → ... can form loops when serialised.
- **Coupling the API to the database:** renaming a domain property would break every client. A
  DTO is a promise to the client and changes only on purpose (GeneralRules, "interfaces as
  contracts").
- **Over-posting:** if a client could post a `Product`, it could set `IsActive` or `VendorId`.
- **Reads need less than an aggregate:** a product list needs name, price and image. EF fills a
  DTO straight from SQL with `.Select(p => new ProductDto(...))` (TR-20: queries may bypass the
  domain).

Where they live:

| Kind | Project / folder |
|---|---|
| Request and response shapes of the API | `Mercato.Api` (next to the endpoints) |
| Query results | `Mercato.Application/<Module>/<UseCase>/` (e.g. `GetProductById/ProductDto.cs`) |
| Shapes shared between processes (integration events) | `Mercato.Contracts` (TR-02) |

### 7.2 Repository

A collection-like object that loads and saves one kind of aggregate, so the use case never sees
SQL or EF Core.

```csharp
// Port: declared in Mercato.Application
public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    void Add(Product product);
}
```

The implementation (the adapter) lives in `Mercato.Infrastructure/Persistence/Repositories/` and
uses `MercatoDbContext`. A handler loads the aggregate through the repository, calls its domain
methods, and the unit of work saves. The handler does not know whether the database is SQL Server
or a fake in a test.

Rules from the architecture:

- **One repository per aggregate root (TR-13):** `ICartRepository` exists, `ICartItemRepository`
  does not, for the same reason `CartItem` has no `DbSet`.
- **The interface belongs to Application (TR-03):** Application must not depend on EF Core, so it
  declares what it needs and Infrastructure implements it.
- **It returns the whole aggregate:** "get cart" loads the cart with its items (`Include`), ready
  for the domain rules. This is why the child-collection mappings of Phase 2 matter.

Honest trade-off: `DbContext` already is a repository plus a unit of work, and many teams skip
the extra layer. Mercato keeps the ports so that Application stays free of EF Core and handler
tests need no database. GeneralRules K-04 (no indirection without a reason) applies: repositories
stay thin, with only the methods a handler really calls.

### 7.3 Reads do not need repositories

Queries (TR-20) can project directly from the `DbContext` into DTOs. Repositories are for the
**write side**, where the aggregate and its rules are needed.

### 7.4 Vocabulary

| Term | Meaning here |
|---|---|
| DTO | Behaviour-free data shape that crosses a boundary (API, message). |
| Port | Interface declared by Application for something it needs (`IProductRepository`). |
| Adapter | Infrastructure class that implements a port (EF Core repository). |
| Repository | Loads and saves whole aggregates of one root type; one per aggregate root. |
| Unit of work | Saves all changes of a use case in one transaction (`IUnitOfWork`, `SaveChangesAsync`). |
| Over-posting | A client sets fields it should not by sending more data than the endpoint expects. |

---

## 8. Dependency injection, the container, MediatR and the inverted reference (Phase 3)

**Question:** What is dependency injection, what are "the container" and "registrations", what
does the `DependencyInjection` class in each project do, what does MediatR do, and why does
Infrastructure reference Application when it is the handler in Application that calls the
database code?

**Short answer:** a class states in its constructor what it needs; a **container** created by
ASP.NET Core at startup builds those objects and passes them in. Each layer lists what it offers
in one `Add...` method. **MediatR** maps a message to its handler. The reference from
Infrastructure to Application exists so that Infrastructure can implement interfaces that
Application declares; this keeps the business logic independent of the database.

### 8.1 Dependency injection

A class needs other objects to do its job: its **dependencies**. A handler that loads a product
needs database access.

```csharp
// Without DI: the class builds what it needs, so it must know connection strings and EF setup.
private readonly MercatoDbContext dbContext = new MercatoDbContext(/* options... */);
```

```csharp
// With DI: the class only says what it needs. Someone else creates it and passes it in.
public GetProductByIdHandler(MercatoDbContext dbContext)
{
    this.dbContext = dbContext;
}
```

Why:

- **Classes stay simple:** the handler knows nothing about connection strings or SQL Server.
- **One place to change things:** another database means another registration, not edits in
  every class that touches data.
- **Testing:** a test can pass a fake instead of a real database (Phase 11).
- **Lifetime:** one HTTP request gets exactly one `DbContext`, shared by everything in that
  request, so a cart change and a stock change are saved together.

### 8.2 The container and registrations

Three different things that are easy to mix up:

| Thing | What it is |
|---|---|
| `Mercato.Api` | The project; when started it is the running program. |
| `Program.cs` | A file in that project: the startup instructions, run once from top to bottom. |
| The container | An object in memory, created by ASP.NET Core from those instructions. |

The container is a lookup table with a factory attached. A **registration** is one row:

| When someone asks for... | ...build it like this | ...and keep it for |
|---|---|---|
| `MercatoDbContext` | with SQL Server and the connection string | one HTTP request |
| `IRequestHandler<GetProductByIdQuery, ProductDto?>` | create a `GetProductByIdHandler` | one HTTP request |
| `ILogger<T>` | the framework's logger | the whole application |

```csharp
WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication(...);      // builder.Services = the registration list
builder.Services.AddInfrastructure(...);

WebApplication app = builder.Build();      // the container is created from the list

// app.Services IS the container.
```

Order of events:

1. `CreateBuilder` creates the registration list (with the framework's own rows).
2. The `Add...` calls add rows. Nothing is created yet; these are only instructions.
3. `Build()` turns the list into the container. The list is closed from here.
4. A request arrives. The container reads the constructor of the class that is needed, builds
   its dependencies first, then the class itself.
5. The request ends and the container disposes what it built for that request.

A missing row shows up as `Unable to resolve service for type ...` at runtime.

Picture: `Mercato.Api` is a restaurant, `Program.cs` is the opening routine each morning, the
container is the storeroom stocked during that routine. During the day whoever needs an
ingredient takes it from the storeroom instead of going shopping.

### 8.3 The `DependencyInjection` class in each project

The class does not perform dependency injection (the container does). It is only the
**registration list of one project**: `AddApplication()` adds the Application layer's rows
(MediatR and the handlers), `AddInfrastructure()` adds the Infrastructure layer's rows (the
`DbContext`, later the repositories).

It is a separate class per layer so that `Program.cs` does not need to know what is inside each
layer. There is **one container per running application**, not one per project: Domain,
Application and Infrastructure are libraries loaded into `Mercato.Api`. `Mercato.Worker` is a
second application with its own container; it calls the same two methods to fill it.

`Mercato.Api` is the only project that references all layers, which is why it is called the
**composition root** (TR-05).

### 8.4 What MediatR does

One job: given a message, find the class that handles it and run it.

```csharp
// The endpoint says WHAT it wants; it never names the handler class.
ProductDto? product = await sender.Send(new GetProductByIdQuery(id), cancellationToken);
```

Behind that line MediatR looks at the message type, asks the container for the handler of that
type, calls its `Handle` method and returns the result.

| | Container | MediatR |
|---|---|---|
| Question it answers | "How do I build this object?" | "Which handler belongs to this message?" |
| Comes from | ASP.NET Core | NuGet package |

Second benefit: every message passes through MediatR, so validation, logging and the transaction
can be added once (pipeline behaviours, TR-21) and apply to every use case.

MediatR decouples the **endpoints** (Api) from the **handlers** (Application). It does not
decouple anything from Domain or Infrastructure; other mechanisms do that (8.5).

### 8.5 What keeps the layers apart

| Boundary | Mechanism |
|---|---|
| Endpoint (Api) → handler (Application) | MediatR: the endpoint sends a message. |
| Handler (Application) → database code (Infrastructure) | Interface + container (8.6). |
| Everything → Domain | Project references: Domain references nothing. |

```
Endpoint ──MediatR──▶ Handler ──interface + container──▶ Repository ──EF Core──▶ SQL Server
 (Api)              (Application)                      (Infrastructure)
                         │
                         └── calls methods on ──▶ Product, Cart, Order (Domain)
```

One request, `GET /api/v1/products/{id}`:

1. The request arrives; ASP.NET Core opens a scope (a box for this request's objects).
2. The endpoint gets MediatR's sender from the container (row added by `AddApplication`).
3. The endpoint sends `GetProductByIdQuery`; MediatR asks the container for its handler.
4. The container reads the handler's constructor, builds the database access it asks for (row
   added by `AddInfrastructure`), then the handler.
5. The handler runs and returns a DTO.
6. The response goes out; the scope closes and its objects are disposed.

### 8.6 Why Infrastructure references Application (dependency inversion)

The handler lives in Application and calls database code that lives in Infrastructure, yet
Application does not reference Infrastructure. The reference points the other way.

```csharp
// Mercato.Application: the port. Says what is needed, not how. No EF Core here.
public interface IProductRepository
{
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
}
```

```csharp
// Mercato.Application: the handler asks for the interface only.
public ChangeProductPriceHandler(IProductRepository productRepository)
{
    this.productRepository = productRepository;
}
```

```csharp
// Mercato.Infrastructure: the adapter. It can see the interface because of the reference.
internal sealed class ProductRepository : IProductRepository
{
    // ...loads the product from SQL Server through MercatoDbContext...
}
```

```csharp
// AddInfrastructure(): "when anyone asks for IProductRepository, give them a ProductRepository".
services.AddScoped<IProductRepository, ProductRepository>();
```

| Moment | Who knows whom |
|---|---|
| Compile time (project references) | Infrastructure knows Application; Application knows nothing about Infrastructure. |
| Runtime (container) | The handler receives a `ProductRepository` object but holds it as `IProductRepository`. |

```
Compile time:   Application  ◀── references ──  Infrastructure
                (interface)                     (implementation)

Runtime:        Handler  ──calls──▶  IProductRepository  ◀──is a──  ProductRepository
```

Infrastructure references Application for two things: to see the interfaces it implements, and
to reach Domain through it (the EF Core mappings of Phase 2 need `Product`, `Order`, ...).

**Why it feels backwards:** the intuitive rule is "the caller references the callee" (classic
layered architecture, where Application references the data layer). Clean Architecture replaces
it with: **the important code must not depend on the replaceable code.** Business rules are the
stable, valuable part; the database, Kafka, the payment provider and e-mail are details.

**Socket and plug:** Application defines the socket ("anything plugged in here can load a
product"). Infrastructure builds a plug that fits. Whoever builds the plug needs the socket's
specification, not the other way around. The socket does not know what is plugged in: SQL Server
today, a fake in a test.

**Cost:** one extra interface per repository, and F12 on a call lands on the interface, not on
the SQL code. Not worth it for a small app. Mercato pays it because Payments, Shipping and
Notifications are extracted into services (Phases 8-9) and tests run without a database
(Phase 11).

### 8.7 Vocabulary

| Term | Meaning here |
|---|---|
| Dependency | An object a class needs in order to work. |
| Dependency injection | The class receives its dependencies (constructor) instead of creating them. |
| Container | The object that builds and hands out dependencies (`app.Services`). |
| Registration | One rule in the container: which type, how to build it, how long it lives. |
| Scope / scoped | Lifetime of one HTTP request; one instance per request. |
| Composition root | The place where all registrations meet: `Program.cs` of Api and Worker. |
| Mediator | Object that routes a message to its single handler (here: MediatR). |
| Dependency inversion | The call goes outward (Application → Infrastructure), the reference goes inward. |

---

## 9. async, await, Task and threads, explained on a controller action (Phase 3)

**Question:** In `ProductsController.GetByIdAsync`, what do `async`, `await`, `Task<T>` and
`ConfigureAwait(false)` do? How does multithreading work here?

```csharp
public async Task<ActionResult<ProductDto>> GetByIdAsync(Guid productId, CancellationToken cancellationToken)
{
    ProductDto? product = await sender.Send(new GetProductByIdQuery(productId), cancellationToken)
        .ConfigureAwait(false);

    if (product is null)
    {
        return NotFound();
    }

    return Ok(product);
}
```

**Short answer:** the method spends almost all its time waiting for SQL Server. `await` gives
the thread back to the thread pool during that wait, so a few threads can serve many requests.
Async is about **not blocking while waiting**; it is not about running things in parallel.

### 9.1 The picture: a waiter in a restaurant

- **Synchronous waiter:** takes the order, walks to the kitchen and stands there until the food
  is ready. One table at a time; 100 tables need 100 waiters, most of them standing around.
- **Asynchronous waiter:** takes the order, hands the kitchen a ticket and serves other tables.
  When the kitchen rings the bell, any free waiter brings the plate. Five waiters handle 100
  tables.

| Restaurant | API |
|---|---|
| Waiter | Thread (from the thread pool) |
| Table | HTTP request |
| Kitchen | Database (or any other I/O: HTTP call, file) |
| Kitchen ticket | `Task` |
| Customer leaves early | `CancellationToken` is cancelled |

### 9.2 The four pieces

| Piece | Meaning |
|---|---|
| `Task<T>` | A promise: "a `T` will arrive later". `sender.Send(...)` returns the task at once, while the work is still running. `Task` without `<T>` means "will finish later, no result". |
| `await` | "Continue here when the task is done; meanwhile free the thread." It also unwraps the task: `product` receives the value. |
| `async` | A marker on the method. It allows `await` inside and lets the compiler split the method into "before the await" and "after". It starts no thread and runs nothing in the background. |
| `async Task<ActionResult<ProductDto>>` | Because the method pauses, it can only promise its own result, so it returns a task to its caller (the framework), which awaits it the same way. |

### 9.3 The method step by step

1. A request arrives. The thread pool assigns **thread A**.
2. Thread A runs the method, calls `Send`, the handler runs, and EF Core sends the SQL over the
   network.
3. Nothing is left to compute. `await` returns thread A to the pool. **No thread works on this
   request now**; the operating system waits for network data. Thread A serves another request.
4. SQL Server answers. The operating system signals it and the pool assigns a free thread,
   possibly **thread B**, to continue right after the `await`.
5. Thread B stores the result in `product`, runs the `if`, returns `Ok(product)`; the response
   goes out.

One request may start on one thread and finish on another. That is normal.

### 9.4 Async is not multithreading

| | What it means | Example |
|---|---|---|
| Asynchronous | One job that holds no thread while it waits for I/O. | This action: one request, one query, zero threads during the wait. |
| Parallel / multithreaded | Several threads computing at the same time, to use more CPU cores. | Resizing 1,000 images on 8 cores. |

Nothing in the action runs in parallel; its steps still run strictly one after the other. Async
only makes the waiting cheap. The multithreading that exists is in the server: many requests are
handled at once by the pool's threads, and async lets a few threads be enough.

### 9.5 `ConfigureAwait(false)`

After an `await` the code continues on some thread. By default .NET tries to return to the
"context" it started in. That matters in desktop apps: after loading data, the code must be back
on the UI thread to update a text box.

`ConfigureAwait(false)` says "continue on any free thread". It avoids an unnecessary hop and
prevents a classic deadlock in older frameworks. ASP.NET Core has no such context, so in a
controller it changes nothing in practice; it is written because GeneralRules §6 requires it in
library code and the analyzer (CA2007) enforces it across the solution.

### 9.6 `CancellationToken`

The customer leaves before the food is ready, so the waiter tells the kitchen to stop cooking.
When the browser closes the connection, the framework cancels the token; it travels through
`Send` down to EF Core and the SQL query is aborted. That is why the token is passed along at
every level.

### 9.7 Rules to memorise

- **Await all the way:** a method that calls something async awaits it and becomes `async Task`
  itself, up to the controller.
- **Never `.Result` or `.Wait()`:** that is the waiter standing in the kitchen after all. It
  blocks the thread and can deadlock.
- **Never `async void`:** nobody holds the task, so exceptions are lost (GeneralRules T-06).
- **`Async` suffix** on methods that return a task, so callers see that they must await.
- **Async is for waiting (I/O), not for heavy computing.** It does not make a calculation faster.
- **Passing a task on:** `GetProductByIdHandler.Handle` has no `async` and no `await`; it returns
  the task it got from `IProductQueries`. Allowed when a method does nothing after the call.

### 9.8 Vocabulary

| Term | Meaning here |
|---|---|
| Thread | A worker that executes code; expensive, so there are few. |
| Thread pool | The shared set of threads that ASP.NET Core uses to serve requests. |
| I/O | Work done outside the process: database, network, disk. Mostly waiting. |
| Task | Object representing an operation that completes later, with or without a result. |
| Blocking | A thread waits and does nothing else (what async avoids). |
| Continuation | The part of a method after an `await`, run when the task completes. |
| Synchronization context | The "place" code must return to after an await (UI thread); absent in ASP.NET Core. |

---

## 10. Concurrency: many requests, one database (Phase 3)

**Question:** Is there multithreading in the API? What happens when two clients, or a hundred,
change the same row at the same time? Does the DI scope prevent that?

**Short answer:** inside one request nothing runs in parallel, but the server handles many
requests at once on different threads. The scope only gives each request its own `DbContext`;
it does not stop two requests from changing the same row. That protection must live in the
database: `rowversion`, unique indexes and transactions.

### 10.1 Two levels

| Level | Multithreaded? | What happens |
|---|---|---|
| Inside one request | No | Steps run one after the other; during the database wait no thread works on it (section 9). |
| The server as a whole | Yes | Many requests are in progress at once on thread-pool threads. ASP.NET Core does this; no code of ours. |

Async adds no parallelism. It stops threads from being wasted on waiting: with 8 threads and
200 simultaneous requests of 50 ms each, blocking code serves 8 at a time while 192 queue;
async code starts all 200 almost at once because each thread is busy for well under a
millisecond per request.

| Word | Meaning |
|---|---|
| Asynchronous | Do not hold a thread while waiting. |
| Concurrent | Several things in progress at the same time (200 requests on 8 threads). |
| Parallel | Several things executing at the same instant on different cores. |

Mercato is asynchronous inside each request and concurrent across requests. The hard problems
come from the concurrency, not from async.

### 10.2 What the scope does and does not do

A `DbContext` is not thread-safe, so it is registered as scoped: every request gets its own and
parallel requests never share one. Each request therefore loads **its own copy** of a row and
can change that copy freely. The database is the only thing the requests share.

### 10.3 The lost update

Ana and Bob both want the last mouse:

```
Time   Ana's request (own DbContext)        Bob's request (own DbContext)        Database row
1      reads: available = 1                                                      1
2                                           reads: available = 1                 1
3      holds 1 → saves                                                           0
4                                           holds 1 → saves                      0   ← 2 holds on 1 unit
```

Both passed the check because both read before either saved.

### 10.4 Optimistic concurrency with `rowversion`

`InventoryItem` has a `rowversion` column (TR-43). SQL Server changes it on every update of the
row, and EF Core adds it to every save:

```sql
UPDATE inventory.InventoryItems
SET    ...
WHERE  Id = @id AND RowVersion = @versionIRead   -- only if nobody changed it since I read it
```

Ana's save matches and updates 1 row. Bob's save matches 0 rows, so EF Core throws
`DbUpdateConcurrencyException`; the handler reloads, runs the domain check again, sees 0
available and Bob gets "out of stock" (FR-IN-04).

*Optimistic* = assume conflicts are rare, read without locking, detect the conflict when saving.
*Pessimistic* = lock the row when reading so the second request waits; safe, but slower and it
can deadlock. Mercato does not use it.

### 10.5 A hundred clients on five units

Round 1: all 100 read "5 available", one save wins, 99 retry. Round 2: 99 read "4", one wins.
This continues until the stock is 0; everyone who reloads after that is refused by the domain
rule. Exactly 5 customers get a unit. The cost is wasted work in retries, which is acceptable
for a normal shop. Stronger options for a flash sale:

| Technique | Idea |
|---|---|
| Atomic update | Check and change in one statement: `UPDATE ... SET Reserved = Reserved + 1 WHERE Id = @id AND OnHand - Reserved >= 1` (TR-43). No read-then-write gap. |
| Queue | Requests for one product are processed one by one (Kafka partition per product, Phase 8). |
| Distributed lock | Redis lock per product (Phase 10). |

### 10.6 Transactions

A transaction is a group of changes treated as one unit: all are saved, or none. Checkout
inserts the order, marks the cart checked out and converts the stock holds; if the last step
fails, the first two are rolled back.

```sql
BEGIN TRANSACTION;
    INSERT INTO ordering.Orders ...;
    UPDATE ordering.Carts ...;
    UPDATE inventory.InventoryItems ...;
COMMIT;      -- on an error: ROLLBACK, nothing is saved
```

It also gives isolation (others do not see half-finished changes) and durability (committed
changes survive a crash). One `SaveChangesAsync` wraps all pending changes in a transaction
automatically, which is why a handler changes several aggregates and saves once at the end.

### 10.7 Which protection where

| Situation | Protection |
|---|---|
| Stock (`InventoryItem`) | `rowversion`: the second writer fails and retries. |
| Two active carts for one customer (double click) | Filtered unique index: the second insert is rejected. |
| Same SKU twice for one vendor | Unique index. |
| Two payments for one order | Unique index (ADR-021). |
| Two admins edit the same vendor name | None: the last save wins; no money or stock is lost. |

**Rule:** a check in C# ("is stock available?") is never enough under concurrency, because
another request can change the data between the read and the save. Any rule that must hold when
two requests race needs a guard in the database itself.

Other places where things run at the same time: the Worker's background services (outbox
publisher, hold-expiry job, Kafka consumers; Phase 8) and two Worker replicas, where a Redis
lock makes a job run once (TR-35, Phase 13).

---

## 11. Reading an EF Core configuration: schema, Property, Navigation, HasIndex (Phase 3)

**Question:** What is `catalog` in `catalog.Products`? What is the difference between
`builder.Property`, `builder.Navigation` and `builder.HasIndex`? Why does `CustomerId` have an
index but no foreign key, and what does `UsePropertyAccessMode(PropertyAccessMode.Field)` do?

### 11.1 Schema

`catalog` is a **schema**: a named folder inside the database that groups tables.

```
Server  →  Database (mercato)  →  Schema (catalog)  →  Table (Products)  →  Columns and rows
```

Without a schema SQL Server uses the default, `dbo`. Mercato has one schema per module (TR-41):
`catalog`, `inventory`, `ordering`, `payments`, `shipping`, `notifications`. It shows which
module owns a table, and extracting a module later is a schema move. Naming trap: in the SQL
standard "catalog" can mean the database itself; here it is only the name of one schema.

### 11.2 Property vs Navigation vs HasIndex

The question to ask: what does the lambda point at?

| Method | Points at | Configures |
|---|---|---|
| `builder.Property(...)` | A simple value: `string`, `Guid`, `int`, `bool`, `decimal`, enum | One column: `NOT NULL`, length, type, conversion. |
| `builder.Navigation(...)` | Another object or a collection of objects | The link to those objects. Only fine-tunes a link defined by `HasMany` / `HasOne` / `OwnsOne`. |
| `builder.HasIndex(...)` | One or more columns | An index on the table; nothing changes in the C# class. |

```csharp
builder.Property(order => order.CustomerId).IsRequired();        // the CustomerId column is NOT NULL
builder.HasIndex(order => order.CustomerId);                     // an index on that column
builder.Navigation(order => order.ShippingAddress).IsRequired(); // the address object must exist
builder.Navigation(order => order.VendorOrders)                  // how EF fills the child list
    .UsePropertyAccessMode(PropertyAccessMode.Field);
```

`ShippingAddress` is stored as columns of `Orders`, but to EF Core it is still a navigation
because it is an object, not a single value.

### 11.3 An id without a foreign key, plus a hand-written index

| | `Products.VendorId` | `Orders.CustomerId` |
|---|---|---|
| Module | Same (Catalog → Catalog) | Different (Ordering → Identity) |
| Foreign key | Yes | No |
| Database checks that the id exists | Yes | No |

`CustomerId` is just a GUID; the database would accept any value. Correctness comes from the
code: the id is taken from the logged-in user (Phase 4). The foreign key is left out on purpose
(TR-12): it would tie two modules together in the database and block moving one of them out.

The index serves the "my orders" query (FR-OR-04): with 1,000,000 orders and 12 for Ana,
`WHERE CustomerId = @id` reads 12 rows instead of 1,000,000. It is written by hand because EF
Core creates an index automatically only for foreign-key columns, and this is not one.

### 11.4 `UsePropertyAccessMode(PropertyAccessMode.Field)`

```csharp
// Order.cs
private readonly List<VendorOrder> vendorOrders = [];                                         // the real list
public IReadOnlyCollection<VendorOrder> VendorOrders => vendorOrders.AsReadOnly();            // read-only view
```

The property is read-only so that only `Order.Place(...)` can create vendor orders and keep the
total correct; `order.VendorOrders.Add(...)` does not compile. But EF Core must put the loaded
rows somewhere when it reads an order. The setting tells it to skip the property and fill the
private field behind it, found by naming convention (`VendorOrders` → `vendorOrders`).

```
Your code:   order.VendorOrders   → can only read            (rules stay protected)
EF Core:     order.vendorOrders   → fills it when loading    (data still gets in)
```

The same line exists for `cart.Items`, `inventoryItem.Holds` and `vendorOrder.Items`.

---

## 12. Repositories in practice, and why reads use query ports instead (Phase 3)

**Question:** What is a repository, why do we need it, and is it similar to a DTO? Does
`categoryRepository.Add(category)` touch SQL? Why do products use `IProductQueries` and not a
repository?

**Short answer:** a DTO is **data**, a repository is a **service**. The repository stores and
loads aggregates so that the handler does not know about the database; it does not avoid the
database. `Add` only records a pending change in memory; the SQL runs at `SaveChangesAsync`.
Every **write** goes through a repository, every **read** through a query port; a module gets
whichever its use cases need. Section 7 has the first, theoretical version of this topic.

### 12.1 DTO vs repository

| | DTO | Repository |
|---|---|---|
| What it is | A plain data shape with no behaviour | An object that loads and stores aggregates |
| Its job | Carry data out of (or into) the application | Hide the database from the use case |
| Example | `ProductDto` | `ICategoryRepository` |
| Used on | Mostly the read side, and at the API boundary | The write side |

### 12.2 What a repository is and why

A repository makes the database look like an in-memory collection of one kind of aggregate.

**Library desk:** you ask the librarian for a book by its number and hand books back at the
desk. You never walk into the storage rooms; if the library reorganises its shelves, nothing
changes for you.

Why:

1. **Application must not depend on the database.** The interface is the socket, the EF Core
   class in Infrastructure is the plug (section 8.6).
2. **Handlers read like the business:** `categoryRepository.Add(category)`, no EF details.
3. **Loading rules live in one place:** "a cart is always loaded with its items" is written once.
4. **Testing:** a test gives the handler a fake repository (Phase 11).

### 12.3 `Add` does not run SQL

```
categoryRepository.Add(category);            → EF Core notes: "this category is new"     (memory only)
await unitOfWork.SaveChangesAsync(...);      → INSERT INTO catalog.Categories ...        (SQL runs here)
```

A breakpoint after `Add` shows no row in SSMS yet. In the end the data does reach SQL Server
through the repository, and that is intended: the point is not "no SQL" but that the SQL
knowledge sits in one layer.

| | Knows |
|---|---|
| `CreateCategoryHandler` (Application) | "There is something that stores categories." Nothing about EF Core, tables or SQL Server. |
| `CategoryRepository` (Infrastructure) | Everything: `DbContext`, the `Categories` set, the `catalog.Categories` table. |

Swap SQL Server for PostgreSQL, or for a fake list in a test, and the handler does not change.

### 12.4 The two write patterns

Create (step 3, `CreateCategoryHandler`):

```csharp
Category category = Category.Create(request.Name);   // the domain creates and checks its rules
categoryRepository.Add(category);                    // the repository stores (in memory)
await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);   // written here (ADR-029)
```

Change something that exists: **load, change, save**.

```csharp
// Load the whole aggregate through the repository.
Product? product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false);

// Change it through its own domain method, which checks the rules.
product.ChangePrice(newPrice);

// Save. EF Core noticed the change by itself; no "Update" call is needed.
await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
```

Rules in Mercato:

- **One repository per aggregate root** (TR-13): `ICartRepository` exists, `ICartItemRepository`
  does not.
- **It returns the whole aggregate**, with its children, ready for the domain rules.
- **Only the methods a handler really calls** (K-04): `ICategoryRepository` starts with `Add`.
- **It never saves.** Saving is the unit of work's job, so several repositories take part in one
  transaction (checkout touches cart, order and stock).

### 12.5 Why reads use a query port

| | Repository (writes) | Queries (reads) |
|---|---|---|
| Returns | The full aggregate (`Product`) with its rules and methods | A DTO with just the columns to show |
| EF Core tracks it for changes | Yes, so a later save picks up the changes | No, nothing will be saved |
| Used when | Something is about to change | Something is only displayed |

Loading a tracked `Product` aggregate only to copy it into a DTO would be work for nothing; the
query fills the DTO straight from SQL (ADR-028). Products have only `IProductQueries` so far
because they have only been read; categories have only a repository because their one use case
is a write. Later both exist side by side:

```
Catalog/Products/
├─ IProductQueries       → GetByIdAsync, ListAsync     returns ProductDto      (reads)
└─ IProductRepository    → GetByIdAsync, Add           returns Product         (writes)
```

```
Write side:  command → handler → repository  → aggregate (rules) → save
Read side:   query   → handler → query port  → DTO straight from SQL
```

This split of reads and writes is the CQRS of TR-20.

### 12.6 Vocabulary

| Term | Meaning here |
|---|---|
| Repository | Port and adapter that load and store whole aggregates of one root type (write side). |
| Query port | Read interface per module area (`IProductQueries`), implemented with EF projections. |
| Change tracker | EF Core's in-memory list of loaded and new objects and what changed in them. |
| Unit of work | Writes all tracked changes in one transaction (`IUnitOfWork.SaveChangesAsync`). |
| CQRS | Commands (writes) and queries (reads) are separate messages with separate paths. |

---

## 13. OpenAPI, Scalar and the ways to call the API (Phase 3)

**Question:** What are OpenAPI and Scalar, why are they needed, and where is `v1.json`? How is
the API called while developing (`.http` file, Postman, browser), and why did a breakpoint
cause a `TaskCanceledException`?

**Short answer:** OpenAPI is a standard JSON **description** of an HTTP API; ASP.NET Core
generates it from the controllers at runtime. Scalar is a **web page** that displays that
description and can send requests. Neither is a file in the repository.

### 13.1 OpenAPI: the contract

OpenAPI is a specification for a document (not a tool, not a library) that answers:

- which addresses exist (`/api/v1/categories`, `/api/v1/products/{productId}`);
- which verbs each accepts (GET, POST);
- what goes in (a body with a `name` string; a `productId` that is a GUID);
- what comes out (200 with a `ProductDto`, 404, 400 with field errors).

"Swagger" is the older name for the same thing.

**Menu:** the OpenAPI document is the restaurant's menu in a format every delivery app can read.
It is not the food and not the kitchen; it says what can be ordered and what you get.

Who reads it:

- **The Angular app (Phase 5):** client code is written or generated from it (TR-52).
- **Tools:** Postman can import it; gateways, test tools and code generators read it.
- **Yourself:** an endpoint that looks wrong in the document is wrong for clients too.

### 13.2 Where `v1.json` is

There is no file on disk. The document is built in memory each time it is requested.

```csharp
builder.Services.AddOpenApi();   // registers the generator
app.MapOpenApi();                // adds the address /openapi/v1.json (Development only)
```

On a request to `/openapi/v1.json` the generator reads the controllers, their routes,
parameters, return types and `[ProducesResponseType]` attributes, builds the JSON and returns
it. So `/openapi/v1.json` is an endpoint like any other, whose answer describes the other
endpoints. Stop the API and it stops answering; add an action, restart, and it is in the
document. `v1` is the document name; API versioning ties it to the `v1` in the routes.

### 13.3 Scalar: the page

```
Controllers ──generates──▶ OpenAPI document (JSON) ──displayed by──▶ Scalar page (HTML)
                            /openapi/v1.json                         /scalar
```

```csharp
app.MapScalarApiReference();     // package Scalar.AspNetCore; page at /scalar (Development only)
```

Scalar fetches the document from the running API and draws a browsable site: endpoints, their
inputs, possible responses and a button to send a request. Swagger UI is another viewer for the
same document. The page is convenience, not necessity; what it adds over Postman:

- **Always up to date:** generated from the code, nothing to maintain by hand.
- **Zero setup for a visitor:** one URL shows and tries the whole API (useful for a portfolio).
- **Shows the contract:** required fields, types and every declared response before sending.

It shows only what the code declares: a response appears when the action has a
`[ProducesResponseType]` for it. Both the document and the page are off in production, so the
API does not advertise its internals.

### 13.4 Launch profiles

`Properties/launchSettings.json` has one block of settings per profile (`http`, `https`), and
only the profile selected next to the Start button is used. `"launchBrowser": true` with
`"launchUrl": "scalar"` opens the page on F5, but only when set in the **selected** profile.
`dotnet run` in a terminal never opens a browser.

### 13.5 Ways to call the API while developing

| Tool | Good for | Note |
|---|---|---|
| Browser address bar | GET requests | Cannot send POST / PUT / DELETE. |
| `Mercato.Api.http` in Visual Studio | Requests kept in the repo next to the code | Short timeout (see 13.6). |
| Postman | Any request, saved in collections | Waits indefinitely by default. |
| Scalar page (`/scalar`) | Trying endpoints with their contract in view | Always in sync with the code. |

A `.http` file:

```
@Mercato.Api_HostAddress = http://localhost:5296      ← variable: address of the running API

### Create a category: expect 201 and a GUID          ← "###" starts a request; the rest is a comment
POST {{Mercato.Api_HostAddress}}/api/v1/categories    ← verb + URL; {{...}} inserts the variable
Content-Type: application/json                        ← header
                                                      ← empty line between headers and body
{ "name": "Garden" }                                  ← body
```

The API must be running; the tool only sends requests to it. A 404 on `/api/v1/products`
(without an id) means "no action for this address", not "product not found": only
`GET api/v1/products/{productId:guid}` exists until the list endpoint is built.

### 13.6 Breakpoints and `TaskCanceledException`

Stopping at a breakpoint pauses the API, so no answer goes back. The `.http` client gives up
after about 20 seconds and closes the connection; ASP.NET Core then cancels the request's
`CancellationToken`, and the next awaited call (for example `SaveChangesAsync`) throws
`TaskCanceledException`. Nothing is wrong with the code and nothing was saved.

- Raise the request timeout of the `.http` client in the Visual Studio options, or use Postman
  or the browser, which wait longer.
- Use a **tracepoint** (breakpoint → Actions, "Continue code execution") to print a value
  without pausing.
- When an exception appears after sitting on a breakpoint, first run the same request without
  the breakpoint: timeouts, cancelled tokens and expired locks are side effects of pausing.

### 13.7 Vocabulary

| Term | Meaning here |
|---|---|
| OpenAPI | Standard format for describing an HTTP API (formerly Swagger). |
| OpenAPI document | The JSON description of this API, served at `/openapi/v1.json`. |
| Scalar / Swagger UI | Web pages that display an OpenAPI document and send test requests. |
| Launch profile | A named set of start-up settings in `launchSettings.json` (URLs, environment, browser). |
| Tracepoint | A breakpoint that logs a message and continues instead of pausing. |

---

## 14. API versioning: what, why and how it is used later (Phase 3)

**Question:** What is API versioning, why do we need it, and how will it be used in the future?

**Short answer:** an API is a promise to its clients. Versioning lets the promise change without
breaking the clients that rely on the old one: the change is published as a new version and
both run side by side until the old clients have moved. Most changes need no new version; only
**breaking** changes do.

### 14.1 Why: you do not control when clients update

Inside one program a rename is safe: the compiler shows every place that breaks. The callers of
an API are separate programs, updated on their own schedule:

- the Angular app cached in a customer's browser from last week;
- a mobile app not updated for six months;
- from Phase 8, the Payments and Shipping services, deployed separately from the API;
- external parties, such as a vendor's own system.

Example. `GET /api/v1/products/{id}` returns `"price": 25.00`. Later the price should be an
object (`"price": { "amount": 25.00, "currency": "EUR", "discountedAmount": 19.99 }`). Every
existing client reads `price` as a number and breaks the moment that is deployed. With
versioning the old shape stays at `/api/v1/...`, the new one appears at `/api/v2/...`, and each
client switches when it is ready.

### 14.2 What needs a new version

| Change | New version? |
|---|---|
| Add a new endpoint | No |
| Add an optional field to a request | No |
| Add a field to a response | No (clients ignore what they do not know) |
| Remove or rename a field | **Yes** |
| Change a field's type or meaning | **Yes** |
| Make an optional input required | **Yes** |
| Change the URL or the status codes of an endpoint | **Yes** |

Add freely within v1; only a breaking change creates v2. A well-run API has few versions.

### 14.3 Where the version can travel

| Style | Example | Trade-off |
|---|---|---|
| URL segment (Mercato, TR-23) | `/api/v1/products` | Visible, easy to route in a gateway and to try in a browser; the URL of a resource changes between versions. |
| Query string | `/api/products?api-version=1.0` | URL path stays stable; easy to forget. |
| Header | `X-Api-Version: 1.0` | Clean URLs; invisible, harder to test by hand. |
| Media type | `Accept: application/json;v=1.0` | Closest to REST theory; least convenient. |

### 14.4 What is set up in Mercato

Package `Asp.Versioning.OpenApi` (brings `Asp.Versioning.Mvc` and its API explorer).

```csharp
builder.Services
    .AddApiVersioning(options =>
    {
        options.ApiVersionReader = new UrlSegmentApiVersionReader(); // version from the URL; default is 1.0
        options.ReportApiVersions = true;                            // header api-supported-versions
    })
    .AddMvc()                                                        // controllers
    .AddApiExplorer(options =>
    {
        options.GroupNameFormat = "'v'VVV";                          // 1.0 → "v1" (document name)
        options.SubstituteApiVersionInUrl = true;                    // show /api/v1/... in the document
    })
    .AddOpenApi();                                                   // one OpenAPI document per version

app.MapOpenApi().WithDocumentPerVersion();                           // /openapi/v1.json, later v2.json
```

```csharp
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/products")]
public sealed class ProductsController : ControllerBase
```

| Piece | Purpose |
|---|---|
| `[ApiVersion("1.0")]` | Declares which version the controller belongs to. |
| `v{version:apiVersion}` in the route | The version comes from the URL instead of being typed-in text. |
| `ReportApiVersions` | Responses carry `api-supported-versions: 1.0`. |
| Document per version | `/openapi/v1.json` describes exactly v1. |

Every new controller gets the same two lines: `[ApiVersion("1.0")]` and the versioned route.
The default version already is 1.0, so setting `DefaultApiVersion` to it is redundant.

### 14.5 How it is used later

**A v2 of one endpoint:** a second controller for the same resource; v1 stays untouched. Both
can send the same MediatR query and only shape the result differently, so no business logic is
duplicated.

```csharp
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/products")]
public sealed class ProductsV2Controller : ControllerBase
{
    // Returns ProductV2Dto, with the price as an object.
}
```

**Retiring v1:** `[ApiVersion("1.0", Deprecated = true)]` adds the header
`api-deprecated-versions: 1.0`; once nobody calls v1, the controller is deleted.

**In the plan:** the Angular client is built against `/openapi/v1.json` (Phase 5); the gateway
routes by URL (Phase 9); events follow the same idea with `V1/` and `V2/` namespaces in
`Mercato.Contracts`, where a breaking change adds a version and never edits a published
contract (TR-34); the public deployment makes the contract matter for real (Phase 14).

### 14.6 Interview points

- "A breaking change is anything an existing client could trip over: removed or renamed fields,
  changed types or meaning, new required inputs. Additive changes are not breaking."
- "We version in the URL because it is explicit and gateway-friendly; header or query-string
  versioning keeps URLs stable at the cost of visibility."
- "Old and new versions share the application layer; only the HTTP contract (controller and
  DTO) is duplicated."
- "Deprecation is announced through response headers and the OpenAPI document before a version
  is removed."
- Honest note for Mercato: with one client under our control a v2 may never be needed; it is set
  up because it costs two attributes per controller from the start and a rewrite of every
  controller when added late.

### 14.7 Vocabulary

| Term | Meaning here |
|---|---|
| Contract | What an endpoint accepts and returns; what clients are written against. |
| Breaking change | A change that can make an existing client fail. |
| Additive change | A change existing clients do not notice (new endpoint, new response field). |
| Deprecation | Announcing that a version will be removed while it still works. |
| API explorer | The ASP.NET Core metadata about endpoints that the OpenAPI generator reads. |

---

## 15. Logging: ILogger, Serilog and who writes the log lines (Phase 3)

**Question:** After adding Serilog, is that all the logging there is? Don't we have to write
`logger.Error(...)` ourselves? How does Serilog know what the user does? And how is the console
output of one request read?

**Short answer:** Serilog knows nothing about the application. It is the delivery system: it
takes log lines that some code wrote and sends them to the configured outputs. The lines come
from two sources: the framework (automatically) and our own `logger.Log...` calls (by hand).

### 15.1 Abstraction and engine

`ILogger<T>` is the abstraction every class asks for; Serilog is the engine behind it, set up
once in `Program.cs`. Replacing the logging library touches no business code (socket and plug,
section 8.6).

```csharp
builder.Services.AddSerilog((services, loggerConfiguration) => loggerConfiguration
    .ReadFrom.Configuration(builder.Configuration)   // sinks and levels come from appsettings
    .ReadFrom.Services(services));

app.UseSerilogRequestLogging();                      // one summary line per HTTP request
```

Where logs go (**sinks**) and how much is logged (**levels**) is configuration, not code
(GeneralRules §8): the `Serilog` section of `appsettings.json`, with `Override` to quieten the
framework (`Microsoft.AspNetCore`, `Microsoft.EntityFrameworkCore` at Warning). In Development
`Mercato` is at Debug and `Microsoft.EntityFrameworkCore.Database.Command` at Information, so
every SQL statement is visible.

### 15.2 Structured logging

A log line is a message template plus named values, not just text.

```csharp
logger.LogInformation("Order {OrderId} placed for {Total}", orderId, total);   // right: named placeholders
logger.LogInformation($"Order {orderId} placed for {total}");                  // wrong: values baked into text
```

With the first form a log tool answers "everything where `OrderId` = 1001"; with the second only
text search is possible. The methods are `LogDebug`, `LogInformation`, `LogWarning`, `LogError`,
`LogCritical` (`logger.Error` / `logger.Warn` are the spellings of other libraries).

### 15.3 The two sources of log lines

| Line | Written by |
|---|---|
| `HTTP POST ... responded 201 in 422 ms` | Request-logging middleware (framework side) |
| `Executed DbCommand ... INSERT INTO ...` | EF Core |
| `Now listening on: ...` | ASP.NET Core host |
| MediatR licence warning | MediatR |
| `Unhandled exception while processing ...` | Our `GlobalExceptionHandler` |
| `Category {CategoryId} created ...` | A handler of ours, by hand |

Framework lines describe the technical side (URL, status, SQL). Only our own calls can say what
something meant for the business.

### 15.4 Where our log calls go

| Place | What it logs |
|---|---|
| `GlobalExceptionHandler` | Every failure, once, with the exception object (EXC-09, EXC-12). |
| MediatR logging behaviour | Every use case: name, start, duration; written once for all handlers (TR-21). |
| Individual handlers | Business events someone will ask about later: order placed, payment declined. |

```csharp
private readonly ILogger<CreateCategoryHandler> logger;   // injected like any other dependency

logger.LogInformation("Category {CategoryId} created", category.Id);   // identifier only
```

Because of the first two rows most handlers need no logging code at all.

What not to log: every line of code (a log is not a debugger); anything in tight loops at
Information; passwords, tokens, card numbers, personal data (log the id, not the content);
and no `try { } catch { log }` in handlers, because exceptions travel to the global handler.

| Level | Use for |
|---|---|
| Debug | Developer interest: handler entry/exit, timings. |
| Information | Business events. Production default. |
| Warning | Unexpected but handled: validation failure, business rule violation, retry. |
| Error | The operation failed, the process is healthy. |
| Critical | The process cannot continue. |

**Identifiers, not payloads** (GeneralRules §8). The first version of this line also logged the
category name; it was removed because the name is payload.

| Kind of data | Examples | In logs? |
|---|---|---|
| Secrets | Passwords, tokens, API keys, card numbers | Never |
| Personal data | Customer name, e-mail, address, phone, IP address | Never; log the `UserId` |
| Business reference data | Category name, product name, SKU | Not sensitive, but still left out |

Why ids only, even for harmless data: one simple habit cannot go wrong, while "names are fine
when not personal" fails the day someone logs `customer.Name` by reflex; free text is user input
(log injection, unlimited length) and can contain personal data anyway ("Gifts for Anna
Müller"); logs have weaker access control and longer retention than the database, and under
GDPR personal data in logs must be found and deleted on request. Whoever needs the name looks
it up by id in the database.

**Behaviour order is behaviour.** `AddOpenBehavior` calls run in the order they are added:
`LoggingBehaviour` first (outer), `ValidationBehaviour` second (inner). Registered the other way
round, a validation failure threw before the logging behaviour ran, so "Handling ..." was
missing from the log for invalid requests; reading the log is how that was found. A failed use
case shows "Handling" but no "Handled" line.

**CA1873** ("evaluation of this argument may be expensive if logging is disabled"): log
arguments are computed even when the level is off. For expensive arguments guard the call with
`logger.IsEnabled(level)` or use source-generated `LoggerMessage` methods; for cheap values the
guard is noise, so the rule is switched off in `.editorconfig` with a justification, like CA1848.

### 15.5 Reading the output of one request

```
[00:46:58 INF] HTTP POST /api/v1/categories responded 307 in 0.6372 ms
[00:46:58 WRN] You do not have a valid license key for the Lucky Penny software MediatR. ...
[00:46:59 INF] Executed DbCommand (42ms) [Parameters=[@p0='?' (DbType = Guid), ...], CommandType='Text', CommandTimeout='30']
INSERT INTO [catalog].[Categories] ([Id], [IsActive], [Name])
VALUES (@p0, @p1, @p2);
[00:46:59 INF] HTTP POST /api/v1/categories responded 201 in 422.3811 ms
```

1. **307:** the request went to the `http://` address; `UseHttpsRedirection()` answered "use
   HTTPS" and the client sent it again. One click, two request lines. 307 keeps the method and
   body, so the POST stays a POST (301/302 may be turned into a GET by clients).
2. **Licence warning:** once, the first time MediatR is used; allowed for development.
3. **INSERT:** appears at `SaveChangesAsync`, not at `repository.Add` (section 12.3). Values are
   **parameters** (`@p0`...), which is what prevents SQL injection, and are shown as `'?'` so
   that data does not leak into logs.
4. **201 in 422 ms:** slow only as the first request after start-up (EF Core builds its model
   and opens the first connection); later requests take a few milliseconds.

### 15.6 Interview points

- "Classes depend on `ILogger<T>`; the provider is configured once at the composition root."
- "Structured logging: message templates with named properties, so logs are filtered by
  `OrderId` or `UserId` rather than searched as text."
- "Two layers: infrastructure logging comes from the framework and cross-cutting components;
  business logging is a few deliberate Information-level events per use case."
- "Levels are a contract; production runs at Information and above."
- "We log identifiers, never secrets or personal data."

---

## 16. Middleware and the correlation ID (Phase 3)

**Question:** What is a middleware, how is one written, and what is a correlation ID for?

**Short answer:** a middleware is a component every HTTP request passes through, on the way in
and again on the way out. A correlation ID is one id per request attached to every log line of
that request, so the lines can be found among thousands and followed across services.

### 16.1 The pipeline

**Airport checkpoints:** every passenger walks through the same stations in the same order
(check-in, security, passport control, gate). Each station can act, pass the passenger on or
turn them back; on the way back the stations are passed in reverse.

```
Request  ──▶ [CorrelationId] ──▶ [RequestLogging] ──▶ [ExceptionHandler] ──▶ [HttpsRedirection] ──▶ Controller
Response ◀── [CorrelationId] ◀── [RequestLogging] ◀── [ExceptionHandler] ◀── [HttpsRedirection] ◀──
```

**Order matters:** a middleware wraps everything registered after it and sees nothing of what is
registered before it. That decides the order in `Program.cs`:

| Order | Middleware | Why there |
|---|---|---|
| 1 | `CorrelationIdMiddleware` | Every later log line, including the summary line, carries the id. |
| 2 | `UseSerilogRequestLogging()` | Outside the exception handler, so it sees the final status code. |
| 3 | `UseExceptionHandler()` | Wraps everything below; exceptions end up in `GlobalExceptionHandler`. |
| 4 | `UseHttpsRedirection()`, `MapControllers()` | The actual work. |

A middleware can also **short-circuit**: answer by itself and not call `next` (the 307 redirect
does that).

### 16.2 The shape of a middleware

```csharp
internal sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate next;     // the rest of the pipeline

    public async Task InvokeAsync(HttpContext httpContext)
    {
        // ...code here runs on the way in...
        await next(httpContext).ConfigureAwait(false);
        // ...code here runs on the way out...
    }
}

app.UseMiddleware<CorrelationIdMiddleware>();  // registration: position = order
```

A constructor taking `RequestDelegate next`, a public `InvokeAsync(HttpContext)`. The class is
created once for the application, so it holds no per-request state in fields.

### 16.3 The correlation ID

Without it the lines of one request belong together only by being next to each other; with 50
requests at once they interleave.

1. On the way in: take the `X-Correlation-ID` header if the caller sent a usable one, otherwise
   generate a GUID.
2. Write it to the response header, so the caller can quote it when reporting a problem.
3. `logger.BeginScope(...)` attaches it as the property `CorrelationId` to everything logged
   while the request runs, by any class. No class adds it to its own log calls.
4. The console `outputTemplate` in `appsettings.json` prints `{CorrelationId}`; Serilog picks the
   scope up through `"Enrich": [ "FromLogContext" ]`.

```
[14:20:01 INF] 3f2a9c1e-... Executed DbCommand (4ms) ... INSERT INTO [catalog].[Categories] ...
[14:20:01 INF] 3f2a9c1e-... HTTP POST /api/v1/categories responded 201 in 12.4 ms
```

The incoming header is **untrusted input**: its length is capped before it reaches the logs
(log injection). Start-up lines carry no id because they belong to no request.

ASP.NET Core also creates a trace id per request (the `traceId` in ProblemDetails responses);
OpenTelemetry builds on that for distributed tracing (Phase 10). The custom header is the
classic approach and the id that is passed on to other services (Phases 8-9).

### 16.4 Two pipelines, not one

| | HTTP middleware | MediatR pipeline behaviour |
|---|---|---|
| Wraps | Every HTTP request | Every command and query |
| Knows about | URLs, headers, status codes | The message and its result; nothing about HTTP |
| Lives in | `Mercato.Api` | `Mercato.Application` |
| Examples | Correlation id, request logging, exception handling, authentication | Validation, use-case logging |
| Also runs for | – | Messages sent by the Worker (Phase 8), where there is no HTTP |

Rule of thumb: HTTP concerns in middleware, use-case concerns in behaviours (TR-21, TR-22).

### 16.5 Interview points

- "Middleware is a pipeline around every request; each component wraps everything registered
  after it, so order is a design decision."
- "A correlation ID ties together the logs of one request and is propagated in a header to
  follow it across services."
- "The header is untrusted input and is validated before being logged."
- "It is attached with a logging scope, so it is a cross-cutting concern solved in one place."
- "Cross-cutting concerns have two homes: HTTP middleware for transport concerns, mediator
  behaviours for use-case concerns that must also apply outside HTTP."

### 16.6 Vocabulary

| Term | Meaning here |
|---|---|
| Middleware | Component in the HTTP pipeline with code before and after `next`. |
| Short-circuit | A middleware answers by itself and does not call `next`. |
| Correlation ID | One id per request, on every log line and in the response header. |
| Logging scope | `BeginScope`: properties attached to all log calls inside a block. |
| Sink | A destination for log events (console, file, Seq). |
| Enricher | Adds properties to every log event (`FromLogContext`). |
| Log injection | Forged log content smuggled in through unvalidated input. |

---

## 17. Error handling and validation: ProblemDetails, the global handler, FluentValidation (Phase 3)

**Question:** How does an error in the application become an HTTP response? Where is input
validated, and why is it validated twice?

**Short answer:** nobody catches exceptions along the way. They travel up to one class,
`GlobalExceptionHandler`, which picks the status code, logs once and answers with a standard
JSON error (ProblemDetails). Input is checked by a FluentValidation validator that a MediatR
behaviour runs before every handler; the domain checks again as the last line of defence.

### 17.1 The problem

Before step 4 an empty category name produced a 500 with a stack trace as plain text. Bad
twice: it leaks internals, and a client such as the Angular app cannot parse it.

### 17.2 ProblemDetails (RFC 9457)

One JSON shape for every error, so clients handle errors one way.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.6.1",
  "title": "An error occurred while processing your request.",
  "status": 500,
  "detail": "An unexpected error occurred.",
  "traceId": "00-84c1..."
}
```

For validation errors the same shape carries a message list per field:

```json
{
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "Name": [ "'Name' must not be empty." ] }
}
```

### 17.3 One global exception handler

```csharp
builder.Services.AddProblemDetails();                              // the standard error format
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();    // our mapping class
app.UseExceptionHandler();                                         // the middleware that calls it
```

`GlobalExceptionHandler` implements `IExceptionHandler` and maps by exception type
(ARCHITECTURE.md §9):

| Exception | Meaning | Status | Logged as |
|---|---|---|---|
| `ValidationException` (FluentValidation) | The client sent bad input | 400 + field errors | Warning |
| A "not found" domain exception | The thing asked for does not exist | 404 | Warning |
| Any other `MercatoException` | A valid request broke a business rule (out of stock, invalid transition) | 409 Conflict | Warning |
| Anything else | A bug or an infrastructure failure | 500, neutral text | Error, with the exception object |

Rules behind it:

- **Handlers and controllers do not catch** (EXC-12). A `catch` exists only where the exception
  is handled meaningfully; broad catches only at boundaries (EXC-05).
- **No internals to the client.** A domain message is written for users and is shown; anything
  else gets "An unexpected error occurred." The details go to the log, where they belong.
- **Log once**, in the handler, with the exception object (EXC-09).
- **4xx vs 5xx:** 4xx means the caller must change the request; 5xx means the server failed and
  the same request may work later. Monitoring alerts on 5xx, not on 4xx.

Status codes used so far:

| Code | Meaning | Where it comes from |
|---|---|---|
| 200 OK | Read succeeded | `Ok(dto)` |
| 201 Created | Created; `Location` header points at the new resource | `Created(...)` |
| 307 | Redirect to HTTPS, method kept | `UseHttpsRedirection()` |
| 400 Bad Request | Invalid input | Validation; malformed JSON (`[ApiController]`) |
| 404 Not Found | No such resource, or no such route | `NotFound()`; routing |
| 409 Conflict | Request valid, business rule says no | Domain exception |
| 500 | Bug or infrastructure failure | Everything unexpected |

### 17.4 Validation with FluentValidation

Three pieces:

```csharp
// 1. A validator per command: the input rules, readable as a list.
public sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryValidator()
    {
        RuleFor(command => command.Name)
            .NotEmpty()
            .MaximumLength(Category.NameMaxLength);   // the limit comes from the domain constant
    }
}
```

```csharp
// 2. A MediatR behaviour that runs before EVERY handler (TR-21).
public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
{
    // run all IValidator<TRequest>; collect the failures
    if (failures.Count > 0)
    {
        throw new ValidationException(failures);       // the handler never runs
    }

    return await next(cancellationToken).ConfigureAwait(false);   // next behaviour, or the handler
}
```

```csharp
// 3. Registration in AddApplication(): found by scanning, nothing to register per use case.
configuration.AddOpenBehavior(typeof(ValidationBehaviour<,>));
services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
```

```
Controller ──Send──▶ [ValidationBehaviour] ──valid──▶ Handler ──▶ ...
                            │
                         invalid ──▶ ValidationException ──▶ GlobalExceptionHandler ──▶ 400 + field errors
```

A new command needs only its own validator class; the behaviour and the 400 mapping exist once.
A message without a validator (a query, for example) passes straight through.

### 17.5 Why the same rule is checked twice

| Layer | Checks | Purpose | On failure |
|---|---|---|---|
| `[ApiController]` model binding | The JSON is well-formed, required properties are present | Reject what cannot even be read | Automatic 400 |
| Validator (Application) | Input rules: not empty, max length, ranges | A friendly message per field, all errors at once | 400 via `ValidationException` |
| Domain (`Category.Create`) | Invariants: an object is never in an invalid state | Last line of defence; the domain never trusts its callers | `ArgumentException` → 500 (a bug: the validator should have caught it) |
| Database | Constraints: `NOT NULL`, max length, unique indexes | Holds even under concurrency (section 10) | `DbUpdateException` |

**Input validation vs business rules:** "name must not be empty" can be checked from the request
alone, so it is validation (400). "Not enough stock" depends on the current state of the system,
so it is a business rule in the domain (409).

### 17.6 Interview points

- "Exceptions are not caught along the way; one global handler maps them to RFC 9457
  ProblemDetails, logs once and never leaks internals to the client."
- "Domain exceptions derive from one base type and represent business rule violations; they map
  to 404 or 409. Programming errors stay `ArgumentException` / `InvalidOperationException` and
  map to 500."
- "Validation is a cross-cutting concern: a pipeline behaviour runs FluentValidation validators
  before every handler, so handlers only see valid input."
- "Input validation gives the user all field errors at once; domain invariants guarantee
  correctness even if a caller skips validation; database constraints guarantee it under
  concurrency. They are layers, not duplicates."
- "4xx is the client's problem, 5xx is ours; alerts go on 5xx."

### 17.7 Vocabulary

| Term | Meaning here |
|---|---|
| ProblemDetails | Standard JSON body for HTTP API errors (RFC 9457). |
| `IExceptionHandler` | ASP.NET Core interface for a class that turns unhandled exceptions into responses. |
| Validator | `AbstractValidator<T>` class holding the input rules of one message. |
| Pipeline behaviour | MediatR component that wraps every handler (`IPipelineBehavior<,>`). |
| Invariant | A rule an object guarantees at all times, enforced inside the domain class. |
| Model binding | ASP.NET Core filling action parameters from route, query and body. |

---

## 18. Building use cases: lists, paging, checks against the database, updates and HTTP verbs (Phase 3)

**Question:** With the pipeline in place, how are the real use cases built? How does a list
endpoint work, where do checks that need the database go, how is an existing object changed,
which HTTP verb and status code fit which case, and how does one module ask another for data?

**Short answer:** every use case is one of two shapes. A **read** is query → handler → query
port → DTO. A **write** is command → validator → handler → repository → aggregate → save. Step 8
filled both shapes with the catalog and stock use cases.

### 18.1 What exists after step 8

| Endpoint | Use case | Shape |
|---|---|---|
| `GET /categories` | List active categories | Read, list |
| `POST /categories` | Create category | Write, create |
| `POST /vendors` | Create vendor | Write, create |
| `GET /products` | List with search, filter, paging | Read, paged list |
| `GET /products/{id}` | One product | Read, single |
| `POST /products` | Create product | Write, create with database checks |
| `PUT /products/{id}` | Update descriptive data | Write, load-change-save |
| `PUT /products/{id}/price` | Change price | Write, load-change-save |
| `POST /products/{id}/activate`, `/deactivate` | Show / hide | Write, action |
| `PUT /products/{id}/stock` | Set stock | Write, create-or-change, second module |

Files of one write slice, always in the same places:

```
Application/<Module>/<Area>/<UseCase>/   Command, Validator, Handler
Application/<Module>/<Area>/             I<X>Repository (write port), I<X>Queries (read port)
Infrastructure/Persistence/Repositories/ <X>Repository
Infrastructure/Persistence/Queries/      <X>Queries
Infrastructure/DependencyInjection.cs    one registration per port
Api/Controllers/                         <X>Controller action, <UseCase>Request
```

Handlers, validators and behaviours are found by assembly scanning; only ports are registered
by hand.

### 18.2 Lists and deferred execution

```csharp
return await dbContext.Categories
    .Where(category => category.IsActive)          // builds the query
    .OrderBy(category => category.Name)            // builds the query
    .Select(category => new CategoryDto(category.Id, category.Name))
    .ToListAsync(cancellationToken)                // sends ONE SQL statement
    .ConfigureAwait(false);
```

An `IQueryable` is a description of a query. `Where`, `OrderBy`, `Select`, `Skip`, `Take` only
extend the description; it runs when it is **materialised** (`ToListAsync`,
`FirstOrDefaultAsync`, `CountAsync`, `AnyAsync`). Filtering and sorting therefore happen in the
database. Calling `ToList()` early and filtering afterwards would load the whole table into
memory.

- A list returns **200 with `[]`** when empty; 404 is for a single resource that does not exist.
- Contracts return `IReadOnlyList<T>`, so callers cannot modify the result.
- `AnyAsync` becomes `EXISTS` and stops at the first match; `Count() > 0` counts every row.

### 18.3 Paging, search and filters

```
GET /api/v1/products?search=usb&categoryId=...&page=2&pageSize=20
```

```csharp
IQueryable<Product> query = dbContext.Products.Where(product => product.IsActive);

if (!string.IsNullOrWhiteSpace(search))
{
    query = query.Where(product => product.Name.Contains(search));     // LIKE '%search%', as a parameter
}

if (categoryId is not null)
{
    query = query.Where(product => product.CategoryId == categoryId);
}

int totalCount = await query.CountAsync(cancellationToken).ConfigureAwait(false);   // statement 1

List<ProductListItemDto> items = await query
    .OrderBy(product => product.Name).ThenBy(product => product.Id)    // complete, stable order
    .Skip((page - 1) * pageSize).Take(pageSize)                        // OFFSET ... FETCH NEXT ...
    .Select(...)
    .ToListAsync(cancellationToken).ConfigureAwait(false);             // statement 2
```

- Optional filters are appended conditionally and still give one SQL statement.
- The result is `PagedResult<T>`: `Items`, `Page`, `PageSize`, `TotalCount`, `TotalPages`.
- The page size is capped (`MaxPageSize = 100`) by the query's validator; an unbounded list is a
  performance and denial-of-service risk.
- The sort order must be complete (`Name`, then `Id`), otherwise rows appear twice or go missing
  between pages.
- A list has its own, smaller DTO (`ProductListItemDto`); each read gets the shape it needs.

| | Offset paging (used here) | Keyset paging |
|---|---|---|
| How | `OFFSET n ROWS FETCH NEXT m` | `WHERE Name > @lastSeen ORDER BY Name` |
| Jump to page N | Yes | No, only next / previous |
| Deep pages | Slower: skipped rows are still read | Constant speed |
| Extra `COUNT` | Needed for "page 2 of 7" | Usually omitted (infinite scroll) |

`LIKE '%text%'` cannot use an index because of the leading wildcard (section 5), so it scans.
Fine for a small catalog; a full-text or search index is the answer at scale.

### 18.4 Rules that need the database

| Kind of rule | Example | Where | Result |
|---|---|---|---|
| Shape of the input | Name not empty, price > 0, at most two decimals | Validator, no I/O | 400 |
| Needs stored data | Vendor exists, category is active, SKU is free | Validator with `MustAsync` | 400 with a field message |
| Depends on the aggregate's current state | Stock not below what is promised | Domain method | 409 |
| Must hold under concurrency | SKU unique, one stock row per product | Database constraint | Always enforced |

```csharp
public CreateProductValidator(IVendorQueries vendorQueries, ICategoryQueries categoryQueries, IProductQueries productQueries)
{
    RuleLevelCascadeMode = CascadeMode.Stop;     // per field, stop at the first failure

    RuleFor(command => command.VendorId)
        .NotEmpty()
        .MustAsync(vendorQueries.ExistsActiveAsync)
        .WithMessage("The vendor does not exist or is not active.");

    RuleFor(command => command.Sku)
        .NotEmpty()
        .MaximumLength(Product.SkuMaxLength)
        .MustAsync(async (command, sku, cancellationToken) =>
            !await productQueries.SkuExistsAsync(command.VendorId, sku.Trim(), cancellationToken).ConfigureAwait(false))
        .WithMessage("This vendor already has a product with this SKU.");
}
```

- A validator takes dependencies like any class. It must be **public**: the assembly scan skips
  internal validators, and then validation is silently not run (no build error, no exception).
- Without the existence checks a wrong id would hit a foreign key and come back as a 500.
- A check before the write is not safe under concurrency (read-then-write gap, section 10); the
  unique index stays the real guarantee.
- A missing resource named **in the body** is a 400 with a field error; 404 is for the resource
  addressed by the URL.

### 18.5 Changing something that exists: load, change, save

```csharp
Product product = await productRepository.GetByIdAsync(request.ProductId, cancellationToken).ConfigureAwait(false)
    ?? throw new NotFoundException(nameof(Product), request.ProductId);        // 404

product.Update(request.CategoryId, request.Name, request.Description, request.ImageUrl);

await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
```

There is no "update" call on the repository. EF Core's **change tracker** keeps a snapshot of
every loaded entity, compares at save time and writes an `UPDATE` with only the changed columns.
Sending the identical request again produces a 204 and **no SQL at all**.

| | `IProductRepository.GetByIdAsync` | `IProductQueries.GetByIdAsync` |
|---|---|---|
| Returns | `Product`, the aggregate | `ProductDto` |
| Tracked | Yes | No |
| Filter | None: inactive products can be edited and reactivated | Active only |
| For | Writes | Reads |

- A command without a result is `IRequest` (no type argument); its handler is
  `IRequestHandler<TCommand>` with `Task Handle(...)`.
- `NotFoundException` (Application, derives from `MercatoException`) is mapped to 404 by the
  global handler.
- The repository loads child rows the aggregate needs with `Include`
  (`InventoryItems.Include(item => item.Holds)`): "the repository returns the whole aggregate".
- For a row with a `rowversion`, the `UPDATE` ends in `WHERE [Id] = @p AND [RowVersion] = @p`
  (section 10.4), visible in the log when stock is set a second time.
- Deactivation hides and never deletes (BR-12): after `deactivate`, `GET` returns 404 and the
  list omits the product, while the row is still there and `activate` brings it back.

### 18.6 HTTP verbs and status codes

| Verb | Meaning | Idempotent | Used for |
|---|---|---|---|
| GET | Read; changes nothing | Yes | Lists, single resources |
| POST | Create, or perform an action | No | `POST /products`, `POST /products/{id}/activate` |
| PUT | Replace the resource (or a sub-resource) | Yes | `PUT /products/{id}`, `.../price`, `.../stock` |
| PATCH | Change part of a resource | Not necessarily | Not used so far |
| DELETE | Remove | Yes | Not used: Mercato deactivates |

**Idempotent** = sending it twice leaves the same state as sending it once. It matters because
clients and gateways retry: a retried PUT is harmless, a retried POST may create two rows.

| Situation | Status |
|---|---|
| Read succeeded | 200 |
| Created | 201 + `Location` header |
| Update or action succeeded, nothing to return | 204 |
| Input invalid, or a referenced id in the body does not exist | 400 |
| The resource in the URL does not exist | 404 |
| Valid request, current state forbids it | 409 |

The id that identifies the resource comes from the URL and is never repeated in the body; the
controller combines both into one command.

**Three kinds of 404:**

| Request | Who answers | Body |
|---|---|---|
| Well-formed GUID that matches nothing, on a write | Handler throws `NotFoundException`; global handler | ProblemDetails with "Product ... was not found." |
| Same, on `GET /products/{id}` | The controller's `NotFound()` | Generic "Not Found" |
| Malformed id (`:guid` route constraint fails) or unknown address | Routing; none of our code runs | Empty |

The log tells them apart: "Handling ...Command" plus a warning means our code ran; only the
summary line means routing rejected the URL.

### 18.7 Do not accept from the client what the server knows

Before login exists, `POST /products` takes `vendorId` from the body (ADR-030): the owner of a
**new** product is a decision the caller must supply. `PUT /products/{id}/stock` does not take
one: the owner of an **existing** product is a fact stored in the catalog.

- A second source for the same fact can disagree: stock of TechShop's product recorded under
  BookWorld, and every tenant filter (TR-15) is wrong for that row.
- The product must be checked for existence anyway (no foreign key across modules), so the
  lookup cannot be avoided.
- With login the same lookup becomes the ownership check ("does this product belong to the
  calling vendor?").

Rule: a client supplies decisions, never facts the server can look up or calculate (ids of
related facts, prices, totals, ownership). The bug class is called over-posting or mass
assignment.

### 18.8 One module asking another: a port owned by the caller

Inventory needs the vendor of a product; products belong to Catalog. Modules do not use each
other's domain types (TR-12).

```csharp
// Mercato.Application/Inventory: owned by the module that needs the answer.
public interface IProductLookup
{
    Task<Guid?> FindVendorIdAsync(Guid productId, CancellationToken cancellationToken);
}
```

Infrastructure implements it with a query on the catalog tables; only a plain `Guid` crosses
the boundary. If Inventory is extracted later, the same port is backed by an API call or a
local copy fed by events, and no handler changes (ADR-031). The alternative that needs no
lookup at all is event-driven: Catalog raises `ProductCreated` and Inventory creates its stock
record in response (TR-24, later steps).

### 18.9 Interview points

- "Reads project straight to DTOs behind query ports; writes load a tracked aggregate, call a
  domain method and save. I never load an aggregate just to display it."
- "LINQ on `IQueryable` is deferred: the query is composed, including optional filters, and
  executed once when materialised."
- "List endpoints are always paged with a capped page size and a complete sort order. Offset
  paging is simple and supports page numbers; keyset paging scales for deep pages."
- "Validation has layers: shape rules without I/O, existence and uniqueness checks against the
  database, state-dependent rules in the domain, and constraints as the guarantee under
  concurrency."
- "EF Core's change tracker generates an `UPDATE` with only the changed columns, and nothing
  when nothing changed."
- "PUT is idempotent, POST is not; that decides what a client may safely retry."
- "404 for the resource in the URL, 400 for a bad reference in the body, 409 when the current
  state forbids a valid request, 204 for a successful update."
- "Never trust client-supplied facts: owner, price and totals are derived on the server."
- "Modules talk through a port owned by the caller, or through events, so a module can be
  extracted without rewriting its neighbours."

### 18.10 Vocabulary

| Term | Meaning here |
|---|---|
| Deferred execution | A LINQ query runs when materialised, not when written. |
| Materialise | Execute the query and build objects (`ToListAsync`, `FirstOrDefaultAsync`). |
| Projection | `Select` into a DTO: only the needed columns, nothing tracked. |
| Offset / keyset paging | Skip N rows / continue after the last seen key. |
| Change tracker | EF Core's record of loaded entities and their original values. |
| Idempotent | Repeating the request does not change the result. |
| Sub-resource | A part of a resource with its own address (`/products/{id}/stock`). |
| Over-posting | A client sets fields it should not, by sending more than the endpoint expects. |
| Upsert | Create the row if it is missing, otherwise change it (first `SetStock` call). |

---

## 19. The cart: one request, two modules, one transaction (Phase 3)

**Question:** How does "add to cart" change the cart and the stock together without the modules
knowing each other? Where does a validation message such as `'Quantity' must be greater than or
equal to '0'.` come from? What does the SQL of a repository load with `Include` mean?

**Short answer:** the cart handler asks two ports that the Ordering module owns, changes tracked
objects of both modules in memory and saves once; that single save is one transaction. Default
validation messages are written by FluentValidation. SQL topics are collected in
`SQLLearning.md`; the `Include` statement is explained there in section 24.

### 19.1 What "add to cart" does (FR-CA-01, FR-IN-02)

```
PUT /api/v1/customers/{customerId}/cart/items/{productId}     { "quantity": 2 }

1. Ask Catalog:   does the product exist, who sells it, what does it cost?      (IProductCatalog)
2. Load the customer's active cart, or create one.                              (ICartRepository)
3. Ask Inventory: hold this quantity for this cart for 15 minutes.              (IStockReservation)
4. Put the item in the cart, with name, price and the hold's expiry copied in.  (Cart.SetItem)
5. Save: cart and stock hold are written together.                              (IUnitOfWork)
```

- The request body carries only the quantity. Customer and product come from the URL; the
  **price is looked up**, never sent by the client (section 18.7).
- It is a PUT: the request states the final quantity, so sending it twice leaves the same cart.
  "Add" and "change quantity" are one use case; the stock hold is replaced, not added to.
- Not enough stock is a business rule in `InventoryItem.Hold`: `InsufficientStockException`,
  409. It is thrown in step 3, before the cart is touched, so nothing is half done.
- Stock held by one cart is not available to another: `Available = OnHand - Reserved - active
  holds of other carts`.

### 19.2 Why one save is one transaction

```csharp
DateTimeOffset holdExpiresAt = await stockReservation.HoldAsync(...);   // changes an InventoryItem in memory
cart.SetItem(...);                                                     // changes the Cart in memory
await unitOfWork.SaveChangesAsync(cancellationToken);                  // writes both, or neither
```

Every repository in a request receives the **same** scoped `MercatoDbContext`, and the unit of
work is that context (ADR-029). So the cart loaded by `CartRepository` and the stock item loaded
by `InventoryItemRepository` are tracked by one change tracker, and one `SaveChangesAsync` sends
all their changes in one database transaction:

```
INSERT INTO [ordering].[Carts] ...
INSERT INTO [ordering].[CartItems] ...
INSERT INTO [inventory].[StockHolds] ...
UPDATE [inventory].[InventoryItems] ... WHERE [Id] = @p AND [RowVersion] = @p
```

That is why the ports never save: a port that saved by itself would split the use case into two
transactions, and a failure in between would leave a hold without a cart item.

This works because both modules share one database. After a module is extracted (Phases 8-9)
there is no shared transaction any more; the same guarantee then needs events, the outbox and a
saga with compensation (TR-30, TR-32).

### 19.3 How Ordering talks to the other modules

| Port (owned by Ordering) | Question | Implemented by |
|---|---|---|
| `IProductCatalog` | "Vendor, name and price of this product?" | Infrastructure: a query on the catalog tables, returning a `CatalogProduct` record of plain values. |
| `IStockReservation` | "Hold N units of this product for this cart." | The Inventory module (`Application/Inventory/StockReservation`): loads its `InventoryItem` and calls `Hold(...)`. |

Ordering never sees `Product` or `InventoryItem` (TR-12, ADR-031, ADR-032). The cart item stores
a **copy** of name and price, so the cart can be shown and checked out without reading the
Catalog again; the same copy later freezes the price on the order item (BR-04).

Until login exists the customer is named in the URL (ADR-032); in Phase 4 the id comes from the
token and the route becomes `api/v1/cart`.

### 19.4 Where validation messages come from

`'Quantity' must be greater than or equal to '0'.` is written by **FluentValidation**. Every
built-in rule has a default message with placeholders that the library fills in from the rule:

```csharp
RuleFor(command => command.Quantity).GreaterThanOrEqualTo(0);
// '{PropertyName}' must be greater than or equal to '{ComparisonValue}'.
```

The rule is ours, the wording is the library's, the JSON shape (`errors` per field) is ours
(section 17). `.WithMessage("...")` replaces the text of one rule; `.WithName("...")` changes
only the name shown in the message. The defaults exist in many languages and follow the
request's culture. Custom messages are worth writing for business-specific checks ("This vendor
already has a product with this SKU."), not for standard ones.

### 19.5 Two project rules learned the hard way

- **Interface members carry `public`.** `.editorconfig` has
  `dotnet_style_require_accessibility_modifiers = always`, and warnings are errors, so
  `Task<Cart?> GetAsync(...)` inside an interface fails the build; `public Task<Cart?>
  GetAsync(...)` passes. (In plain C# the modifier is optional there.)
- **Validators are `public`.** FluentValidation's assembly scan registers public validators
  only; an `internal` one compiles and is silently never run (section 18.4).

### 19.6 Interview points

- "A use case that spans two modules of a monolith changes both aggregates through their own
  domain methods and commits once; the shared unit of work makes it atomic."
- "Modules call each other through ports owned by the caller and exchange plain values, so the
  boundary survives a later extraction. What does not survive is the shared transaction, which
  is where the outbox and a saga come in."
- "The cart copies name and price from the catalog. That is deliberate denormalisation: it
  decouples the modules and preserves what the customer saw."
- "The server derives prices; a client sends identifiers and quantities only."
- "Stock is reserved with a timed hold when an item enters the cart, so availability is honest
  for other customers and an abandoned cart frees its stock by expiry."

### 19.7 Vocabulary

| Term | Meaning here |
|---|---|
| Stock hold | A timed claim of a cart on units of a product (15 minutes). |
| Reservation | Units promised to a placed order; a hold becomes one at checkout. |
| Atomic | All changes of the use case are stored, or none. |
| Denormalisation | Storing a copy of a fact on purpose (name and price on the cart item). |
| Saga | A sequence of local transactions across services with compensating steps. |

---

## 20. Finishing the cart: shaped reads, DELETE, URL design and the last-unit race (Phase 3)

**Question:** How is a nested response such as the cart built? What does DELETE mean and why
does removing something twice succeed? How is a route such as
`api/v1/customers/{customerId}/cart` designed, and are there rules for action method names?
What happens in the code when two customers want the last unit?

**Short answer:** a read model is shaped for the screen, not for the tables. DELETE states an
end result, so repeating it is harmless. URLs name resources, verbs say what to do with them.
The last-unit race is detected by the database (`rowversion`), translated into an application
exception and resolved by running the use case again on fresh data.

### 20.1 A shaped read: the cart (FR-CA-02, FR-CA-04)

```json
{
  "cartId": "...",
  "vendors": [
    { "vendorId": "...", "items": [ { "productName": "MX Master 3", "unitPrice": 40.00, "quantity": 1,
                                      "lineTotal": 40.00, "isHoldExpired": false } ], "subtotal": 40.00 }
  ],
  "total": 40.00, "currency": "EUR", "hasExpiredItems": false
}
```

- **Nested and grouped**, although the tables are flat: three DTO levels (`CartDto` →
  `CartVendorGroupDto` → `CartItemDto`).
- **Calculated, not stored:** `lineTotal`, `subtotal`, `total`, `isHoldExpired` have no columns.
  A stored copy can drift from the data it summarises.
- **Grouping in C#:** SQL's `GROUP BY` collapses rows into totals; it cannot return groups that
  still contain their rows. One simple query loads the rows, `GroupBy` shapes them in memory.
- **Time in a read:** "is the hold expired" depends on now, so the handler passes the injected
  clock's time to the query.
- **Empty state is 200:** a customer without a cart row gets an empty cart (`cartId: null`,
  `vendors: []`), not a 404. For a singleton resource "nothing yet" is a normal state.

**An exception to ADR-028.** Other query classes project straight from SQL into the DTO.
`CartQueries` loads the aggregate with `AsNoTracking()` and asks it for the values
(`item.LineTotal`, `cart.GetTotal()`, `item.IsHoldExpiredAt(now)`), because those are rules that
already live in the aggregate; writing them again in a projection gives two copies that drift.

| | Tracked load | `AsNoTracking()` load | Projection |
|---|---|---|---|
| Returns | Aggregate | Aggregate | DTO |
| Snapshot for change detection | Yes | No | No |
| Use for | Writes | Reads that need the aggregate's own rules | All other reads |

### 20.2 DELETE and idempotency

```
DELETE /api/v1/customers/{customerId}/cart/items/{productId}        → 204
```

- **DELETE has no body**; everything it needs is in the URL.
- **It states an end result** ("this product is not in my cart"). If the product, or the whole
  cart, is not there, that result already holds, so the answer is still 204. A second identical
  request sends no `DELETE` or `UPDATE` at all.
- **Why it matters:** clients, proxies and gateways retry requests whose response was lost. An
  idempotent request can be retried blindly; a non-idempotent one (POST) cannot.
- **Children are removed through the root.** The handler calls `cart.RemoveItem(productId)`;
  EF Core notices that a child left the collection and sends `DELETE FROM [ordering].[CartItems]`.
  No code deletes child rows directly.
- **Remove is its own use case**, not "set quantity to 0": different intentions, different
  verbs, simpler handlers.
- Releasing the hold explicitly returns the stock at once; expiry is only the fallback for
  abandoned carts.

### 20.3 Designing a URL

```
api / v{version} / customers / {customerId:guid} / cart / items / {productId:guid}
```

| Segment | Question it answers |
|---|---|
| `api` | How is the API separated from other things the server hosts? |
| `v1` | Which version of the contract? |
| `customers` | Which collection? Plural noun. |
| `{customerId:guid}` | Which one? The constraint rejects anything that is not a GUID. |
| `cart` | What inside it? Singular: a customer has exactly one active cart, so no cart id. |
| `items/{productId}` | Which line? Identified by product, because a product is in a cart at most once. |

Rules: URLs name things and HTTP verbs say what to do with them (no `/addToCart`); plural for
collections, singular for "the one and only"; nesting shows ownership, two or three levels at
most; lowercase; an id appears only where the client really has to choose. The
`customers/{customerId}` part exists only until login (ADR-032); afterwards the route is
`api/v1/cart` and the server derives whose cart it is.

### 20.4 Action method names

Routing looks only at the attributes (`[HttpGet]`, `[Route]`); the method name can be anything.
It matters to people, to the OpenAPI operation id and to helpers such as `CreatedAtAction`.

| Convention | Example |
|---|---|
| Name the use case, not the HTTP verb | `ListAsync`, `GetByIdAsync`, `CreateAsync`, `UpdateAsync` |
| Do not repeat the controller's resource | `CreateAsync` in `ProductsController` |
| Add a noun when the action is about something else | `SetItemAsync`, `RemoveItemAsync`, `ChangePriceAsync` |
| `Async` suffix on methods returning a `Task` | GeneralRules §6 |

Trap: ASP.NET Core strips the `Async` suffix from action names, so
`CreatedAtAction(nameof(GetByIdAsync), ...)` finds no action at runtime. The create actions
therefore build the `Location` URL by hand.

### 20.5 The last-unit race, end to end (FR-IN-04)

The data was already safe after Phase 2: every stock change is
`UPDATE ... WHERE [RowVersion] = @read`, and the second of two racing saves changes 0 rows.
Step 9d made the *outcome* right as well.

```
Ana:  load (available 1) → hold → save ✔                                   → 204
Bob:  load (available 1) → hold → save ✘ conflict
      retry: load (available 0) → hold → InsufficientStockException        → 409 "only 0 available"
```

**1. Translate at the boundary.** `MercatoDbContext.SaveChangesAsync` is overridden; it is the
one place every save passes through.

| Database says | Thrown instead | HTTP |
|---|---|---|
| `DbUpdateConcurrencyException` (0 rows matched the `RowVersion`) | `ConcurrencyConflictException` | 409 after the last retry |
| `DbUpdateException` with SQL Server error 2601 or 2627 (unique violation) | `DuplicateException` | 409 |

Application code never sees an EF Core type (TR-03). `DbUpdateConcurrencyException` derives
from `DbUpdateException`, so it must be caught first.

**2. Retry in one place.** `ConcurrencyRetryBehaviour` is the innermost MediatR behaviour:

```
[Logging] → [Validation] → [ConcurrencyRetry] → Handler
```

```csharp
catch (ConcurrencyConflictException exception) when (attempt < MaxAttempts)
{
    logger.LogWarning(exception, "Concurrency conflict in {RequestName}, attempt {Attempt} of {MaxAttempts}; running it again", ...);
    unitOfWork.DiscardChanges();      // ChangeTracker.Clear(): forget the stale objects
    attempt++;
}
```

- **`DiscardChanges()` is essential.** After a failed save the `DbContext` still tracks the
  stale objects; without clearing it the repositories would return the same objects and the
  retry would fail in the same way.
- **The whole handler runs again**, so the domain rule decides on current data. The loser gets
  a business answer, not a technical one.
- **Bounded** (3 attempts): unlimited retries turn contention into an outage.
- **Safe to repeat**, because the failed attempt wrote nothing: one save is one transaction.
- The exception filter `when (attempt < MaxAttempts)` lets the last failure travel on to the
  global handler.

**3. Proving it.** A forced conflict (breakpoint before the save, an `UPDATE ... SET OnHand =
OnHand` in SSMS to move the `RowVersion`, continue) shows the warning and a successful second
attempt. Ten parallel requests from ten customers for a product with one unit give exactly one
204 and nine 409s, and one row in `inventory.StockHolds`.

| Layer | Its job in the race |
|---|---|
| Domain (`InventoryItem.Hold`) | The rule: available = on hand − reserved − other carts' active holds. |
| Database (`rowversion`, unique indexes) | The guarantee when two requests run at the same instant. |
| Infrastructure (`SaveChangesAsync`) | Translation into application exceptions. |
| Application (`ConcurrencyRetryBehaviour`) | Resolution: reload and decide again. |
| API (`GlobalExceptionHandler`) | A 409 with a readable message for what remains. |

### 20.6 Interview points

- "A read model is designed for its consumer: nested, grouped, with calculated totals. Derived
  values are computed on read unless there is a measured reason to store them."
- "`AsNoTracking` for reads: no change-tracking snapshot, less memory and time."
- "GET, PUT and DELETE are idempotent, POST is not. That decides what clients and gateways may
  retry, and it is why deleting something already gone returns success."
- "Resource-oriented URLs: nouns, plural collections, nesting for ownership, ids only where the
  client has a real choice."
- "Optimistic concurrency detects a conflict; a retry policy resolves it. The retry must reload
  state, be bounded, and repeat the whole unit of work."
- "ORM and database exceptions are translated at the persistence boundary, so the application
  layer has no dependency on them."
- "Uniqueness and 'last unit' rules are enforced by the database, because a check in code has a
  gap between read and write. The application's job is to turn the database's refusal into a
  correct answer."

### 20.7 Vocabulary

| Term | Meaning here |
|---|---|
| Read model | Data shaped for display, independent of how it is stored. |
| `AsNoTracking` | Load entities without a change-tracking snapshot. |
| Singleton resource | A resource of which the caller has exactly one (`/cart`), so its URL has no id. |
| Idempotent | Repeating the request leaves the same state as doing it once. |
| Exception filter | `catch (X) when (condition)`: catch only if the condition holds. |
| Retry policy | Rules for repeating a failed operation: what, how often, with what delay. |
| Contention | Many requests competing for the same row. |

---

## 21. From cart to shipped order: checkout, read styles, state machines and ownership (Phase 3)

**Question:** How does checkout change four modules safely? Why are the order list and the
order detail read in different ways? Where do status rules live? How does a query make sure a
customer or vendor only sees their own data? Why a second controller with "vendor" in its name,
and why are there still rows in `CartItems` after checkout?

**Short answer:** checkout is one handler that lets the aggregates do the work and saves once.
Lists are projections, detail views load the aggregate without tracking. Status rules are a
state machine inside the aggregate. Ownership is part of the `WHERE` clause. Controllers are
grouped by resource. A checked-out cart is closed, not emptied.

### 21.1 Checkout (FR-OR-01..03, FR-IN-05, FR-PA-01)

```
POST /api/v1/customers/{customerId}/cart/checkout      { recipient, street, postalCode, city, country }

1. Load the cart.                                   Ordering
2. cart.Checkout(orderNumber, address, now)         Ordering   refuses an empty cart or an expired hold (409);
                                                               builds the Order, one VendorOrder per vendor,
                                                               copies names and prices (BR-04)
3. Each hold becomes a reservation.                 Inventory  IStockReservation.ConfirmAsync
4. Charge the total.                                Payments   IPaymentService → IPaymentGateway (simulated)
5. order.MarkPaid()                                 Ordering
6. Save once.                                       ordering, inventory, payments: one transaction
```

The handler has almost no logic of its own; it puts the aggregates' methods in order. What the
single save looks like in the log, as one `Executed DbCommand` with 55 parameters:

| Statement | Meaning |
|---|---|
| `UPDATE [ordering].[Carts] SET [Status]` | The cart becomes `CheckedOut`. |
| `UPDATE [inventory].[InventoryItems] SET [Reserved], [Version] ... WHERE [Id] = @p AND [RowVersion] = @p` | Held → reserved, with the concurrency check. |
| `INSERT INTO [ordering].[Orders]` | Order, address as five columns, total as two. |
| `INSERT INTO [payments].[Payments]` | The payment record. |
| `DELETE FROM [inventory].[StockHolds]` | The 15-minute holds are gone. |
| `INSERT INTO [ordering].[VendorOrders]` (one row per vendor) | The split (FR-OR-03). |
| `INSERT INTO [ordering].[OrderItems]` | Lines with frozen name and price. |

EF Core orders the statements itself (parents before children); inside one transaction only the
final state matters. A gap of seconds between two fast statements in a log is a breakpoint, not
the application.

| Situation | Result |
|---|---|
| Empty cart, or a hold expired | 409, domain message; the item must be re-added (FR-CA-04) |
| No active cart | 404 |
| Address field missing | 400 |
| Stock changed at the same instant | Retried automatically (section 20.5) |

**Decisions (ADR-034):** the payment provider is simulated behind `IPaymentGateway` and answers
at once, so the order is `Paid` in the same request; real providers answer asynchronously
(webhook, Phase 8). The order number is generated in code (`MER-<date>-<8 hex>`), with the
unique index as the guard. Domain events are raised but not dispatched yet.

**After extraction** (Phases 8-9) there is no shared transaction: the same flow becomes a saga
of local transactions connected by events, with compensation (payment declined → order
rejected, reservations released).

### 21.2 A checked-out cart keeps its items

After checkout `ordering.CartItems` still has the rows. The cart is **closed**, not emptied
(ADR-012): its status changes, and every cart query asks for `Status = 'Active'`, so the
customer sees an empty cart and the next item starts a new cart row. The filtered unique index
(`WHERE [Status] = 'Active'`) allows any number of closed carts per customer and one active.
The order items are the record of the purchase; closed carts are a convenience copy that a
scheduled job could purge. The stock holds, by contrast, are deleted at checkout: a hold that
became a reservation would otherwise count twice.

### 21.3 Two read styles for one aggregate

| | Order list | Order detail |
|---|---|---|
| Endpoint | `GET .../orders` | `GET .../orders/{orderId}` |
| Style | Projection straight to `OrderListItemDto` | `AsNoTracking` load of the aggregate, then mapping |
| Loads | A few columns of many rows | One order, three levels deep |
| Calculated values | By the database: `order.VendorOrders.Count` → `COUNT` subquery | By the aggregate: `Subtotal`, `LineTotal` |
| Why | Nothing is loaded that is not shown | The rules already live in the aggregate; no second copy |

```csharp
dbContext.Orders.AsNoTracking()
    .Include(order => order.VendorOrders)                 // level 2
    .ThenInclude(vendorOrder => vendorOrder.Items)        // level 3: a collection inside a collection
    .FirstOrDefaultAsync(order => order.Id == orderId && order.CustomerId == customerId, ...);
```

`ThenInclude` continues from the previous `Include`; the SQL gets one `LEFT JOIN` per level.

**Enums as text.** `JsonStringEnumConverter` is registered once in `Program.cs`, so every enum
leaves the API as its name (`"status": "Paid"`), not as a number. The contract then does not
depend on the order of the enum members; the same reason enums are stored as text (ADR-020).

### 21.4 Ownership is part of the query

```csharp
.FirstOrDefaultAsync(order => order.Id == orderId && order.CustomerId == customerId, ...)   // customer
if (vendorOrder.VendorId != request.VendorId) { throw new NotFoundException(...); }          // vendor
```

- An id alone must never be enough to read or change somebody else's data. This bug class is
  called **IDOR** (insecure direct object reference).
- "Does not exist" and "belongs to someone else" both answer **404**, so the response does not
  reveal that the resource exists. (403 would confirm it does.)
- The rule stays correct when login arrives: only the source of the id changes, from the URL to
  the token (ADR-030, ADR-032).

### 21.5 State machines live in the aggregate

```
Order:        Placed ──MarkPaid──▶ Paid ──all vendor orders delivered──▶ Completed
                 └──Reject──▶ Rejected
VendorOrder:  Pending ──MarkShipped──▶ Shipped ──MarkDelivered──▶ Delivered
```

`order.MarkVendorOrderShipped(id)` checks that the order is `Paid` and the vendor order
`Pending`; anything else throws `InvalidOrderTransitionException` (409). The application cannot
put an order into an invalid state, because the only way to change one is through methods that
check the current state. Shipping the same vendor order twice is refused by the state machine,
and a unique index on `Shipments.VendorOrderId` backs that up.

| Attempt | Result |
|---|---|
| Ship a `Pending` vendor order of a `Paid` order | 201 with a tracking number |
| Ship it again | 409 |
| Ship another vendor's vendor order | 404 |

**Children through the root.** The URL names a vendor order, but only aggregate roots have
repositories (TR-13). `IOrderRepository.GetByVendorOrderIdAsync` loads "the order that contains
this vendor order" (`WHERE EXISTS (...)` in SQL) and the change goes through the order, which
also raises its `Version`, so two vendors shipping at the same instant are serialised by the
concurrency check and the retry.

Each vendor fulfils its own part; the parent order's status is derived from its parts.

### 21.6 Four modules, one pattern

| Port owned by Ordering | Answered by | Used in |
|---|---|---|
| `IProductCatalog` | Infrastructure query on the catalog | Add to cart |
| `IStockReservation` (`HoldAsync`, `ReleaseHoldAsync`, `ConfirmAsync`, `ShipAsync`) | Inventory | Cart, checkout, ship |
| `IPaymentService` | Payments (which owns `IPaymentGateway` to the provider) | Checkout |
| `IShippingService` | Shipping | Ship |

None of them saves. A port that does no I/O is not asynchronous (`IShippingService.CreateShipment`
returns a value, not a `Task`); pretending to wait would mislead the reader.

### 21.7 Controllers are grouped by resource

`VendorsController` (`api/v1/vendors`) manages vendors: Catalog module, admin.
`VendorOrdersController` (`api/v1/vendors/{vendorId}/vendor-orders`) acts on vendor orders:
Ordering module, vendor. In the second route `vendors/{vendorId}` only says "whose", like
`customers/{customerId}` for the cart and the orders; the resource is the last noun in the path.

One controller per resource keeps each class to one reason to change, one module and, from
Phase 4, one authorisation rule. A second controller for a single action is slightly more than
needed today; the opposite extremes (a controller per use case, or one for everything) are the
real mistakes.

### 21.8 Where to read the log

The console window of the running API, or View → Output in Visual Studio. To find one request:
clear the window before sending; search for the `X-Correlation-ID` from the response headers; or
send your own header value. SQL statements appear only in Development. EF Core may put many
statements into one `Executed DbCommand` block, so count table names, not blocks.

### 21.9 Interview points

- "Checkout is a single transaction across several aggregates in the monolith; the handler only
  orchestrates. After extraction it becomes a saga with compensation."
- "Prices and names are copied onto the order at checkout, so later changes never alter a placed
  order."
- "An order is split into one sub-order per vendor; each is fulfilled and tracked independently
  and the parent's status is derived."
- "Pick the read style per use case: projection for lists, untracked aggregate for detail views
  that need calculated values."
- "Every lookup is scoped by owner in the query itself; a foreign id returns 404. That prevents
  insecure direct object references."
- "State transitions are methods on the aggregate that validate the current state; invalid
  transitions are impossible, not merely unlikely."
- "External systems sit behind ports: the payment gateway is simulated now and replaced without
  touching the use case."
- "Enums cross the API and the database as text, so reordering them cannot change meaning."

### 21.10 Vocabulary

| Term | Meaning here |
|---|---|
| Orchestration | A handler calling aggregates and ports in order, with no rules of its own. |
| State machine | The allowed statuses and transitions of an aggregate, enforced by its methods. |
| IDOR | Insecure direct object reference: reading or changing data by guessing an id. |
| Tenant | The owner whose data must be kept apart; in Mercato the vendor (BR-02). |
| Compensation | An action that undoes an earlier step of a saga (refund, release reservation). |
| Simulated gateway | A stand-in for an external provider behind the same port. |

---

## 22. Authentication and API security: the technologies and where Mercato uses them (Phase 4)

**Question:** A full-stack developer is expected to know "securing APIs", JWT and identity
management. Which technologies are behind those words, which of them does Mercato use and in
which phase, where does OAuth fit, and what do .NET job descriptions ask for most?

**Short answer:** they are three layers of one thing. Identity management stores users and
checks passwords, a JWT carries the result of that check to the API, and securing the API means
validating the token and deciding what its owner may do. Mercato first builds all three itself
(Phase 4: ASP.NET Core Identity and its own JWT), then hands login to a separate identity
provider through OAuth 2.0 / OpenID Connect (Phase 7: Keycloak), which is how most companies
work.

### 22.1 Two questions that must not be mixed up

| | Authentication | Authorisation |
|---|---|---|
| Question | Who is calling? | May this caller do this, on this data? |
| Failure | **401** Unauthorized: no token, or an invalid one | **403** Forbidden: valid token, not allowed |
| In Mercato | Login, token validation | Roles (`Admin`, `Vendor`, `Customer`), policies, ownership checks |

### 22.2 The topics and Mercato's technology for each

| Topic | What it answers | Technology in Mercato | Phase |
|---|---|---|---|
| Identity management | Who are the users, where are they stored, how are passwords and roles handled? | ASP.NET Core Identity: users, password hashing, lockout, roles, in the `identity` schema of SQL Server (ADR-035). Later Keycloak as a separate identity provider. | 4, then 7 |
| JWT | How does the API know the caller without a session on the server? | A signed access token (15 minutes) with claims (user id, role, vendor id) and a refresh token (7 days, rotated). | 4 |
| Securing APIs | Who may call which endpoint, on which data? | JWT bearer validation, roles and policies, ownership checks (a vendor sees only its own rows, BR-02), 401/403 as ProblemDetails, HTTPS, secrets outside Git. | 4 |
| OAuth 2.0 / OpenID Connect | How does an application get a token from a separate login server instead of handling passwords itself? | Keycloak; Authorization Code + PKCE in Angular (`angular-oauth2-oidc`); client-credentials tokens between services. | 7, 9 |
| Frontend | How does the browser application carry and renew the token? | HTTP interceptor, route guards, refresh, redirect to login on 401. | 5 |
| Edge | What is checked before a request reaches a service? | YARP gateway: token validation, rate limiting. | 9 |

### 22.3 JWT in one picture

A JSON Web Token is three Base64Url parts separated by dots: `header.payload.signature`.

```
header     { "alg": "HS256", "typ": "JWT" }
payload    { "sub": "<user id>", "role": "Vendor", "vendor_id": "<vendor id>",
             "iss": "mercato", "aud": "mercato-api", "exp": 1796726400 }
signature  computed over header + payload with the signing key
```

- The payload is **readable by anyone** who holds the token; it is signed, not encrypted. No
  secrets go into it.
- The API trusts the payload only because the signature is valid, and it checks issuer,
  audience and expiry as well. No database call is needed per request: that is what
  "stateless" means.
- The price of stateless: an access token cannot be taken back before it expires. So it lives
  for minutes, and a **refresh token** (long-lived, stored on the server, revocable, replaced
  on every use) is exchanged for a new one. Log out = revoke the refresh token (FR-ID-03).
- Each entry of the payload is a **claim**. After Phase 4 `vendorId` and `customerId` come
  from claims, not from the URL or the body (replaces ADR-030 and ADR-032).

### 22.4 OAuth 2.0, OpenID Connect and JWT are three different things

| Name | What it is |
|---|---|
| OAuth 2.0 | A standard for how a client obtains an **access token** from an authorisation server. It is about delegated access to an API, not about login. |
| OpenID Connect (OIDC) | A layer on top of OAuth 2.0 that adds login: an **ID token** and a standard way to learn who the user is. |
| JWT | Only the token **format** that both usually use. |

"OAuth" in a job description nearly always means OAuth 2.0 with OIDC. The flows worth knowing:

| Flow | Used by | In Mercato |
|---|---|---|
| Authorization Code + PKCE | Browser and mobile applications: the user logs in on the provider's page, the application never sees the password | Angular against Keycloak (Phase 7) |
| Client credentials | One service calling another, no user involved | Service to service (Phase 9) |
| Refresh token | Getting a new access token without a new login | Phases 4 and 7 |

### 22.5 Why Mercato builds it twice

Phase 4 is deliberately **not** OAuth: the API takes e-mail and password itself and issues its
own token. That shows what a token contains, how validation works and why refresh tokens are
rotated. In Phase 7 login moves to Keycloak: the API no longer sees a password and only
validates tokens that somebody else issued. Most companies work the second way; having built
the first makes the second understandable.

| | Phase 4: own tokens | Phase 7: identity provider |
|---|---|---|
| Who checks the password | The Mercato API (ASP.NET Core Identity) | Keycloak |
| Who issues the token | The Mercato API | Keycloak |
| What the API does | Issues and validates | Validates only |
| Good | No extra system, everything visible | Single sign-on, MFA, social login, password policy for free; one login for many applications |
| Bad | Every security feature is ours to build and to get right | One more system to run and to understand |

### 22.6 What .NET full-stack roles ask for

An estimate from job descriptions and enterprise codebases, not a measured ranking:

1. OAuth 2.0 / OIDC concepts: the flows, access vs ID vs refresh token, scopes and claims.
2. JWT bearer authentication in ASP.NET Core: what is validated and where.
3. Authorisation in ASP.NET Core: roles, policies, resource-based checks, multi-tenancy.
4. Microsoft Entra ID (formerly Azure AD) with the MSAL libraries; the usual provider in
   Microsoft-centred companies.
5. ASP.NET Core Identity, for applications that store their own users.
6. Another provider: Keycloak, Duende IdentityServer (common in older .NET codebases),
   OpenIddict, Auth0, Okta.
7. Web security basics: OWASP Top 10, CORS, XSS and CSRF, cookies vs tokens in the browser,
   secret management.

**Not in Mercato's plan yet, worth adding:**

- **Entra ID** is only an open question for Phase 14. The concepts are the same as with
  Keycloak, but the product name is what job descriptions list.
- **Cookie-based authentication and the BFF pattern** (backend for frontend: the server keeps
  the tokens, the browser only holds a cookie), increasingly the recommended setup for browser
  applications.
- **OWASP API Security Top 10** as a checklist. Its first item, broken object-level
  authorisation, is the IDOR of section 21.4: until Phase 4 adds the owner check,
  `UpdateProduct` would let one vendor edit another vendor's product.

### 22.7 Interview points

- "Authentication answers who you are, authorisation what you may do: 401 against 403."
- "A JWT is signed, not encrypted. The API validates signature, issuer, audience and expiry and
  needs no database call per request."
- "Access tokens are short-lived because they cannot be revoked; refresh tokens are stored,
  rotated on every use and revoked at log out."
- "OAuth 2.0 is about obtaining access tokens, OpenID Connect adds login on top, JWT is the
  format. Browser applications use Authorization Code with PKCE, services use client
  credentials."
- "I first issued my own JWTs with ASP.NET Core Identity, then moved login to an identity
  provider. The API went from issuing and validating tokens to validating only."
- "Ids of the caller come from token claims, never from the URL or the body; every query is
  scoped by owner."

### 22.8 Vocabulary

| Term | Meaning here |
|---|---|
| Identity provider (IdP) | The system that logs users in and issues tokens: the Mercato API in Phase 4, Keycloak from Phase 7. |
| Claim | One statement about the caller inside a token (`sub`, `role`, `vendor_id`). |
| Access token | Short-lived token sent with every API call in the `Authorization: Bearer` header. |
| Refresh token | Long-lived, server-stored token exchanged for a new access token. |
| ID token | OIDC token that tells the client application who logged in; not sent to APIs. |
| PKCE | Proof Key for Code Exchange: protects the Authorization Code flow for clients that cannot keep a secret. |
| Scope | What an access token is allowed to be used for. |
| Policy | A named authorisation rule in ASP.NET Core (`RequireVendor`), built from roles and claims. |
| BFF | Backend for frontend: a server part that holds the tokens for a browser application. |

---

## 23. The user store: ASP.NET Core Identity inside MercatoDbContext (Phase 4, step 1)

**Question:** What did the first step of Phase 4 add, why does it come before login and
tokens, and what will use it later? What kinds of users does Mercato have?

**Short answer:** it gave the database a place for users and roles, using ASP.NET Core
Identity. Nothing is protected yet and nobody can log in; but login, tokens and policies all
need a user to look up, so the store comes first. Security topics are collected, in more
detail, in `docs/AuthLearning.md` (this section is its section 10; section 22 is its Part A).

### 23.1 Before and after

| | Before Phase 4 | After step 1 | After Phase 4 |
|---|---|---|---|
| Who is the caller? | Whatever id the request contains (ADR-030, ADR-032) | The same | The user in the token |
| Users in the database | None | Tables exist, three roles, no users | Admin, vendor users, customers |

### 23.2 The users (REQUIREMENTS-V1 §2)

| Who | Created by | Can do |
|---|---|---|
| Visitor | – | Browse products and categories |
| Customer | Registers | Cart, checkout, own orders |
| Vendor user | An Admin, for exactly one vendor | Own products, stock, own vendor orders |
| Admin | Seed | Vendors, vendor users, categories, all vendor orders |

One role per user; a vendor user has exactly one vendor (BR-01); a vendor reads and writes only
its own rows (BR-02).

### 23.3 What was built (ADR-035)

```
Application/Identity/RoleNames.cs                       constants Admin, Vendor, Customer
Infrastructure/Identity/ApplicationUser.cs              IdentityUser<Guid> + Guid? VendorId
Infrastructure/Persistence/MercatoDbContext.cs          : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
Infrastructure/Persistence/Configurations/IdentityConfiguration.cs   tables → schema "identity"
Infrastructure/DependencyInjection.cs                   AddIdentityCore + AddRoles + AddEntityFrameworkStores
Persistence/Seeding/DevelopmentDataSeeder.cs            creates missing roles through RoleManager
Migration AddIdentity                                   7 tables in "identity", no other table touched
```

- **Same context, own schema.** One migration stream, one transaction scope; the tables sit in
  `identity` like every module's tables sit in its schema (TR-41).
- **The user type stays in Infrastructure.** `ApplicationUser` derives from a framework class,
  so the Domain does not get a `User`; Application will use ports (`ICurrentUser`, a token
  service), the same pattern as `IPaymentGateway`.
- **`VendorId` on the user has no foreign key** (ADR-017): the vendor is in the Catalog module.
- **`base.OnModelCreating` first**, then our renaming; Identity defines its model in the base.
- **`AddIdentityCore`**, because `AddIdentity` adds cookie login, which a token API does not
  want.
- **Roles are seeded with their own check**, since the existing "any vendor?" guard would skip
  them on a database seeded before Phase 4.

### 23.4 How later steps use it

| Step | Uses |
|---|---|
| Register, log in | `UserManager` creates the user and checks the password |
| Tokens | User id, role and `VendorId` become claims |
| Policies | `[Authorize(Roles = RoleNames.Admin)]` compares against the role claim |
| Ids from the token | `CartController` stops reading `customerId` from the URL |
| Phase 7, Keycloak | Passwords move out; Mercato keeps what it must know, mainly user → vendor |

### 23.5 Interview points

- "ASP.NET Core Identity gives me the user store, password hashing and lockout; it does not
  issue tokens, that is separate."
- "I used `AddIdentityCore` for an API: managers and stores without cookie authentication."
- "Users are written through `UserManager`, never directly, because it normalises names,
  hashes passwords and maintains the security stamp."
- "The Identity tables share the DbContext but have their own schema; there are no foreign
  keys from business tables into them, so the module stays replaceable."

### 23.6 Vocabulary

| Term | Meaning here |
|---|---|
| User store | The tables and classes that hold users and roles. |
| `IdentityDbContext` | A `DbContext` base class that adds Identity's tables to the model. |
| `UserManager` / `RoleManager` | The services through which users and roles are created and changed. |
| Normalised name | Upper-case copy of a name or e-mail that lookups and unique indexes use. |
| `IdentityResult` | The return value of manager methods: success, or a list of errors. |

---

## 24. Access tokens: issuing and validating a JWT (Phase 4, step 2)

**Question:** How does the API create a token, how does it check one on every request, where
does the signing key live, and why does the order of two middleware calls matter?

**Short answer:** `JwtTokenService` (Infrastructure, behind the port `ITokenService`) writes the
claims and signs them with a secret key; the JWT bearer handler validates signature, issuer,
audience and lifetime on every request and turns the claims into `HttpContext.User`. The key is
a user-secret. Details, comparison tables and the attack each check prevents are in
`docs/AuthLearning.md` section 11.

### 24.1 What was built (ADR-036)

```
Application/Identity/ITokenService.cs, AccessToken.cs, ClaimNames.cs     the port, its result, claim names
Infrastructure/Identity/JwtOptions.cs                                    settings: issuer, audience, minutes, key
Infrastructure/Identity/JwtTokenService.cs                               builds and signs (HS256)
Infrastructure/DependencyInjection.cs                                    options bound + validated at start-up
Api/Program.cs                                                           AddAuthentication().AddJwtBearer(), UseAuthentication, UseAuthorization
Api/Controllers/AuthController.cs                                        GET /api/v1/auth/me  [Authorize]
Api/appsettings.json                                                     "Jwt": issuer, audience, minutes (no key)
```

### 24.2 The request pipeline after this step

```
CorrelationId → Serilog request log → ExceptionHandler → HttpsRedirection
   → UseAuthentication   reads "Authorization: Bearer ...", validates, fills HttpContext.User (never rejects)
   → UseAuthorization    endpoint has [Authorize]?  no user → 401, user not allowed → 403
   → controller action
```

### 24.3 Decisions and their reasons

| Decision | Reason |
|---|---|
| HS256, one secret key | The monolith is the only issuer and validator until Keycloak (Phase 7). |
| 15 minutes | A signed token cannot be revoked; a short life limits the damage of a stolen one. |
| `role` and `vendor_id` as claims | No database call per request; a change shows after at most 15 minutes. |
| No e-mail in the token | The payload is readable; ids only (GeneralRules §8). |
| Port in Application, JWT library in Infrastructure | Same pattern as `IPaymentGateway`; the token format can change without touching use cases. |
| Options validated at start-up | A missing key stops the start with a clear message. |

### 24.4 Interview points

- "The token service sits behind a port; the application layer asks for a token and does not
  know it is a JWT."
- "Validation is signature, issuer, audience and lifetime. I reduced the default five-minute
  clock skew, otherwise a 15-minute token lives 20."
- "I switched off inbound claim mapping so claims keep their token names, and told ASP.NET Core
  which claim holds the roles."
- "`UseAuthentication` establishes who the caller is, `UseAuthorization` decides; in that order,
  before the endpoints."
- "The signing key is configuration from a secret store, checked at start-up, never committed."

### 24.5 Vocabulary

| Term | Meaning here |
|---|---|
| Bearer token | A token accepted from whoever presents it, sent in the `Authorization` header. |
| Signing key | The secret that produces and verifies the token's signature. |
| Token validation parameters | The rules the bearer handler applies to an incoming token. |
| Options pattern | Settings bound to a class (`JwtOptions`) and injected as `IOptions<T>`. |
| User-secrets | A per-developer file outside the repository that overrides `appsettings` in Development. |
