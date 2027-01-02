-- Database logins for production: the shops API and the platform admin API each get their own,
-- with only the rights they need (docs/admin-app-plan.md, section 5). Dev and CI may keep one login.
--
-- Run it as the owner of the tables (the login that runs the migrations), once when setting up and
-- again after every deploy that adds tables (new tables get no rights until it runs):
--
--   psql -h <host> -U <owner> -d <database> -v app_role=pms_app -v admin_role=pms_admin -f scripts/db/roles.sql
--
-- It makes the two logins if they don't exist, without a password. Give each one with
--   \password pms_app   and   \password pms_admin
-- and put them in the two APIs' connection strings (ConnectionStrings__Postgres).
\set ON_ERROR_STOP on

SELECT format('CREATE ROLE %I LOGIN', :'app_role')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'app_role') \gexec
SELECT format('CREATE ROLE %I LOGIN', :'admin_role')
WHERE NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = :'admin_role') \gexec

SELECT format('GRANT CONNECT ON DATABASE %I TO %I, %I', current_database(), :'app_role', :'admin_role') \gexec
GRANT USAGE ON SCHEMA public TO :"app_role", :"admin_role";

-- The shops API: everything in the shops' tables; the migrations history read-only.
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO :"app_role";
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO :"app_role";
REVOKE INSERT, UPDATE, DELETE ON "__EFMigrationsHistory" FROM :"app_role";
-- ... and nothing of the platform admin's, but the admins' emails (one email, one account anywhere).
REVOKE ALL ON "PlatformAdmins", "PlatformAuditLog", "PlatformTenantNotes", "PlatformNotices" FROM :"app_role";
GRANT SELECT ("Email") ON "PlatformAdmins" TO :"app_role";
-- Subscriptions: the shops read their plan, the platform settings and their own subscription, and
-- registration makes the trial; only the admin changes them (a shop can't extend itself).
REVOKE INSERT, UPDATE, DELETE ON "Plans", "PlatformSettings" FROM :"app_role";
REVOKE UPDATE, DELETE ON "TenantSubscriptions" FROM :"app_role";
-- Payments: a shop reports one ("I paid") and reads its own; only the admin confirms or rejects it.
REVOKE UPDATE, DELETE ON "SubscriptionPayments" FROM :"app_role";

-- The admin API: reads everything (its statistics), writes its own tables ...
GRANT SELECT ON ALL TABLES IN SCHEMA public TO :"admin_role";
REVOKE ALL ON "__EFMigrationsHistory" FROM :"admin_role";
GRANT SELECT ON "__EFMigrationsHistory" TO :"admin_role";
GRANT INSERT, UPDATE ON "PlatformAdmins" TO :"admin_role";
GRANT INSERT ON "PlatformTenantNotes" TO :"admin_role";
-- The emails it sent once (reminders, "a payment is waiting"): added, never changed.
GRANT INSERT ON "PlatformNotices" TO :"admin_role";
-- The audit log is append-only for the admin: no UPDATE, no DELETE.
GRANT INSERT ON "PlatformAuditLog" TO :"admin_role";
-- ... and, of the shops' data, only what suspending a shop, turning a user off and sending a
-- password link change (column by column, so it can't touch anything else in those rows).
GRANT UPDATE ("IsActive", "SuspendedAt", "SuspendReasonCode", "UpdatedAt") ON "Tenants" TO :"admin_role";
GRANT UPDATE ("IsActive", "UpdatedAt") ON "Users" TO :"admin_role";
GRANT INSERT ON "PasswordResetTokens" TO :"admin_role";
GRANT UPDATE ("RevokedAt", "UpdatedAt") ON "PasswordResetTokens" TO :"admin_role";
-- ... and subscriptions: a shop's plan, cycle and dates (never deleted), the plans' names and prices
-- (new plans come with a migration), and the platform settings.
GRANT INSERT, UPDATE ON "TenantSubscriptions" TO :"admin_role";
GRANT UPDATE ON "Plans" TO :"admin_role";
GRANT INSERT, UPDATE ON "PlatformSettings" TO :"admin_role";
-- ... and payments: confirm, reject, record one (never deleted).
GRANT INSERT, UPDATE ON "SubscriptionPayments" TO :"admin_role";
