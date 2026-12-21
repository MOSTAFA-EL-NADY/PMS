---
tags: [moc, pms]
---

# PMS Knowledge Base

Map of content for the **Product Management System (PMS)** — a multi-tenant SaaS platform for retail POS, inventory, product catalog, reporting, and multi-store operations.

Stack: .NET 10 Web API + Angular 20 + PostgreSQL, Clean Architecture backend, standalone-component Angular frontend. **Bilingual UI (English / Arabic RTL)**, per-user language; user data in any language.

> This vault is a living knowledge base. Docs in `/docs` and `CLAUDE.md` are the source of truth on disk — this vault restates and cross-links them for fast recall, and adds notes on what's *actually* implemented in code vs. still planned. When code and docs disagree, treat the code as ground truth and update [[Implementation Status]].

## Start here
- [[Project Overview]] — what PMS is, who uses it, the 13 feature areas
- [[Tech Stack]] — backend/frontend/db technology choices and why
- [[Implementation Status]] — **what's actually built vs. mocked vs. not started** (most important note to keep current)

## Architecture
- [[Backend Architecture]] — Clean Architecture layers, actual project/folder layout
- [[Frontend Architecture]] — Angular standalone components, actual routes/features
- [[Multi-Tenancy]] — TenantID isolation strategy, the core architectural constraint of the whole system
- [[Localization]] — Arabic/English, RTL, error codes, formatting, any-language data, and the **localization checklist every new feature must pass**

## Data
- [[Database Schema]] — full entity/table reference, per domain
- [[Coding Rules & Conventions]] — backend/frontend rules, error handling, documentation conventions

## Feature domains
- [[POS & Checkout]]
- [[Inventory Management]]
- [[Product Catalog]]
- [[Pricing, Discounts & Promotions]]
- [[Returns & Refunds]]
- [[CRM & Loyalty]]
- [[Purchasing & Suppliers]]
- [[Reports & Analytics]]
- [[Expenses]]
- [[Multi-Store & RBAC]]
- [[Offline Sync]]
- [[Desktop Offline]] — planned, not started

## Flows & design
- [[Core User Flows]] — cashier checkout, returns, manager dashboard, receiving, registration, offline sync
- [[Dark Theme Design System]] — colors, typography, spacing, component rules (Square/Clover-inspired POS UI)

## Conventions for this vault
- Every module note has a **Spec** section (what the docs describe) and a **Status** line (what's actually in the code right now) — check [[Implementation Status]] before trusting a Spec section as "done."
- Wikilinks (`[[Note Name]]`) connect related notes — follow them instead of duplicating content.
- Docs live in `docs/` at the project root: `PMS Rules.md`, `PMS_Unimplemented_Features.md`, the feature plans (`*-plan.md`), `user-guide/` (how to use every screen, Arabic + English) and `archive/` (the original 2023–2026 spec files — `product_management_*.md`, `Product_Management_Complete_Documentation.md`, `PMS-UI-UX-Design-Specification.md` — kept for history, not maintained). `README.md` and `CLAUDE.md` at the repo root give the overview and govern how Claude Code works in this repo.
