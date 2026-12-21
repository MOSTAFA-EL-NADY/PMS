# Product management - Tech Stack

> **Archived — original specification, not the current system.** Written before or early in development (2023–2026). The code, `CLAUDE.md`, the `PMS_Memory/` vault and `docs/user-guide/` describe PMS as it is built; where this file disagrees with them, it is out of date.

## Tech Stack

TECHNOLOGY STACK DOCUMENTATION: PRODUCT MANAGEMENT SYSTEM

VERSION: 1.0
DATE: 2023-10-27

1. INTRODUCTION
   This document outlines the recommended technology stack for the Product Management System (POS, Inventory, and CRM application). The stack is chosen based on the project's requirements for high transaction consistency (ACID compliance), rapid cashier workflows, offline capability, and deployment flexibility (Windows/Linux environments).

2. ARCHITECTURAL GUIDELINES
   The system will adhere to Clean Architecture principles to ensure separation of concerns, testability, and maintainability. The architecture is a multi-tenant SaaS platform where multiple independent clients (tenants) share a single hosted deployment. It must support multi-tenant data isolation (shared database with TenantID), multi-store operations per tenant, real-time inventory synchronization (eventual consistency model for offline sync), and robust data integrity.

3. BACKEND STACK (SERVER-SIDE LOGIC & API)

Technology: .NET 10 Web API (C#)
Justification:
.NET 10 provides high performance, robust security features, and excellent tooling necessary for enterprise-grade business applications. It supports the required deployment flexibility across IIS, Azure App Service, and Linux-based containers (AWS EC2). The strong typing of C# aids in building reliable transactional systems.

Frameworks & Libraries:
Entity Framework Core (EF Core): Used for Object-Relational Mapping (ORM) to interact with the PostgreSQL database (Npgsql provider). Essential for leveraging ACID properties through database transactions.
.NET HttpClientFactory: For reliable communication with external integrations (e.g., future payment gateways or e-commerce platforms).
AutoMapper (Recommended): To handle DTO (Data Transfer Object) mapping between domain models and API contracts, keeping the API clean.
Security: ASP.NET Core Identity or JWT implementation for Role-Based Access Control (RBAC) as required by Security Feature #11.

4. DATABASE (DATA PERSISTENCE)

Technology: PostgreSQL
Justification:
PostgreSQL is ideal for this application due to strong ACID compliance, necessary for accurate POS transactions and inventory updates. Advanced indexing (B-tree; GiST/GIN where needed) supports fast SKU/barcode lookups (up to 20,000+ SKUs). JSONB is available for flexible rule/metadata when appropriate.

Data Strategy:
Multi-Tenancy: Shared database with TenantID on all tenant-scoped tables. EF Core global query filters enforce strict tenant data isolation. Tenant resolved from JWT on every authenticated request.
Relational Schema: Strong normalization required for Tenant, Product Master, Variants, Sales Transactions, Inventory Logs, and Customer Profiles.
Concurrency Control: Implement optimistic concurrency on Inventory tables (PostgreSQL: EF Core with `xmin` or a dedicated version/timestamp column) to handle concurrent stock updates during POS operations.
Performance: Heavy indexing required on common search fields (TenantID, SKU, Barcode, Customer ID). Stored Procedures are optional for complex, high-volume reporting tasks (e.g., Profit Margin calculation).
Transactions: All critical operations (Sales, Returns, Stock Adjustments) MUST be wrapped in explicit database transactions.

5. FRONTEND STACK (WEB APPLICATION & POS INTERFACE)

Technology: Angular 20 (TypeScript)
Justification:
Angular provides a robust, component-based structure suitable for building a complex, feature-rich application like this. Its strong typing (TypeScript) integrates well with the C# backend and helps maintain code quality over time.

UX Focus Mapping:
Minimalist & Functional Design: Utilize Angular Material or a highly customizable UI library (like PrimeNG or Tailwind CSS integration) to enforce the requested clean, high-contrast layout inspired by Square/Clover POS systems.
Touch Optimization: Components (buttons, inputs, payment selectors) must have large touch targets suitable for cashier use.
Performance: Implement lazy loading for modules (e.g., loading the full Reporting module only when necessary) to ensure the core POS module loads extremely fast.
State Management: NgRx or a similar pattern is recommended for managing complex states such as the current shopping cart, user session, and active store context.
Localization: Transloco (@jsverse/transloco) runtime i18n with JSON translation files for English and Arabic; full RTL layout via CSS logical properties; dates, numbers and currency formatted with the browser's Intl API (Arabic uses Western digits). Fonts: Inter + IBM Plex Sans Arabic. See section 10.
Testing: Playwright end-to-end tests run against the real API and PostgreSQL, including a localization audit of every screen in both languages.

6. OFFLINE & SYNCHRONIZATION STRATEGY

Requirement: Offline POS Mode with Auto Sync.

Technology (Local Storage): IndexedDB (via client-side Angular service)
Justification:
IndexedDB provides asynchronous, transactional storage capabilities directly in the browser, which is superior to simple LocalStorage for complex transactional data like POS sales.

Synchronization Protocol:
The architecture dictates that each store operates independently offline.

1. Offline Transactions: Sales are recorded locally in IndexedDB.
2. Connection Restoration: Upon network availability, the client sends a batch of pending transactions to the .NET API.
3. Central Reconciliation: The backend API processes these sales within a single transaction scope per batch, updating the central PostgreSQL inventory tables based on the _total sold quantities_.
4. Conflict Resolution: Since offline sales are treated as valid and never deleted, conflicts primarily revolve around inventory quantity, managed by the server-side transaction processing ensuring ACID compliance for the _final_ inventory state.

5. CACHING & PERFORMANCE OPTIMIZATION

Technology: Redis (Recommended Future Addition)
Justification:
While not critical for initial launch, Redis should be planned for v2.0 or when scaling beyond initial store projections. It will be used for:
Session Management (if moving to scalable, stateless API deployments).
Caching frequently accessed, non-transactional data (e.g., Product Catalog metadata, User Permissions, large price books).

8. EXTERNAL INTEGRATION ESSENTIALS

Payments:
Standardized API Contracts (REST/JSON) must be defined for payment gateways. As no specific gateway is selected, the backend must be architected to easily plug in new gateway SDKs or APIs when they become available.

Accounting/E-commerce Sync:
Leverage .NET features for building scalable, asynchronous communication channels (e.g., using Message Queues like Azure Service Bus or RabbitMQ, if required by future integration complexity) to sync final transaction data without blocking the main POS flow.

9. MOBILE MANAGER APPLICATION (Future Scope / Design Consideration)

Technology: React Native or Xamarin (.NET MAUI)
Localization: the mobile app must reuse the same error-code contract and support Arabic RTL; ideally share the en/ar translation JSON.
Justification:
If a native mobile application for Managers is required, React Native offers a mature ecosystem, or alternatively, .NET MAUI (leveraging existing C#/.NET expertise) provides a pathway to building cross-platform mobile apps that can communicate seamlessly with the primary .NET Web API backend. The primary focus remains the Angular web application for the POS interface.

10. LOCALIZATION & INTERNATIONALIZATION

Requirement: The product is bilingual — English and Arabic (right-to-left) — and every feature must ship localized.

Backend (.NET):
The API never returns user-facing text. Errors are returned as { code, devMessage, field?, params? }, where code comes from a central ErrorCodes catalogue (e.g. PRODUCT.SKU_TAKEN) and devMessage is English for logs only. FluentValidation rules carry error codes; business rules throw BusinessRuleException / NotFoundException with a code and parameters.
Each user has a PreferredLanguage (en/ar) stored on the Users table, returned at login and changed via PUT /api/auth/me/preferences. Language is per user, not per tenant.
User data (product, category, store, customer names, attribute keys and values, SKUs) is stored exactly as entered in any script; validation uses Unicode character classes rather than ASCII ranges.

Frontend (Angular):
Transloco loads en.json / ar.json at runtime; switching language is instant and flips the document to RTL. Error codes are resolved to text in the active language. Dates, numbers, money (tenant currency) and percentages go through locale-aware pipes built on Intl.

Quality gates:
npm run i18n:check verifies both languages have the same keys and that every backend error code is translated. The Playwright suite (npm run e2e) renders every screen and dialog in both languages and fails on untranslated text, and walks every implemented feature with Arabic data.

Product decisions: printed receipts are English-only; reports follow the user's language; server-generated emails/SMS/exports will need server-side templates.
