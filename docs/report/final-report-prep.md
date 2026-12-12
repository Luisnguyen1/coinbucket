# Final Report Preparation Guide — CoinBucket (`DOTNET_N3_CT7_26-27`)

> **Course:** Công nghệ .NET (`Mã HP: 841467`) — Trường Đại học Sài Gòn, Khoa CNTT  
> **Classroom:** `DOTNET_N3_CT7_26-27` (Giảng viên: `Nguyen Thanh Sang`)  
> **Project:** CoinBucket — Non-custodial Crypto Market Intelligence, Quantitative Research & Grounded AI Platform  

---

## 1. Retrieved Classroom & Drive Templates

All official template files from Google Classroom have been downloaded to [`docs/report/templates/`](templates/):

| File | Local Copy | Drive / Docs Source | Purpose |
|---|---|---|---|
| **Report Skeleton (`LInk mẫu báo cáo đồ án`)** | [`Khung_BaoCao_LTDOTNET_2026_hoanchinh.docx`](templates/Khung_BaoCao_LTDOTNET_2026_hoanchinh.docx) | [Google Docs](https://docs.google.com/document/d/1_5BpqTbS2LAG4Osud6e-7wWHF4NII_8_/edit?rtpof=true) | Official chapter structure, cover page, tables, and section requirements |
| **Reference Sample Report (`Mẫu báo cáo tham khảo + Biên bản đính kèm`)** | [`BaoCao_DoAn_ClothesStore_MauThamKhao.docx`](templates/BaoCao_DoAn_ClothesStore_MauThamKhao.docx) | [Google Docs](https://docs.google.com/document/d/126y262NoRVSJ-lQx0EBb5cnLBm3lSAUb/edit) | Complete `.NET 10` example showing how the PHP/MySQL placeholders in the skeleton are adapted to ASP.NET Core (.NET 10), plus the evaluation sheet (`BIÊN BẢN ĐÁNH GIÁ ĐỒ ÁN CUỐI KỲ`) |
| **Feature Checklist Attachment (`BB_DoAn_ChucNangtheoDSDK`)** | [`BB_DoAn_ChucNangtheoDSDK.docx`](templates/BB_DoAn_ChucNangtheoDSDK.docx) | [Google Docs](https://docs.google.com/document/d/1kpX8QJXe4tMZ_quP0RJHv6Ri6YQleFoW/edit) | Registered feature evaluation table attached to the report |

> **Note on the Skeleton (`Khung_BaoCao_LTDOTNET_2026_hoanchinh.docx`):** Section 1.4 and parts of Chapter 2 still contain legacy PHP/MySQL/e-commerce wording. Follow [`BaoCao_DoAn_ClothesStore_MauThamKhao.docx`](templates/BaoCao_DoAn_ClothesStore_MauThamKhao.docx) as the authoritative `.NET 10` adaptation for formatting, table schemas, and the front-matter evaluation sheet.

---

## 2. Grading Rubric & Submission Requirements (from Reference Report)

From `BIÊN BẢN ĐÁNH GIÁ ĐỒ ÁN CUỐI KỲ` in [`BaoCao_DoAn_ClothesStore_MauThamKhao.docx`](templates/BaoCao_DoAn_ClothesStore_MauThamKhao.docx):

- **Hardcopy deliverables:** Printed bound report (`quyển báo cáo bản cứng`) + printed slides (`slide bản cứng`).
- **Score breakdown (10.00 points total):**
  1. **Database Design (minimum 25 tables) + API** (security, flexible RBAC/authorization, password hashing): **1.0 pt**
  2. **Completeness of features per registered list:** **4.0 pts**
  3. **Report presentation (complete, logical):** **2.0 pts**
  4. **Slides + Live presentation & Q&A:** **2.0 pts**
  5. **Effective teamwork (`%CV` contribution formula):** **1.0 pt**
  6. **Deductions (up to -0.5 pt each):** poor responsive display across screens/browsers, missing input validation, UI/font bugs.

---

## 3. Section-by-Section Mapping to CoinBucket

Existing technical source material already in this repository:
- [`docs/capstone-overview.md`](../capstone-overview.md) — Product positioning, legal/compliance controls, Modular Monolith overview, math formulas, Grounded AI architecture, core API list, and 5-minute demo script.
- [`docs/architecture.md`](../architecture.md), [`docs/public-api.md`](../public-api.md), [`docs/security.md`](../security.md), [`docs/getting-started.md`](../getting-started.md) — Detailed backend/security/setup docs.
- [`docs/diagrams/coinbucket-erd.drawio`](../diagrams/coinbucket-erd.drawio) — Editable Draw.io ERD diagram.

### Front Matter
- **Cover Page:** Trường Đại học Sài Gòn · Khoa CNTT · Học phần: Công nghệ .NET · Tên đề tài (CoinBucket) · GVHD: `Nguyen Thanh Sang` · Nhóm · Thành viên (`MSSV – Họ tên – Lớp`) · `TP. Hồ Chí Minh, tháng 12 năm 2026`.
- **`BIÊN BẢN ĐÁNH GIÁ ĐỒ ÁN CUỐI KỲ`:** Include the evaluation tables right after the cover page (matching the reference report).
- **`MỤC LỤC`:** Auto-generated Table of Contents in Word.

### Chương 1. Tổng quan Đề tài & Công nghệ
- **1.1 Bối cảnh và lý do chọn đề tài:** Real-time crypto market tracking + quantitative risk research + hallucination-free Grounded AI, and the deliberate legal/compliance pivot in Vietnam from custodial exchange to non-custodial research platform (source: [`docs/capstone-overview.md#L9-L44`](../capstone-overview.md#L9-L44)).
- **1.2 Mục tiêu:**
  - *End-user (Guest & Authenticated Researcher):* Live market prices, multi-currency (`USD`/`VND`), candlestick/indicator charts, market intelligence & sentiment index, multi-condition quantitative screener, multi-asset comparison & correlation matrix, DCA & What-If simulators, Grounded AI Analyst, synced Watchlist & Price Alerts, local Paper Portfolio.
  - *Admin / Operations:* Admin dashboard (`/admin`), user management (`/admin/users`), audit logs (`/admin/audit`), compliance disabling of custodial/KYC routes via `ComplianceRedirectNotice`.
  - *Technical:* Modular Monolith (.NET 10 Minimal APIs, EF Core, NetArchTest), TimescaleDB hypertables & continuous aggregates, Redis HybridCache + SignalR backplane, OpenRouter Grounded AI with deterministic fallback.
- **1.3 Phạm vi thực hiện:** Explicitly distinguish:
  - *Implemented active scope:* `Market`, `Identity`, `Notifications`, `Audit`, `PublicApi` + Grounded AI + Compliance controls.
  - *Architecturally modeled / intentionally disabled in UI for compliance:* `Trading`, `Wallet`, `Ledger`, `Kyc` (routes redirect to `ComplianceRedirectNotice`; note their DB tables/domain logic exist in the solution and tests).
- **1.4 Công nghệ sử dụng:** Table adapting the template to `.NET 10`, ASP.NET Core Minimal APIs, EF Core 10, PostgreSQL 17 + TimescaleDB, Redis (HybridCache + SignalR backplane), FluentValidation, Scrutor, NetArchTest, React 19 + TypeScript + Vite + TanStack Router/Query + Tailwind v4 + shadcn/ui + `lightweight-charts`, OpenRouter API, Docker Compose / Aspire Dashboard (OpenTelemetry), xUnit v3 + Shouldly + Testcontainers.
- **1.5 Danh sách các chức năng (theo ĐSDK):** Paste the group's registered feature checklist table (`BB_DoAn_ChucNangtheoDSDK`) with the right-hand `GV đánh giá các chức năng` column.
- **1.6 Kế hoạch thực hiện và phân công:** Timeline table + member responsibility & `% đóng góp` table. (Git commit contributors observed: `xuannhat999`, `HuynhPTa`, `VanManhh` / `Nguyen Van Manh`, `datttt1` / `Trần Huỳnh Quang Đạt` — verify exact official team roster, MSSV, and `%CV`).

### Chương 2. Phân tích & Thiết kế
- **2.1 Phân tích hệ thống:**
  - *2.1.1 Đối tượng sử dụng:* Guest, Authenticated User (`login`/`register`/Demo account), Admin (`/admin`).
  - *2.1.2 Danh sách chức năng:* Group into A. End-user and B. Admin.
  - *2.1.3 Đặc tả luồng thao tác (tối thiểu 10 chức năng):* Cover key flows (Register/Login + Refresh Token, Market Sync & SignalR Live Feed, Coin Detail + Candlestick/Indicators, Quantitative Screener, Asset Comparison + Pearson Correlation, DCA / What-If Simulation, Grounded AI Chat + Fallback, Watchlist Sync, Price Alert Creation & Evaluation, Admin Audit / User Management). Follow the 9-field table format (`Tên chức năng`, `Mục tiêu`, `Người thực hiện`, `Dữ liệu vào`, `Dữ liệu ra`, `Điều kiện trước`, `Luồng chính`, `Luồng lỗi/ngoại lệ`, `Quy tắc/ràng buộc`).
- **2.2 Thiết kế giao diện & Luồng màn hình:**
  - *2.2.1 Sơ đồ sitemap / screen-flow:* Public routes (`/`, `/insights`, `/screener`, `/compare`, `/coins/$slug`, `/analyst`, `/login`, `/register`), Authenticated routes (`/watchlist`, `/portfolio`, `/account/*`, `/settings/*`), Admin routes (`/admin`, `/admin/users`, `/admin/audit`), and Compliance-disabled routes (`/trade`, `/wallet`, `/convert`, `/assets`, `/account/kyc`).
  - *2.2.2 Danh sách màn hình:* Table (`Mã MH | Tên màn hình | Đối tượng | Mô tả ngắn`).
  - *2.2.3 Screenshot giao diện (tối thiểu 8–12 màn hình):* Capture fresh screenshots from running `http://localhost:5173` with annotations of inputs, buttons, and validation.
- **2.3 Thiết kế cơ sở dữ liệu:**
  - *2.3.1 Mô hình ERD:* Export high-resolution PNG from [`docs/diagrams/coinbucket-erd.drawio`](../diagrams/coinbucket-erd.drawio) (landscape page if wide).
  - *2.3.2 Lược đồ cơ sở dữ liệu RDM & 2.3.3 Data Dictionary:* Document the PostgreSQL schemas & entities across the DbContexts (48 EF `DbSet` entities across `Market`, `Identity`, `Notifications`, `Audit`, `Kyc`, `Ledger`, `Trading`, `Wallet`, plus ASP.NET Identity and TimescaleDB continuous aggregates `market.candles_1h`, `market.candles_1d` — exceeding the 25-table minimum).
  - *2.3.4 Quy tắc dữ liệu quan trọng:* `numeric(38,18)` precision for money/crypto (`docs/adr/0005-money-and-ledger.md`), TimescaleDB chunking (7-day chunks, compression >7 days, 90-day raw retention), Redis single-leader distributed lock for ingestion, module schema isolation (no cross-schema FKs).
  - *2.3.5 Cài đặt CSDL:* EF Core Code-First migrations + TimescaleDB SQL policies.
- **2.4 Thiết kế xử lý & Cấu trúc source:**
  - *2.4.1 Kiến trúc thư mục & quy ước code:* Modular Monolith 4-layer structure (`.Domain`, `.Application`, `.Infrastructure`, `.Contracts`), `BuildingBlocks/`, `CoinBucket.Api`, `frontend/src/{features,routes,components,lib}`, enforced by `CoinBucket.ArchitectureTests`.
  - *2.4.2 Thiết kế module:* `Market`, `Identity`, `Notifications`, `Audit`, `PublicApi` (+ compliance-disabled `Trading`, `Wallet`, `Ledger`, `Kyc`).
  - *2.4.3 Các truy vấn SQL / TimescaleDB tiêu biểu (10 truy vấn):* Include TimescaleDB `time_bucket` OHLC queries (`TimescaleCandleReader.cs`), continuous aggregates `candles_1h`/`candles_1d`, paginated/filtered coin queries, watchlist/alert queries, audit log queries, etc.
  - *2.4.4 Thiết kế phân tích định lượng & Trợ lý AI Chống Ảo giác:* Reference [`docs/capstone-overview.md#L99-L240`](../capstone-overview.md#L99-L240) (Wilder's RSI, MACD, Bollinger Bands, Sharpe-like/MaxDrawdown/Pearson correlation, Sentiment Index, Grounded AI + OpenRouter `:free` fallback + deterministic fallback).

### Chương 3. Cài đặt – Triển khai – Kiểm thử
- **3.1 Môi trường phát triển & triển khai:** OS, .NET 10 SDK, Docker Compose (PostgreSQL 17 + TimescaleDB, Redis, Mailpit, Aspire Dashboard), Node/Vite, local URLs (`http://localhost:5080`, `/scalar`, `http://localhost:5173`).
- **3.2 Hướng dẫn cài đặt/chạy để chấm điểm:** Step-by-step commands from [`AGENTS.md`](../../AGENTS.md) & [`docs/getting-started.md`](../getting-started.md), including `--launch-profile simulated` for offline grading, demo account (`demo@coinbucket.local`), and admin test credentials.
- **3.3 Test cases (tối thiểu 20 test cases) & Kiểm thử tự động:** Document manual UI/API test cases (20+ rows) plus summary of automated test suites (`CoinBucket.ArchitectureTests`, `CoinBucket.IntegrationTests` with Testcontainers, per-module `UnitTests`, `CoinBucket.Engine.Benchmarks`, and frontend `vitest` tests).

### Kết luận & Hướng phát triển + Phụ lục
- **Kết quả đạt được / Hạn chế / Hướng phát triển**
- **Phụ lục:** Repository structure, link Git, migration/seed instructions, screenshots, detailed team contribution breakdown.

---

## 4. Next Steps to Generate the Final Report

1. **Confirm team metadata:** Provide exact group number (`Nhóm`), member names, MSSV, class codes, `% đóng góp`, and your submitted `BB_DoAn_ChucNangtheoDSDK` feature list (if you have a local copy).
2. **Capture live UI screenshots & ERD image:** Export [`docs/diagrams/coinbucket-erd.drawio`](../diagrams/coinbucket-erd.drawio) to PNG and capture 10–12 screenshots of the running app (`/` , `/insights`, `/screener`, `/compare`, `/coins/bitcoin`, `/analyst`, `/watchlist`, `/login`, `/account/alerts`, `/admin`, `/trade` compliance notice).
3. **Draft & generate `.docx`:** Once the items above are ready (or if you want to start drafting Chapters 1–3 from the codebase right away), we can populate a full `.docx` directly matching [`Khung_BaoCao_LTDOTNET_2026_hoanchinh.docx`](templates/Khung_BaoCao_LTDOTNET_2026_hoanchinh.docx) and [`BaoCao_DoAn_ClothesStore_MauThamKhao.docx`](templates/BaoCao_DoAn_ClothesStore_MauThamKhao.docx).
