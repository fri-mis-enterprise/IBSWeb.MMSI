# Changelog
All notable changes to this project will be documented in this file.

The format of this file follows **Keep a Changelog**  
and this project adheres to **Semantic Versioning (SemVer)**.

---

## [v5.7.0] - 2026-12-03

### Changed
- Redesign the Filpride Level One Excel export as the Level Account report. It shows year-to-date balances for every account level with rolled-up totals, one sheet for all levels plus one sheet per level, separate Balance Sheet and Profit and Loss sections, and a check of net assets against NIBIT.
- Require journal entries to balance exactly at the stored four decimals before they post, instead of after rounding the totals to two decimals.
- Show monthly and year-to-date NIBIT in the Filpride Profit and Loss Excel export only after the selected month is closed.

### Fixed
- Subtract contra accounts (normal balance opposite their parent's) from parent totals in the Filpride Profit and Loss and Balance Sheet reports, and count level-five balances correctly in Profit and Loss subtotals.
- Compute VAT as the gross amount less the net-of-VAT amount in delivery receipts, receiving reports, service invoices, credit and debit memos, and non-trade check voucher invoices, so sales or purchases plus VAT always equal the gross amount.
- Rebalance non-trade check voucher payment entries after rounding to four decimals so the debits equal the Cash in Bank credit, and reject payments whose debits and credits differ.
- Subtract the Prior Period Adjustment from retained earnings at month-end close.

---

## [v5.6.1] - 2026-11-24

### Changed
- Aggregate month-end account balances in the database for the Filpride Balance Sheet Excel export, reducing the ledger data loaded by the application.

### Fixed
- Calculate beginning balances in the Filpride Trial Balance Excel export from posted ledger entries before the selected month. Include accounts with prior activity even when they have no entries that month, and apply debit and credit signs consistently in section totals.

---

## [v1.1.0] - 2026-10-06

### Added
- Added company-owned tugboat tagging to non-trade check voucher invoice accounting entries in the create and edit workflows.
- Added EF Core registration and a database migration for MSAP tugboat and tugboat owner master data.

---

## [v1.0.0] - 2025-11-28
### Added
- Initial implementation of **IBSWeb – Integrated Business System**.
- Added **N-Tier architecture** structure:
    - `IBS.DataAccess` for repositories and Unit of Work
    - `IBS.Models` for entity models
    - `IBS.DTOs` for data transfer objects
    - `IBS.Utility` for enums, constants, helpers
    - `IBS.Services` for business logic modules
    - `IBSWeb` for UI controllers and views
- Implemented **Chart of Accounts** module with hierarchical level support.
- Added **General Ledger**, **Journal Entry**, and posting logic.
- Implemented **role-based access control** (Admin, Accountant, User).
- Added **session-based authentication** support.
- Added reusable **JavaScript utilities** and global `site.js`.
- Implemented partials and modular views for accounting pages.
- Added database context configuration and initial EF Core integrations.
- Added basic **audit logging** for tracking user actions.
- Added initial documentation structure (README, repository organization).

### Changed
- Refactored repository methods to use **async/await** and cleaner LINQ.
- Improved data validation and error handling across the project.
- Updated folder naming and namespace conventions for consistency.

### Fixed
- Fixed issues in Chart of Accounts sorting and retrieval.
- Fixed session retrieval inconsistencies on user login.
- Fixed bugs in DataTables initialization and hidden column searching.
- Fixed authentication redirect issues in restricted pages.
