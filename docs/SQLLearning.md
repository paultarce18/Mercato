# Mercato – SQL Learning Notes

> SQL syntax and database concepts, with short examples on Mercato's own tables.
> For re-reading and interview preparation. Dialect: **T-SQL** (SQL Server); where other
> databases differ, it is noted. Companion to `LearningProcess.md`: the database topics of that
> file are collected here (sections 15-24 and 28), each with a pointer back to the original section.

The tables used in the examples (see `DBArchitecture.md` for the full model):

```
catalog.Vendors        (Id, Name, ContactEmail, IsActive)
catalog.Categories     (Id, Name, IsActive)
catalog.Products       (Id, VendorId, CategoryId, Name, Description, Sku, PriceAmount, PriceCurrency, ImageUrl, IsActive)
inventory.InventoryItems (Id, ProductId, VendorId, OnHand, Reserved, RowVersion, Version)
inventory.StockHolds   (Id, InventoryItemId, CartId, Quantity, ExpiresAt)
ordering.Carts         (Id, CustomerId, Status)
ordering.CartItems     (Id, CartId, ProductId, VendorId, ProductName, UnitPriceAmount, UnitPriceCurrency, Quantity, HoldExpiresAt)
ordering.Orders        (Id, OrderNumber, CustomerId, Status, TotalAmount, TotalCurrency, PlacedAt, ...)
ordering.VendorOrders  (Id, OrderId, VendorId, Status)
ordering.OrderItems    (Id, VendorOrderId, ProductId, ProductName, UnitPriceAmount, UnitPriceCurrency, Quantity)
identity.Users         (Id, VendorId, UserName, NormalizedUserName, Email, NormalizedEmail, PasswordHash, ...)   since Phase 4
identity.Roles         (Id, Name, NormalizedName)
identity.UserRoles     (UserId, RoleId)
```

---

# Part A – Reading data

## 1. The shape of a query, and the order it really runs in

```sql
SELECT   c.Name AS Category, COUNT(*) AS Products      -- 5. which columns to return
FROM     catalog.Products AS p                         -- 1. which table(s)
JOIN     catalog.Categories AS c ON c.Id = p.CategoryId -- 1. ...combined how
WHERE    p.IsActive = 1                                -- 2. which rows
GROUP BY c.Name                                        -- 3. collapse rows into groups
HAVING   COUNT(*) >= 5                                 -- 4. which groups
ORDER BY Products DESC                                 -- 6. sort the result
OFFSET 0 ROWS FETCH NEXT 10 ROWS ONLY;                 -- 7. which slice of it
```

A query is **written** `SELECT ... FROM ... WHERE`, but **processed** in this order:

| Step | Clause | Does |
|---|---|---|
| 1 | `FROM`, `JOIN ... ON` | Builds the set of rows to work on. |
| 2 | `WHERE` | Removes rows. |
| 3 | `GROUP BY` | Collapses the remaining rows into groups. |
| 4 | `HAVING` | Removes groups. |
| 5 | `SELECT` (then `DISTINCT`) | Calculates the output columns. |
| 6 | `ORDER BY` | Sorts. |
| 7 | `TOP` / `OFFSET ... FETCH` | Keeps a slice. |

This order explains most "why is this not allowed" questions:

- A column alias from `SELECT` cannot be used in `WHERE` (step 2 runs before step 5), but it
  can be used in `ORDER BY` (step 6).
- An aggregate such as `COUNT(*)` cannot be used in `WHERE`; it does not exist before step 3.
  That is what `HAVING` is for.

## 2. SELECT, AS, DISTINCT

```sql
SELECT * FROM catalog.Products;                         -- every column: fine in SSMS, avoid in code

SELECT Name, PriceAmount FROM catalog.Products;         -- only what is needed

SELECT Name AS ProductName,                             -- AS renames a column in the result
       PriceAmount * 1.19 AS PriceWithVat               -- a calculated column needs a name
FROM   catalog.Products AS p;                           -- AS also gives a table a short alias

SELECT DISTINCT CategoryId FROM catalog.Products;       -- each value once
```

- `AS` is optional (`catalog.Products p` is the same as `catalog.Products AS p`); writing it is
  clearer.
- `SELECT *` in application code reads columns nobody uses and breaks when a column is added.
  EF Core projections (`Select(...)`) produce an explicit column list for the same reason.
- Names with spaces or reserved words go in square brackets: `[Order]`, `[Status]`. EF Core
  brackets everything, which is why its SQL looks like `[p].[Name]`.

## 3. WHERE: choosing rows

```sql
SELECT Name FROM catalog.Products WHERE IsActive = 1;

-- Comparison: =  <>  <  <=  >  >=
SELECT Name FROM catalog.Products WHERE PriceAmount >= 50;

-- AND, OR, NOT. AND binds tighter than OR: use brackets when mixing them.
SELECT Name FROM catalog.Products
WHERE  IsActive = 1 AND (PriceAmount < 20 OR PriceAmount > 500);

-- IN: one of a list.   BETWEEN: a range, both ends included.
SELECT Name FROM catalog.Products WHERE CategoryId IN (@cat1, @cat2);
SELECT Name FROM catalog.Products WHERE PriceAmount BETWEEN 10 AND 50;

-- LIKE: pattern matching.  % = any number of characters,  _ = exactly one.
SELECT Name FROM catalog.Products WHERE Name LIKE 'USB%';     -- starts with: can use an index
SELECT Name FROM catalog.Products WHERE Name LIKE '%hub%';    -- contains: must scan every row
SELECT Sku  FROM catalog.Products WHERE Sku  LIKE 'MX-_';     -- MX-3, MX-4, ...

-- NULL means "unknown". It is never equal to anything, not even to NULL.
SELECT Name FROM catalog.Products WHERE ImageUrl IS NULL;     -- right
SELECT Name FROM catalog.Products WHERE ImageUrl = NULL;      -- wrong: returns nothing
```

- Text comparison in SQL Server is case-insensitive by default (it depends on the collation):
  `'usb'` matches `'USB'`.
- `NOT IN (...)` returns nothing if the list contains a `NULL`. Prefer `NOT EXISTS` (section 8).

## 4. ORDER BY

```sql
SELECT Name, PriceAmount FROM catalog.Products ORDER BY PriceAmount;            -- ascending (ASC) is the default
SELECT Name, PriceAmount FROM catalog.Products ORDER BY PriceAmount DESC;       -- descending
SELECT Name, PriceAmount FROM catalog.Products ORDER BY CategoryId, Name;       -- by category, then by name
```

**Without `ORDER BY` the order of rows is not defined.** It may look stable today and change
tomorrow when an index is added. Any query that depends on order must say so.

## 5. TOP and OFFSET / FETCH

```sql
SELECT TOP (5) Name, PriceAmount                    -- the five most expensive products
FROM   catalog.Products
ORDER  BY PriceAmount DESC;

SELECT Name, PriceAmount                            -- page 3 with 20 rows per page
FROM   catalog.Products
ORDER  BY Name, Id                                  -- a complete order: Name alone may have duplicates
OFFSET 40 ROWS FETCH NEXT 20 ROWS ONLY;
```

- `TOP` without `ORDER BY` returns "some" rows: rarely what is wanted.
- `OFFSET ... FETCH` requires `ORDER BY`.
- Other databases: PostgreSQL / MySQL use `LIMIT 20 OFFSET 40`; `TOP` is SQL Server only.
- EF Core: `FirstOrDefaultAsync` → `TOP(1)`; `Skip(40).Take(20)` → `OFFSET 40 ROWS FETCH NEXT 20
  ROWS ONLY`.

| | Offset paging | Keyset paging |
|---|---|---|
| How | `OFFSET n ROWS FETCH NEXT m` | `WHERE Name > @lastSeen ORDER BY Name` + `TOP (m)` |
| Jump to page N | Yes | No, only next / previous |
| Deep pages | Slower: skipped rows are still read | Constant speed |

## 6. JOIN and ON: combining tables

`Products` stores `CategoryId`, not the category name, so a name lives in one place. A JOIN puts
the pieces back together for display. `ON` is the matching rule, normally the foreign key.

```sql
-- INNER JOIN: only rows with a match on both sides.
SELECT p.Name AS Product, c.Name AS Category
FROM   catalog.Products   AS p
INNER JOIN catalog.Categories AS c ON c.Id = p.CategoryId;

-- LEFT JOIN: every row of the left table; where nothing matches, the right columns are NULL.
SELECT v.Name AS Vendor, p.Name AS Product
FROM   catalog.Vendors AS v
LEFT JOIN catalog.Products AS p ON p.VendorId = v.Id;      -- a vendor without products still appears

-- Several joins: each one adds another table's columns to the row.
SELECT p.Name, c.Name AS Category, v.Name AS Vendor
FROM   catalog.Products   AS p
JOIN   catalog.Categories AS c ON c.Id = p.CategoryId      -- JOIN alone means INNER JOIN
JOIN   catalog.Vendors    AS v ON v.Id = p.VendorId
WHERE  p.IsActive = 1;
```

| Join | Keeps |
|---|---|
| `INNER JOIN` | Rows with a match on both sides. |
| `LEFT JOIN` | All left rows, plus matches. |
| `RIGHT JOIN` | All right rows, plus matches (a mirrored `LEFT JOIN`; rare). |
| `FULL JOIN` | All rows of both sides, matched where possible. |
| `CROSS JOIN` | Every combination of left and right rows; no `ON`. |
| Self join | A table joined to itself, with two aliases. |

```sql
-- Find vendors that have no products: LEFT JOIN, then keep the rows where nothing matched.
SELECT v.Name
FROM   catalog.Vendors AS v
LEFT JOIN catalog.Products AS p ON p.VendorId = v.Id
WHERE  p.Id IS NULL;

-- Self join: pairs of products of the same vendor with the same price.
SELECT a.Name, b.Name, a.PriceAmount
FROM   catalog.Products AS a
JOIN   catalog.Products AS b ON b.VendorId = a.VendorId
                            AND b.PriceAmount = a.PriceAmount
                            AND b.Id > a.Id;                 -- each pair once, and not with itself
```

- **`ON` vs `WHERE` with a LEFT JOIN.** A condition on the right table placed in `WHERE` removes
  the unmatched rows and silently turns the LEFT JOIN into an INNER JOIN. Put it in `ON`:
  `LEFT JOIN catalog.Products AS p ON p.VendorId = v.Id AND p.IsActive = 1`.
- **Rows multiply.** The "one" side of a one-to-many is repeated on every matching row: a vendor
  with 500 products appears 500 times.
- The result is a table-shaped **result set** that exists only while the query runs; nothing is
  stored.
- Both sides of `ON` should be indexed; that is the main reason every foreign key gets an index.
- In Mercato, joins stay **inside a module** (TR-12). `catalog.Products` is not joined to
  `ordering.CartItems`; Ordering copies name and price into the cart item.

## 7. Aggregates, GROUP BY and HAVING

An aggregate function turns many rows into one value.

```sql
SELECT COUNT(*)          AS Products,        -- number of rows
       COUNT(ImageUrl)   AS WithImage,       -- number of rows where ImageUrl is not NULL
       MIN(PriceAmount)  AS Cheapest,
       MAX(PriceAmount)  AS MostExpensive,
       AVG(PriceAmount)  AS AveragePrice,
       SUM(PriceAmount)  AS SumOfPrices
FROM   catalog.Products
WHERE  IsActive = 1;
```

`GROUP BY` makes one such row **per group**:

```sql
SELECT   CategoryId, COUNT(*) AS Products, AVG(PriceAmount) AS AveragePrice
FROM     catalog.Products
WHERE    IsActive = 1                    -- filters rows, before grouping
GROUP BY CategoryId
HAVING   COUNT(*) >= 5                   -- filters groups, after grouping
ORDER BY Products DESC;
```

- **Rule:** every column in `SELECT` must either be in `GROUP BY` or be inside an aggregate.
  `SELECT CategoryId, Name, COUNT(*) ... GROUP BY CategoryId` is an error: which `Name`?
- **`WHERE` vs `HAVING`:** `WHERE` filters rows before grouping and cannot use aggregates;
  `HAVING` filters groups after grouping and usually does. Put a condition in `WHERE` whenever
  possible: fewer rows to group.
- Aggregates ignore `NULL` (except `COUNT(*)`); `AVG` over no rows is `NULL`, not 0.
- `COUNT(DISTINCT VendorId)` counts different values.
- `GROUP BY` collapses rows; it cannot return "groups that still contain their rows". That is
  why the cart is grouped by vendor in C# after loading the item rows.

```sql
-- Revenue per vendor from order items (line total = price * quantity).
SELECT   vo.VendorId, SUM(oi.UnitPriceAmount * oi.Quantity) AS Revenue
FROM     ordering.VendorOrders AS vo
JOIN     ordering.OrderItems   AS oi ON oi.VendorOrderId = vo.Id
GROUP BY vo.VendorId;
```

## 8. Subqueries

A query inside another query.

```sql
-- Scalar subquery: returns one value.
SELECT Name, PriceAmount
FROM   catalog.Products
WHERE  PriceAmount > (SELECT AVG(PriceAmount) FROM catalog.Products);

-- IN with a subquery: products of active vendors.
SELECT Name FROM catalog.Products
WHERE  VendorId IN (SELECT Id FROM catalog.Vendors WHERE IsActive = 1);

-- EXISTS: true as soon as the inner query finds one row. It refers to the outer row
-- (p.Id), which makes it a "correlated" subquery.
SELECT p.Name
FROM   catalog.Products AS p
WHERE  EXISTS (SELECT 1 FROM inventory.InventoryItems AS i
               WHERE i.ProductId = p.Id AND i.OnHand > 0);

-- NOT EXISTS: products that have no stock record at all.
SELECT p.Name
FROM   catalog.Products AS p
WHERE  NOT EXISTS (SELECT 1 FROM inventory.InventoryItems AS i WHERE i.ProductId = p.Id);

-- Derived table: a subquery in FROM, used like a table. It must have an alias.
SELECT t.CategoryId, t.Products
FROM  (SELECT CategoryId, COUNT(*) AS Products
       FROM catalog.Products GROUP BY CategoryId) AS t
WHERE  t.Products >= 5;
```

- `EXISTS` stops at the first match; it is what EF Core generates for `AnyAsync(...)`:
  `SELECT CASE WHEN EXISTS (...) THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END`.
- `SELECT 1` inside `EXISTS`: the columns do not matter, only whether a row exists.

## 9. CTE: WITH

A common table expression names a result for the rest of **one** statement. It reads top to
bottom, which is easier than nested subqueries.

```sql
WITH ProductCounts AS (
    SELECT CategoryId, COUNT(*) AS Products
    FROM   catalog.Products
    WHERE  IsActive = 1
    GROUP  BY CategoryId
)
SELECT c.Name, pc.Products
FROM   ProductCounts AS pc
JOIN   catalog.Categories AS c ON c.Id = pc.CategoryId
ORDER  BY pc.Products DESC;
```

A CTE is not stored and is not faster than a subquery; it is for readability. A CTE that refers
to itself is a recursive CTE, used for trees (a category hierarchy, an org chart).

## 10. Set operators

They combine the **rows** of two queries (a JOIN combines columns). Both queries must return the
same number of columns with compatible types.

```sql
SELECT ContactEmail FROM catalog.Vendors WHERE IsActive = 1
UNION                                          -- both results, duplicates removed
SELECT ContactEmail FROM catalog.Vendors WHERE Name LIKE 'Tech%';

SELECT ... UNION ALL SELECT ...;               -- both results, duplicates kept (faster: no de-duplication)
SELECT ... INTERSECT SELECT ...;               -- only rows that are in both
SELECT ... EXCEPT    SELECT ...;               -- rows of the first that are not in the second
```

Use `UNION ALL` unless duplicates really must go; `UNION` has to sort or hash to remove them.

## 11. CASE and NULL handling

```sql
SELECT Name,
       CASE
           WHEN PriceAmount < 20  THEN 'Budget'
           WHEN PriceAmount < 100 THEN 'Standard'
           ELSE 'Premium'
       END AS PriceBand
FROM   catalog.Products;

-- Conditional counting: one pass, several counts.
SELECT COUNT(*)                                          AS AllProducts,
       SUM(CASE WHEN IsActive = 1 THEN 1 ELSE 0 END)     AS ActiveProducts
FROM   catalog.Products;

SELECT Name, COALESCE(ImageUrl, '/img/placeholder.png') AS Image   -- first value that is not NULL
FROM   catalog.Products;

SELECT ISNULL(ImageUrl, '') ...        -- T-SQL only, two arguments; COALESCE is standard SQL
SELECT NULLIF(Reserved, 0) ...         -- NULL when the two are equal: OnHand / NULLIF(Reserved, 0) avoids divide-by-zero
```

`NULL` in arithmetic or comparison gives `NULL`: `5 + NULL` is `NULL`, `NULL = NULL` is not true.
This "three-valued logic" (true / false / unknown) is behind most surprising query results.

## 12. Window functions

An aggregate with `GROUP BY` collapses rows. A **window function** calculates over a group of
rows and **keeps every row**. The group is described by `OVER (...)`.

```sql
-- Number the products inside each category, most expensive first.
SELECT Name, CategoryId, PriceAmount,
       ROW_NUMBER() OVER (PARTITION BY CategoryId ORDER BY PriceAmount DESC) AS RankInCategory
FROM   catalog.Products;

-- The classic "top N per group": the three most expensive products of each category.
WITH Ranked AS (
    SELECT Name, CategoryId, PriceAmount,
           ROW_NUMBER() OVER (PARTITION BY CategoryId ORDER BY PriceAmount DESC) AS Rn
    FROM   catalog.Products
)
SELECT Name, CategoryId, PriceAmount FROM Ranked WHERE Rn <= 3;

-- Each product next to its category's average, and a running total of order value over time.
SELECT Name, PriceAmount, AVG(PriceAmount) OVER (PARTITION BY CategoryId) AS CategoryAverage
FROM   catalog.Products;

SELECT OrderNumber, PlacedAt, TotalAmount,
       SUM(TotalAmount) OVER (ORDER BY PlacedAt) AS RunningTotal
FROM   ordering.Orders;
```

| Function | Gives |
|---|---|
| `ROW_NUMBER()` | 1, 2, 3, 4: always different numbers. |
| `RANK()` | 1, 2, 2, 4: ties share a rank, then a gap. |
| `DENSE_RANK()` | 1, 2, 2, 3: ties share a rank, no gap. |
| `LAG(col)` / `LEAD(col)` | The value of the previous / next row. |
| `SUM / AVG / COUNT ... OVER` | The aggregate, without collapsing rows. |

`PARTITION BY` is "group by, but keep the rows"; `ORDER BY` inside `OVER` defines the order
within each partition.

## 13. Functions worth knowing

```sql
-- Text
SELECT LEN(Name), UPPER(Sku), LOWER(Name), TRIM(Name), LEFT(Sku, 2), SUBSTRING(Sku, 1, 3),
       REPLACE(Name, 'USB', 'Usb'), CONCAT(Name, ' (', Sku, ')')
FROM   catalog.Products;

-- Dates
SELECT SYSUTCDATETIME(),                              -- now, in UTC
       DATEADD(MINUTE, 15, SYSUTCDATETIME()),         -- now + 15 minutes
       DATEDIFF(DAY, PlacedAt, SYSUTCDATETIME()),     -- days since the order
       YEAR(PlacedAt), MONTH(PlacedAt),
       CAST(PlacedAt AS date)                         -- the date without the time
FROM   ordering.Orders;

-- Conversion and rounding
SELECT CAST(PriceAmount AS int), CONVERT(varchar(10), PriceAmount), ROUND(PriceAmount * 1.19, 2)
FROM   catalog.Products;
```

Function names differ between databases more than anything else in SQL (`LEN` vs `LENGTH`,
`SYSUTCDATETIME()` vs `NOW()`, `+` vs `||` for joining text).

---

# Part B – Changing data

## 14. INSERT, UPDATE, DELETE

```sql
INSERT INTO catalog.Categories (Id, Name, IsActive)
VALUES (NEWID(), 'Garden', 1);

INSERT INTO catalog.Categories (Id, Name, IsActive)          -- several rows at once
VALUES (NEWID(), 'Tools', 1), (NEWID(), 'Toys', 1);

UPDATE catalog.Products
SET    PriceAmount = PriceAmount * 0.9,                       -- several columns: comma-separated
       Name        = TRIM(Name)
WHERE  CategoryId  = @categoryId;                             -- no WHERE = every row in the table

DELETE FROM inventory.StockHolds
WHERE  ExpiresAt <= SYSUTCDATETIME();                         -- no WHERE = every row in the table
```

- **An `UPDATE` or `DELETE` without `WHERE` changes every row.** Habit in SSMS: write the
  `WHERE` first, or run it as a `SELECT` first, or wrap it in a transaction (section 15).
- `UPDATE ... FROM ... JOIN` updates a table using values from another.
- `TRUNCATE TABLE x` empties a table quickly without a `WHERE` and resets identity counters.
- `OUTPUT inserted.Id` returns values of the changed rows from the same statement.
- `MERGE` does insert-or-update ("upsert") in one statement; many teams avoid it and write an
  explicit `UPDATE` followed by an `INSERT` when no row was updated.
- Mercato never deletes business records: products and vendors are deactivated (`IsActive = 0`,
  a **soft delete**, BR-12). Queries for the shop therefore always carry `WHERE IsActive = 1`.

What EF Core sends (from the application log):

```sql
INSERT INTO [catalog].[Categories] ([Id], [IsActive], [Name]) VALUES (@p0, @p1, @p2);

UPDATE [catalog].[Products] SET [Name] = @p0 WHERE [Id] = @p1;        -- only the changed column

UPDATE [inventory].[InventoryItems] SET [OnHand] = @p0
OUTPUT INSERTED.[RowVersion]
WHERE  [Id] = @p1 AND [RowVersion] = @p2;                             -- optimistic concurrency, section 22
```

## 15. Transactions

A transaction is a group of changes treated as one unit: **all are saved, or none**.

```sql
BEGIN TRANSACTION;
    INSERT INTO ordering.Orders ...;
    UPDATE ordering.Carts SET Status = 'CheckedOut' WHERE Id = @cartId;
    UPDATE inventory.InventoryItems SET Reserved = Reserved + @quantity WHERE Id = @itemId;
COMMIT;            -- make it permanent
-- ROLLBACK;       -- or: undo everything since BEGIN
```

If the third statement fails, the first two are rolled back; there is never an order whose stock
was not reserved.

| ACID | Meaning |
|---|---|
| **A**tomicity | All or nothing. |
| **C**onsistency | Constraints hold before and after. |
| **I**solation | Others do not see half-finished changes. |
| **D**urability | After `COMMIT` the changes survive a crash. |

- Every single statement is its own transaction when none is opened (autocommit).
- EF Core: one `SaveChangesAsync` wraps all pending changes in a transaction. That is why a
  handler changes several aggregates and saves once (ADR-029), and why the cart item and its
  stock hold are stored together.
- Safe experimenting in SSMS: `BEGIN TRANSACTION; UPDATE ...; SELECT ...; ROLLBACK;`
- Keep transactions short: they hold locks, and others wait.

| Isolation level | Prevents | Note |
|---|---|---|
| Read uncommitted | Nothing: sees uncommitted data ("dirty reads") | `WITH (NOLOCK)`; results can be wrong. |
| Read committed | Dirty reads | SQL Server's default. |
| Repeatable read | + a row changing between two reads | |
| Serializable | + new rows appearing ("phantoms") | Safest, most blocking. |
| Snapshot | Readers see a consistent version without blocking writers | Uses row versions in tempdb. |

A **deadlock** is two transactions each waiting for a lock the other holds; SQL Server kills one
(error 1205) and the application retries it.

From `LearningProcess.md` section 10.6.

---

# Part C – Defining structure

## 16. Tables, data types and constraints

```sql
CREATE TABLE catalog.Products (
    Id            UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    VendorId      UNIQUEIDENTIFIER NOT NULL,
    CategoryId    UNIQUEIDENTIFIER NOT NULL,
    Name          NVARCHAR(200)    NOT NULL,
    Description   NVARCHAR(2000)   NOT NULL,
    Sku           NVARCHAR(50)     NOT NULL,
    ImageUrl      NVARCHAR(2048)   NULL,
    IsActive      BIT              NOT NULL DEFAULT 1,
    PriceAmount   DECIMAL(18,2)    NOT NULL CHECK (PriceAmount > 0),
    PriceCurrency NCHAR(3)         NOT NULL,
    CONSTRAINT FK_Products_Vendors_VendorId
        FOREIGN KEY (VendorId)   REFERENCES catalog.Vendors(Id)    ON DELETE NO ACTION,
    CONSTRAINT FK_Products_Categories_CategoryId
        FOREIGN KEY (CategoryId) REFERENCES catalog.Categories(Id) ON DELETE NO ACTION
);

ALTER TABLE catalog.Products ADD Weight DECIMAL(9,3) NULL;       -- add a column
ALTER TABLE catalog.Products ALTER COLUMN Name NVARCHAR(300) NOT NULL;
ALTER TABLE catalog.Products DROP COLUMN Weight;
DROP TABLE catalog.Products;                                     -- the table and all its data
```

(The `DEFAULT` and `CHECK` are shown for illustration; in Mercato those two rules live in the
domain classes.)

| Constraint | Guarantees |
|---|---|
| `NOT NULL` | The column always has a value. |
| `PRIMARY KEY` | Identifies the row: unique and not null. One per table. |
| `FOREIGN KEY` | The value exists as a key in another table (section 18). |
| `UNIQUE` | No two rows share the value(s). |
| `CHECK` | A condition every row must satisfy. |
| `DEFAULT` | The value used when an insert does not give one. |

| Type | For | In Mercato |
|---|---|---|
| `UNIQUEIDENTIFIER` | A GUID | All ids (version 7, time-ordered, TR-45). |
| `INT`, `BIGINT` | Whole numbers | `OnHand`, `Quantity`. |
| `DECIMAL(18,2)` | Exact numbers | Money. Never `FLOAT` for money: it cannot store 0.1 exactly. |
| `NVARCHAR(n)` | Unicode text of varying length | Names, e-mails. `VARCHAR` is non-Unicode. |
| `NCHAR(3)` | Text of fixed length | Currency codes. |
| `BIT` | True / false | `IsActive`. |
| `DATETIMEOFFSET` | Date, time and UTC offset | All timestamps (ADR-019). |
| `ROWVERSION` | A number the database changes on every update of the row | Concurrency token (section 22). |

`N'Active'` is a Unicode text literal; that is why EF Core's SQL shows `[Status] = N'Active'`.

In Mercato nobody writes this DDL by hand: EF Core **migrations** generate it from the
configuration classes, and the migration files are the versioned history of the schema.

## 17. Schemas

`catalog` in `catalog.Products` is a **schema**: a named folder inside the database.

```
Server  →  Database (mercato)  →  Schema (catalog)  →  Table (Products)  →  Columns and rows
```

Without one, SQL Server uses the default schema `dbo`. Mercato has one schema per module
(TR-41): `catalog`, `inventory`, `ordering`, `payments`, `shipping`, `notifications` and, since
Phase 4, `identity`. It shows
which module owns a table, and extracting a module later is a schema move. Naming trap: in the
SQL standard "catalog" can mean the database itself; here it is only the name of one schema.

From `LearningProcess.md` section 11.1.

## 18. Foreign keys and what a delete does

A foreign key says: every `Products.VendorId` must exist as a `Vendors.Id`. The database rejects
a product pointing at a vendor that does not exist. This guarantee is called **referential
integrity**.

| `ON DELETE` | Deleting a parent that still has children | Use when |
|---|---|---|
| `NO ACTION` (EF: `Restrict`) | Fails (error 547) | Between aggregates: never lose data silently. |
| `CASCADE` | Deletes the children too | The child has no meaning without the parent. |
| `SET NULL` | Keeps the children, clears their link | The link is optional (nullable column). |

Rule of thumb in Mercato: **inside an aggregate, cascade** (`Cart` → `CartItem`,
`InventoryItem` → `StockHold`, `Order` → `VendorOrder` → `OrderItem`); **between aggregates,
restrict** (`Product` → `Vendor`, `Product` → `Category`); **across modules, no foreign key at
all** (TR-12).

EF Core's default for a required foreign key is `Cascade`, so the `Restrict` on products is
written explicitly: it is the safety net against a buggy query or a manual delete in SSMS.

**An id without a foreign key.** `Orders.CustomerId` and `CartItems.ProductId` point into another
module, so they are plain GUID columns; the database would accept any value, and the application
keeps them correct. A foreign key there would tie two modules together and block moving one of
them to its own database. Such a column gets a hand-written index, because EF Core creates one
automatically only for real foreign keys.

From `LearningProcess.md` sections 4.2-4.4 and 11.3.

## 19. Join tables: many-to-many

A column cannot hold a list, so a many-to-many relationship needs a third table with one row per
link. Mercato has one real join table since Phase 4, `identity.UserRoles` (section 28). The
catalog has none (a product has exactly one category); if a product could have several:

```sql
CREATE TABLE catalog.ProductCategories (
    ProductId  UNIQUEIDENTIFIER NOT NULL REFERENCES catalog.Products(Id)   ON DELETE CASCADE,
    CategoryId UNIQUEIDENTIFIER NOT NULL REFERENCES catalog.Categories(Id) ON DELETE CASCADE,
    PRIMARY KEY (ProductId, CategoryId)          -- composite key: the same link cannot exist twice
);

SELECT c.Name                                    -- the categories of one product
FROM   catalog.ProductCategories AS pc
JOIN   catalog.Categories AS c ON c.Id = pc.CategoryId
WHERE  pc.ProductId = @productId;
```

| Relationship | Stored as |
|---|---|
| One-to-many (vendor → products) | A foreign key column on the "many" side. |
| Many-to-many (products ↔ categories) | A join table with two foreign keys. |
| One-to-one (order → payment) | A foreign key with a unique index. |

From `LearningProcess.md` section 4.6.

## 20. Views, stored procedures, variables

```sql
CREATE VIEW catalog.ActiveProductsWithCategory AS       -- a stored QUERY, not stored data
SELECT p.Id, p.Name, p.PriceAmount, c.Name AS Category
FROM   catalog.Products AS p
JOIN   catalog.Categories AS c ON c.Id = p.CategoryId
WHERE  p.IsActive = 1;

SELECT * FROM catalog.ActiveProductsWithCategory WHERE Category = 'Garden';   -- used like a table

DECLARE @vendorId UNIQUEIDENTIFIER = '...';             -- a variable (T-SQL)
SELECT Name FROM catalog.Products WHERE VendorId = @vendorId;

CREATE PROCEDURE inventory.ReleaseExpiredHolds          -- a stored procedure: named SQL with parameters
    @now DATETIMEOFFSET
AS
BEGIN
    DELETE FROM inventory.StockHolds WHERE ExpiresAt <= @now;
END;

EXEC inventory.ReleaseExpiredHolds @now = '2026-12-01T10:00:00+00:00';
```

- A view re-runs its query every time; it stores nothing.
- Mercato uses no stored procedures: the business rules live in the domain classes, where they
  can be tested and versioned with the code. Stored procedures put logic in the database, which
  is harder to test and ties the application to one database product.

---

# Part D – Performance and correctness

## 21. Indexes

An index is a separate, **sorted** copy of one or more columns, each entry pointing back to its
row: the index at the back of a book, or a phone book sorted by surname.

```sql
CREATE INDEX IX_Products_CategoryId ON catalog.Products (CategoryId);

CREATE UNIQUE INDEX IX_Products_VendorId_Sku ON catalog.Products (VendorId, Sku);   -- composite + unique

CREATE UNIQUE INDEX IX_Carts_CustomerId ON ordering.Carts (CustomerId)
WHERE [Status] = 'Active';                                                          -- filtered

CREATE INDEX IX_Products_CategoryId_Covering ON catalog.Products (CategoryId)
INCLUDE (Name, PriceAmount);                                                        -- covering

DROP INDEX IX_Products_CategoryId ON catalog.Products;
```

**Scan vs seek.** `WHERE CategoryId = @id` on 1,000,000 rows without an index reads every row
(**table scan**). With the index, SQL Server jumps to where that category starts and reads only
the matches (**index seek**): about 3-4 page reads through the B-tree instead of thousands.

**An index helps only queries on its own columns.** `WHERE Name = 'Winch'` gets no help from an
index on `CategoryId`.

**Composite index and the leftmost-column rule.** `(VendorId, Sku)` is sorted by vendor, then by
SKU within each vendor, like surname then first name.

```sql
WHERE VendorId = @a AND Sku = 'PK-200'   -- seek: both columns ("Miller, Anna")
WHERE VendorId = @a                      -- seek: first column only ("all Millers")
WHERE Sku = 'PK-200'                     -- scan: second column only ("all Annas")
```

**Unique index = index + rule.** The database rejects a second row with the same value(s)
(error 2601). It is the only safe way to enforce uniqueness: a check in application code races
when two requests insert at the same moment.

| Index | Rule it enforces in Mercato |
|---|---|
| `Products (VendorId, Sku)` unique | A vendor cannot have the same SKU twice. |
| `Carts (CustomerId)` unique, filtered on `Status = 'Active'` | One active cart per customer; checked-out carts can pile up. |
| `InventoryItems (ProductId)` unique | One stock record per product. |
| `Payments (OrderId)` unique | One payment per order (ADR-021). |
| `Orders (OrderNumber)` unique | No two orders share a number. |

**Clustered vs non-clustered.** The primary key is the **clustered** index: the table rows
themselves are stored sorted by it, so `WHERE Id = @id` is always fast. A table has one
clustered index. All others are **non-clustered**: separate sorted lists pointing back to the
rows. Version-7 GUIDs are time-ordered, so new rows append at the end; random GUIDs would insert
all over the clustered index and fragment it (TR-45).

**Covering index.** If an index contains every column a query needs (key columns plus
`INCLUDE`), the query is answered from the index alone and never touches the table.

**The cost.** Every index must stay sorted, so each insert and update writes the row **and**
every affected index. Indexes make reads faster and writes slower, and use disk space. Index
the columns used in `WHERE`, `JOIN ... ON` and `ORDER BY`.

**What defeats an index** (the condition is not "SARGable"):

```sql
WHERE Name LIKE '%hub%'            -- leading wildcard: nothing to seek to
WHERE YEAR(PlacedAt) = 2026        -- a function on the column: every row must be calculated
WHERE PlacedAt >= '2026-01-01' AND PlacedAt < '2027-01-01'     -- the same question, index-friendly
```

**See it in SSMS:** `SET STATISTICS IO ON;` and compare "logical reads"; turn on *Include Actual
Execution Plan* (Ctrl+M) and look for *Index Seek* versus *Scan*. The difference only shows with
many rows.

From `LearningProcess.md` sections 4.5 and 5.

## 22. Concurrency: two requests, one row

Each request works on its own copy of a row; the database is the only thing they share.

**The lost update:**

```
Time   Ana's request                 Bob's request                 Database row
1      reads: available = 1                                        1
2                                    reads: available = 1          1
3      holds 1 → saves                                             0
4                                    holds 1 → saves               0   ← two holds on one unit
```

**Optimistic concurrency with `rowversion`.** SQL Server changes a `rowversion` column on every
update of the row. The application sends back the value it read:

```sql
UPDATE inventory.InventoryItems
SET    ...
WHERE  Id = @id AND RowVersion = @versionIRead;    -- only if nobody changed it since I read it
```

Ana's update matches and changes 1 row. Bob's matches 0 rows; EF Core sees that and throws
`DbUpdateConcurrencyException`; the application reloads, checks again and tells Bob "out of
stock".

| | Optimistic | Pessimistic |
|---|---|---|
| Idea | Read freely; detect a conflict when saving | Lock the row when reading; others wait |
| SQL | `WHERE RowVersion = @v` | `SELECT ... WITH (UPDLOCK, ROWLOCK)` in a transaction |
| Good when | Conflicts are rare | Conflicts are frequent |
| Risk | Retries | Blocking, deadlocks |

**The atomic update:** check and change in one statement, so there is no gap between them.

```sql
UPDATE inventory.InventoryItems
SET    Reserved = Reserved + @quantity
WHERE  Id = @id AND OnHand - Reserved >= @quantity;
-- 1 row affected = success; 0 rows = not enough stock
```

**Three tools, all in the database:** `rowversion` for "do not overwrite my change", unique
indexes for "this must exist only once", transactions for "all or nothing". A check in
application code alone ("is stock available?") is never enough when two requests race, because
the data can change between the read and the write.

**What the application does with a refusal (Mercato, ADR-033).** The database only says no;
the application turns that into an answer.

| SQL Server | EF Core exception | Application exception | Then |
|---|---|---|---|
| `UPDATE` / `DELETE` with `WHERE RowVersion = @read` matched 0 rows | `DbUpdateConcurrencyException` | `ConcurrencyConflictException` | The use case is run again on fresh data, at most 3 times; then 409. |
| Error 2601 (duplicate key in a unique index) or 2627 (unique constraint) | `DbUpdateException` | `DuplicateException` | 409. |
| Error 547 (foreign key or check constraint) | `DbUpdateException` | none | 500: a bug, validation should have prevented it. |
| Error 1205 (deadlock victim) | `SqlException` | none yet | Would be retried like a conflict. |

To move a row's `rowversion` by hand while testing: `UPDATE inventory.InventoryItems SET OnHand
= OnHand WHERE ProductId = @id;` writes the same value back, and the version still changes.

From `LearningProcess.md` sections 10 and 20.5.

## 23. Parameters and SQL injection

```sql
-- Dangerous: user input pasted into the SQL text.
"SELECT * FROM catalog.Products WHERE Name = '" + userInput + "'"
-- userInput =  x'; DROP TABLE catalog.Products; --   → the input becomes part of the command

-- Safe: the value travels separately from the command.
SELECT * FROM catalog.Products WHERE Name = @name;
```

With a parameter the database receives the command and the value separately; the value can
never be executed. EF Core parameterises every value (`@p0`, `@productId` in the log) and shows
them as `'?'` so that data does not leak into logs. Parameters also let SQL Server reuse the
cached execution plan for the statement.

From `LearningProcess.md` section 15.5.

## 24. Reading the SQL that EF Core generates

**A repository load with `Include`** (`Carts.Include(cart => cart.Items).FirstOrDefaultAsync(...)`):

```sql
SELECT [c1].[Id], [c1].[CustomerId], [c1].[Status], [c0].[Id], [c0].[CartId], [c0].[HoldExpiresAt], ...
FROM (
    SELECT TOP(1) [c].[Id], [c].[CustomerId], [c].[Status]
    FROM [ordering].[Carts] AS [c]
    WHERE [c].[CustomerId] = @customerId AND [c].[Status] = N'Active'
) AS [c1]
LEFT JOIN [ordering].[CartItems] AS [c0] ON [c1].[Id] = [c0].[CartId]
ORDER BY [c1].[Id]
```

| Part | Why |
|---|---|
| Inner query with `TOP(1)` | Find the one cart first (`FirstOrDefault`), as a derived table. Without it `TOP(1)` would apply to the joined rows and return the cart with a single item. |
| `N'Active'` | The enum is stored as text (ADR-020). |
| `LEFT JOIN` | The `Include`. Left, because a cart without items must still come back. |
| All columns of both tables | A repository loads the whole aggregate. |
| `ORDER BY [c1].[Id]` | Lets EF Core build each parent with its children in one pass. |

The result repeats the cart on every item row; EF Core creates one `Cart` object and fills its
items. Including several collections at once multiplies rows ("cartesian explosion");
`AsSplitQuery()` sends one query per collection instead.

**A query port with a projection** (`Where(...).Select(p => new ProductDto(...))`):

```sql
SELECT TOP(1) [p].[Id], [p].[VendorId], [p].[CategoryId], [p].[Name], ...
FROM [catalog].[Products] AS [p]
WHERE [p].[Id] = @productId AND [p].[IsActive] = CAST(1 AS bit)
```

Only the DTO's columns, nothing tracked.

| C# (LINQ) | SQL |
|---|---|
| `Where(p => p.IsActive)` | `WHERE [p].[IsActive] = CAST(1 AS bit)` |
| `Select(p => new Dto(p.Id, p.Name))` | The column list |
| `OrderBy(...).ThenBy(...)` | `ORDER BY a, b` |
| `FirstOrDefaultAsync()` | `TOP(1)` |
| `Skip(40).Take(20)` | `OFFSET 40 ROWS FETCH NEXT 20 ROWS ONLY` |
| `CountAsync()` | `SELECT COUNT(*)` |
| `AnyAsync(...)` | `SELECT CASE WHEN EXISTS (...)` |
| `name.Contains(text)` | `LIKE '%' + @text + '%'` (escaped) |
| `Include(c => c.Items)` | `LEFT JOIN` |
| `GroupBy(...).Select(g => new { g.Key, Count = g.Count() })` | `GROUP BY ... COUNT(*)` |

What to look for in generated SQL: a missing `WHERE` (a whole table loaded), `SELECT` of columns
nobody uses, and **N+1**: a loop that sends one query per item instead of one join.

**Seen in Phase 3: more shapes of generated SQL.**

| C# | SQL | Where |
|---|---|---|
| `Include(o => o.VendorOrders).ThenInclude(v => v.Items)` | Two `LEFT JOIN`s, one per level | Order detail |
| `Select(o => new Dto(..., o.VendorOrders.Count))` | `(SELECT COUNT(*) FROM [ordering].[VendorOrders] AS [v] WHERE [o].[Id] = [v].[OrderId])` in the column list | Order list |
| `FirstOrDefaultAsync(o => o.VendorOrders.Any(v => v.Id == id))` | `WHERE EXISTS (SELECT 1 FROM [ordering].[VendorOrders] ... )` | Load an order by a child's id |
| One `SaveChangesAsync` after changing several aggregates | One batch with many statements, one transaction | Checkout |

```sql
UPDATE [inventory].[InventoryItems] SET [Reserved] = @p2, [Version] = @p3
OUTPUT INSERTED.[RowVersion]                     -- hands back the new row version in the same statement
WHERE [Id] = @p4 AND [RowVersion] = @p5;         -- 0 rows returned = someone else changed the row

DELETE FROM [inventory].[StockHolds]
OUTPUT 1                                         -- "a row was affected"; no row back = conflict
WHERE [Id] = @p31;

INSERT INTO [ordering].[VendorOrders] ([Id], [OrderId], [Status], [VendorId])
VALUES (@p33, @p34, @p35, @p36),                 -- several rows in one INSERT
       (@p37, @p38, @p39, @p40);
```

`OUTPUT` returns values of the rows a statement changed (`INSERTED.` for new values, `DELETED.`
for old ones). EF Core uses it to learn generated values and to detect concurrency conflicts
without a second query.

From `LearningProcess.md` sections 12, 15.5, 18 and 21.

## 25. Normalisation in one page

Normalising means storing each fact once.

| Form | Rule | Violation | Fix |
|---|---|---|---|
| 1NF | One value per cell | `Categories = 'Garden, Tools'` in a product row | A join table (section 19). |
| 2NF | Every column depends on the whole key | In a table keyed by (OrderId, ProductId): `CustomerId` depends only on `OrderId` | Move it to `Orders`. |
| 3NF | Columns depend on the key, not on each other | `Products.CategoryName` next to `CategoryId` | Keep the name only in `Categories`. |

**Denormalising on purpose** is copying a fact for a reason. `OrderItems.ProductName` and
`UnitPriceAmount` are copies of product data, deliberately: an order must show what was bought
at the price paid, even after the product is renamed or repriced (BR-04). The same copies in
`CartItems` let the Ordering module work without reading the Catalog (TR-12).

## 26. Interview questions, short answers

| Question | Answer |
|---|---|
| `WHERE` vs `HAVING`? | `WHERE` filters rows before grouping; `HAVING` filters groups after it and can use aggregates. |
| `INNER` vs `LEFT JOIN`? | Inner keeps only matched rows; left keeps every left row, with `NULL` where nothing matches. |
| `UNION` vs `UNION ALL`? | `UNION` removes duplicates (extra work); `UNION ALL` keeps them. |
| `DELETE` vs `TRUNCATE` vs `DROP`? | Delete rows (with `WHERE`, logged per row); empty the table quickly; remove the table itself. |
| Primary key vs unique index? | Both forbid duplicates; a table has one primary key, it cannot be `NULL`, and it is the clustered index by default. |
| Clustered vs non-clustered index? | Clustered is the table itself in sorted order (one per table); non-clustered is a separate sorted list pointing to rows. |
| Why not index every column? | Each index slows writes and uses space; index what is filtered, joined and sorted on. |
| What is a covering index? | One that contains all columns a query needs, so the table is not read. |
| What is a transaction? ACID? | Changes saved all or nothing; atomic, consistent, isolated, durable. |
| Optimistic vs pessimistic locking? | Detect conflicts at save time with a version column, or lock rows up front. |
| What is a deadlock? | Two transactions waiting on each other's locks; the database kills one, the application retries. |
| How do you prevent SQL injection? | Parameters; never build SQL by concatenating input. |
| `COUNT(*)` vs `COUNT(col)`? | All rows vs rows where the column is not `NULL`. |
| Why is `NULL = NULL` not true? | `NULL` means unknown; use `IS NULL`. |
| What is the N+1 problem? | One query for a list and then one more per item; fix with a join or a projection. |
| Subquery vs join vs CTE? | Often equivalent; a join to combine columns, `EXISTS` to test for a match, a CTE for readability. |
| `ROW_NUMBER` vs `RANK` vs `DENSE_RANK`? | 1,2,3,4 vs 1,2,2,4 vs 1,2,2,3. |
| How do you page results? | `ORDER BY` a complete key plus `OFFSET/FETCH`; keyset paging for deep pages. |
| Normalise or denormalise? | Normalise by default so each fact is stored once; copy deliberately for history (order prices) or read speed. |
| Why soft delete? | History and references stay intact; the cost is `WHERE IsActive = 1` on every read. |

## 27. Keyword cheat sheet

| Keyword | Meaning |
|---|---|
| `SELECT` / `FROM` | Which columns / from which table. |
| `AS` | Gives a column or table an alias. |
| `DISTINCT` | Removes duplicate rows from the result. |
| `WHERE` | Filters rows. |
| `AND` `OR` `NOT` | Combine conditions. |
| `IN` `BETWEEN` `LIKE` `IS NULL` | List, range, pattern and null tests. |
| `JOIN ... ON` | Combines tables; `ON` is the matching rule. |
| `INNER` `LEFT` `RIGHT` `FULL` `CROSS` | Which unmatched rows a join keeps. |
| `GROUP BY` | Collapses rows into groups. |
| `HAVING` | Filters groups. |
| `COUNT` `SUM` `AVG` `MIN` `MAX` | Aggregate functions. |
| `ORDER BY ... ASC / DESC` | Sorts the result. |
| `TOP (n)` | The first n rows (SQL Server). |
| `OFFSET n ROWS FETCH NEXT m ROWS ONLY` | Skip n rows, return m: paging. |
| `EXISTS` | True when a subquery returns at least one row. |
| `WITH name AS (...)` | Common table expression: a named result for one statement. |
| `UNION` `UNION ALL` `INTERSECT` `EXCEPT` | Combine the rows of two queries. |
| `CASE WHEN ... THEN ... ELSE ... END` | A conditional value. |
| `COALESCE` | The first value that is not `NULL`. |
| `OVER (PARTITION BY ... ORDER BY ...)` | Window: calculate over a group and keep the rows. |
| `INSERT INTO ... VALUES` | Adds rows. |
| `UPDATE ... SET ... WHERE` | Changes rows. |
| `DELETE FROM ... WHERE` | Removes rows. |
| `BEGIN TRANSACTION` `COMMIT` `ROLLBACK` | Start, confirm, undo a transaction. |
| `CREATE` `ALTER` `DROP` | Make, change, remove a table, index, view or schema. |
| `PRIMARY KEY` `FOREIGN KEY` `UNIQUE` `CHECK` `DEFAULT` `NOT NULL` | Constraints. |
| `INDEX` | A sorted lookup structure on columns. |
| `VIEW` | A stored query, used like a table. |

---

# Part E – Added with later phases

## 28. The identity tables (Phase 4)

ASP.NET Core Identity brought seven tables, created by the migration `AddIdentity` in the new
schema `identity`. Three are used in V1:

```sql
CREATE TABLE [identity].[Users] (
    Id                 UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,   -- created in code (Guid v7)
    VendorId           UNIQUEIDENTIFIER NULL,                   -- ours; no foreign key (other module)
    UserName           NVARCHAR(256) NULL,
    NormalizedUserName NVARCHAR(256) NULL,                      -- upper-case copy, see below
    Email              NVARCHAR(256) NULL,
    NormalizedEmail    NVARCHAR(256) NULL,
    PasswordHash       NVARCHAR(MAX) NULL,
    ...                                                         -- stamps, lockout, flags
);
CREATE TABLE [identity].[Roles] (Id UNIQUEIDENTIFIER PRIMARY KEY, Name NVARCHAR(256), NormalizedName NVARCHAR(256), ...);
CREATE TABLE [identity].[UserRoles] (
    UserId UNIQUEIDENTIFIER NOT NULL REFERENCES [identity].[Users](Id) ON DELETE CASCADE,
    RoleId UNIQUEIDENTIFIER NOT NULL REFERENCES [identity].[Roles](Id) ON DELETE CASCADE,
    PRIMARY KEY (UserId, RoleId)
);
```

`identity` must be written in square brackets: `IDENTITY` is a T-SQL keyword (the
auto-increment property of a column), so `[identity].[Users]` is the safe spelling.

### 28.1 A real join table

`UserRoles` is the many-to-many table of section 19: one row per link, a **composite primary
key** so the same link cannot exist twice, and two foreign keys that cascade (a link has no
meaning without its user or its role). Identity allows several roles per user; Mercato's rule
"one role per user" (BR-01) is enforced by the application, not by this table.

```sql
-- Every user with their role
SELECT u.Email, r.Name AS Role, u.VendorId
FROM   [identity].[Users]     AS u
JOIN   [identity].[UserRoles] AS ur ON ur.UserId = u.Id
JOIN   [identity].[Roles]     AS r  ON r.Id = ur.RoleId
ORDER BY r.Name, u.Email;

-- How many users per role, including roles nobody has yet
SELECT r.Name, COUNT(ur.UserId) AS Users
FROM   [identity].[Roles] AS r
LEFT JOIN [identity].[UserRoles] AS ur ON ur.RoleId = r.Id
GROUP BY r.Name;

-- The users of one vendor: a join across modules works in SQL even without a foreign key
SELECT v.Name AS Vendor, u.Email
FROM   [identity].[Users] AS u
JOIN   catalog.Vendors    AS v ON v.Id = u.VendorId;
```

The last query is fine for looking around in SSMS. Application code does not join across
modules (TR-12); it would stop working the day the module moves to its own database.

### 28.2 Normalised columns and filtered unique indexes

```sql
CREATE UNIQUE INDEX UserNameIndex ON [identity].[Users] (NormalizedUserName) WHERE NormalizedUserName IS NOT NULL;
CREATE        INDEX EmailIndex    ON [identity].[Users] (NormalizedEmail);
CREATE UNIQUE INDEX RoleNameIndex ON [identity].[Roles] (NormalizedName)     WHERE NormalizedName IS NOT NULL;
```

| Observation | Explanation |
|---|---|
| Two columns for one value (`Email`, `NormalizedEmail`) | The application stores an upper-case copy and searches by it: `WHERE NormalizedEmail = 'ANA@X.COM'`. The comparison is then case-insensitive whatever the collation of the database is, and it can use the index. `WHERE UPPER(Email) = ...` could not: a function on the column hides it from the index. |
| `WHERE ... IS NOT NULL` on the unique indexes | A **filtered** index, the same feature as "one active cart per customer" (section 21). SQL Server treats `NULL` as a value in a unique index, so without the filter only one row could have no user name. |
| `EmailIndex` is not unique | Identity checks unique e-mails in code, and only when that option is switched on. The user name is what the database guarantees. |
| `NVARCHAR(256)` for names, `NVARCHAR(MAX)` for `PasswordHash` | A `MAX` column cannot be an index key; searchable columns get a length, columns that are only read do not need one. |

### 28.3 Two kinds of keys in one schema

| Table | Key | Created by |
|---|---|---|
| `Users`, `Roles` | `UNIQUEIDENTIFIER` | The application (Guid version 7, TR-45) |
| `UserRoles` | Composite (`UserId`, `RoleId`) | – |
| `UserClaims`, `RoleClaims` | `INT IDENTITY(1,1)` | The database, counting up |

`IDENTITY(1,1)` is SQL Server's auto-increment: start at 1, add 1 per row. The application
learns the value only after the insert. Mercato's own tables avoid that (the id is known
before saving, which a cart needs for its stock hold); these two tables are Identity's design.

### 28.4 What a migration of a library looks like

The migration starts with `EnsureSchema("identity")` (`CREATE SCHEMA` if it is missing), creates
parents before children (`Roles`, `Users`, then the tables that reference them) and its `Down`
method drops them in the opposite order. No existing table is altered: nothing in `catalog` or
`ordering` has a foreign key into `identity`.

From `LearningProcess.md` section 23; the security side is in `AuthLearning.md` section 10.
