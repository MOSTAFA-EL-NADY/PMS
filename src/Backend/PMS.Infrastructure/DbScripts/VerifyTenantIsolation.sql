-- Verifies that tenant isolation is enforced by the DATABASE, not just by EF query filters.
--
-- Run this against a real PostgreSQL instance. The integration test suite uses EF Core InMemory,
-- which enforces neither foreign keys nor unique indexes, so it CANNOT cover any of this.
--
--   psql -h localhost -U postgres -d pms -f VerifyTenantIsolation.sql
--
-- Expect: section 1 lists 17 composite FKs, section 2 reports 0 rows everywhere,
-- and section 3 raises a foreign-key violation (that failure is the PASS).

\echo '== 1. Composite foreign keys (each should span TenantID + the FK column) =='
SELECT con.conname AS constraint_name, COUNT(*) AS column_count
FROM pg_constraint con
JOIN unnest(con.conkey) AS k(attnum) ON true
JOIN pg_attribute a ON a.attrelid = con.conrelid AND a.attnum = k.attnum
WHERE con.contype = 'f'
GROUP BY con.conname
HAVING COUNT(*) > 1
ORDER BY con.conname;

\echo ''
\echo '== 2. Existing cross-tenant rows (every count must be 0) =='
SELECT 'ProductVariants -> Products' AS relationship, COUNT(*) AS violations
FROM "ProductVariants" c JOIN "Products" p ON p."Id" = c."ProductId"
WHERE c."TenantID" <> p."TenantID"
UNION ALL SELECT 'Products -> Categories', COUNT(*)
FROM "Products" c JOIN "Categories" p ON p."Id" = c."CategoryId"
WHERE c."TenantID" <> p."TenantID"
UNION ALL SELECT 'InventoryStock -> ProductVariants', COUNT(*)
FROM "InventoryStock" c JOIN "ProductVariants" p ON p."Id" = c."VariantId"
WHERE c."TenantID" <> p."TenantID"
UNION ALL SELECT 'InventoryStock -> Stores', COUNT(*)
FROM "InventoryStock" c JOIN "Stores" p ON p."Id" = c."StoreId"
WHERE c."TenantID" <> p."TenantID"
UNION ALL SELECT 'StockTransferLines -> StockTransfers', COUNT(*)
FROM "StockTransferLines" c JOIN "StockTransfers" p ON p."Id" = c."TransferId"
WHERE c."TenantID" <> p."TenantID"
UNION ALL SELECT 'Users -> Roles', COUNT(*)
FROM "Users" c JOIN "Roles" p ON p."Id" = c."RoleId"
WHERE c."TenantID" <> p."TenantID";

\echo ''
\echo '== 3. Attempt a cross-tenant write (a foreign-key violation here means PASS) =='
BEGIN;
INSERT INTO "ProductVariants"
    ("Id", "TenantID", "ProductId", "Sku", "CostPrice", "SellingPrice", "IsPrimary", "IsActive", "CreatedAt")
SELECT
    gen_random_uuid(),
    gen_random_uuid(),          -- a tenant that does not own the product below
    p."Id",
    'CROSS-TENANT-PROBE',
    1, 1, false, true, now()
FROM "Products" p
LIMIT 1;
ROLLBACK;
