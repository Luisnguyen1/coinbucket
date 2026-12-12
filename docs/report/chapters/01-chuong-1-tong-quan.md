# CHƯƠNG 1. TỔNG QUAN ĐỀ TÀI & CÔNG NGHỆ

## 1.1 Bối cảnh và lý do chọn đề tài

Thị trường tài sản mã hóa (crypto) vận hành liên tục 24/7 với biên độ biến động giá rất lớn, đòi hỏi người theo dõi và nghiên cứu phải tiếp cận dữ liệu theo thời gian thực, kết hợp các công cụ phân tích kỹ thuật, đo lường rủi ro định lượng và theo dõi tương quan đa tài sản. Tuy nhiên, phần lớn các công cụ tra cứu phổ biến hiện nay chỉ dừng ở mức hiển thị bảng giá hoặc biểu đồ đơn lẻ; trong khi đó, việc sử dụng các mô hình ngôn ngữ lớn (LLM) thông thường để hỏi về thị trường thường gặp tình trạng **ảo giác số liệu (hallucination)** — tự suy diễn giá, mức hỗ trợ/kháng cự hoặc chỉ báo kỹ thuật không khớp với dữ liệu thực tế tại thời điểm truy vấn.

Song song với bài toán kỹ thuật, trong giai đoạn đầu thiết kế, hệ thống từng dự trù các module đặc thù của một sàn giao dịch tập trung (`Trading`, `Wallet`, `Ledger`, `Kyc`). Tuy nhiên, đối chiếu với bối cảnh pháp lý hiện hành tại Việt Nam đối với tài sản số/tài sản mã hóa (chưa có hành lang cấp phép phổ cập cho hoạt động vận hành sàn giao dịch giao ngay hay lưu ký/trung gian thanh toán tài sản mã hóa đại chúng), việc triển khai sản phẩm mang tính lưu ký (custodial) hoặc khớp lệnh tiền thật sẽ tiềm ẩn rủi ro pháp lý không phù hợp cho phạm vi một đồ án học phần đại học.

Từ hai cơ sở trên, nhóm quyết định xây dựng và định vị rõ ràng đề tài **CoinBucket** là **Nền tảng Tra cứu Dữ liệu Thị trường Tiền mã hóa, Phân tích Định lượng Thời gian thực và Trợ lý Nghiên cứu AI Chống Ảo giác (Phi lưu ký — Non-custodial Market Intelligence & Quantitative Research Platform)**. Hệ thống hoàn toàn không lưu ký tài sản, không trung gian thanh toán, không thu thập hồ sơ eKYC và chỉ phục vụ tra cứu thông tin, mô phỏng học thuật và nghiên cứu định lượng.

Đề tài giúp nhóm vận dụng toàn diện các kỹ năng trọng tâm của học phần **Công nghệ .NET (`Mã HP: 841467`)**: kiến trúc **Modular Monolith** trên **.NET 10** và **ASP.NET Core Minimal APIs**, **Entity Framework Core 10** kết hợp **PostgreSQL 17 + TimescaleDB** cho dữ liệu chuỗi thời gian, **Redis** cho bộ nhớ đệm đa tầng và khóa phân tán, **SignalR** cho truyền dữ liệu thời gian thực, xác thực bảo mật hiện đại (**JWT + Refresh Token HttpOnly Cookie + Passkey WebAuthn + 2FA TOTP + HMAC API Keys**), tích hợp **OpenTelemetry / Aspire Dashboard**, và kiểm chứng ranh giới kiến trúc tự động bằng **NetArchTest**.

---

## 1.2 Mục tiêu

### Mục tiêu đối với người dùng cuối (End-user / Nhà nghiên cứu)

- **Tra cứu thị trường thời gian thực:** Xem bảng xếp hạng Top 100 đồng tiền mã hóa theo vốn hóa, giá cập nhật liên tục qua SignalR, biểu đồ thu nhỏ 7 ngày (sparklines), tìm kiếm nhanh (`Cmd+K` Omnibox), lọc theo ngành (`Layer 1`, `DeFi`, `Stablecoins`…), chuyển đổi tiền tệ `USD` / `VND` và song ngữ Việt – Anh (`VI` / `EN`).
- **Phân tích tổng quan & sàng lọc định lượng:** Theo dõi chỉ số tâm lý thị trường **Sentiment Index (0–100)** cùng 4 trụ cột thành phần tại `/insights`; sàng lọc tài sản đa điều kiện (`RSI`, `MACD`, `TrendSignal`, `LiquidityTier`, `CompositeScore`) tại `/screener`.
- **Phân tích chi tiết, so sánh & mô phỏng nghiên cứu:** Xem biểu đồ nến OHLC (`15m`, `1h`, `4h`, `1d`) kèm lớp phủ `SMA(7/25)`, `EMA(12/26)`, `Bollinger Bands(20, 2σ)`, `RSI(14)`, `MACD(12, 26, 9)` và các chỉ số rủi ro (`Annualized Volatility`, `Max Drawdown`, `Sharpe-like`); so sánh 2–4 tài sản theo `% Return` / `Base 100` kèm **Ma trận tương quan Pearson** và giả lập **What-If Market Cap**; thực hiện giả lập **DCA Backtester** trên dữ liệu nến lịch sử.
- **Trợ lý AI Chống Ảo giác (Grounded AI Analyst):** Đặt câu hỏi tiếng Việt hoặc tiếng Anh về kỹ thuật, cơ bản, so sánh hay kịch bản xu hướng và nhận báo cáo định lượng gắn liền số liệu thật tính từ TimescaleDB.
- **Cá nhân hóa & bảo mật tài khoản:** Đăng ký, xác thực email, đăng nhập JWT/Google OAuth/Passkey/2FA, đồng bộ **Danh sách theo dõi (Watchlist)**, quản lý **Paper Portfolio** cục bộ phi lưu ký, thiết lập **Cảnh báo giá (Price Alerts)** và nhận thông báo trong ứng dụng/email.

### Mục tiêu đối với quản trị & tuân thủ (Admin / Operations)

- **Quản trị người dùng & kiểm toán:** Cung cấp cổng quản trị (`/admin/users`, `/admin/audit`) cho phép tìm kiếm người dùng, khóa/mở khóa (`Freeze`/`Unfreeze`), cưỡng chế đăng xuất (`Force-logout`), tra cứu và xác minh chuỗi toàn vẹn nhật ký kiểm toán băm nối tiếp (`Hash-chained Audit Trail`) và xuất CSV.
- **Thực thi kiểm soát tuân thủ (Compliance Controls):** Vô hiệu hóa triệt để các tuyến giao dịch, lưu ký, quy đổi và eKYC cũ (`/trade`, `/wallet`, `/convert`, `/assets`, `/account/kyc`, `/account/verification`) bằng thành phần `ComplianceRedirectNotice`, đồng thời gắn thông điệp miễn trừ trách nhiệm xuyên suốt giao diện và AI.

### Mục tiêu kỹ thuật

- Tổ chức backend theo kiến trúc **Modular Monolith** (mỗi module gồm 4 tầng `Domain`, `Application`, `Infrastructure`, `Contracts`) với quy tắc phụ thuộc được kiểm chứng tự động bằng `CoinBucket.ArchitectureTests`.
- Triển khai mẫu **CQRS-lite** (không dùng MediatR) kết hợp `Result`/`Result<T>`, `FluentValidation` decorator, **Scrutor** auto-registration, và chuẩn lỗi **RFC 7807 `ProblemDetails`**.
- Thiết kế CSDL tách biệt theo **schema PostgreSQL riêng cho từng module** (58 thực thể EF + 2 Continuous Aggregates TimescaleDB), độ chính xác tài chính `numeric(38,18)` / `decimal` tuyệt đối.

---

## 1.3 Phạm vi thực hiện

| Nhóm phạm vi | Thành phần trong mã nguồn | Trạng thái & Ghi chú |
|---|---|---|
| **Phạm vi hoạt động chính (Active Scope)** | `Market`, `Identity`, `Notifications`, `Audit`, `PublicApi`, Frontend nghiên cứu (`/`, `/insights`, `/screener`, `/compare`, `/coins/$slug`, `/analyst`, `/watchlist`, `/account/*`, `/admin/*`) | Hoàn chỉnh end-to-end từ Domain, Application, DB Migration, Endpoints, Workers, SignalR đến React UI và kiểm thử tự động. |
| **Nguồn dữ liệu thị trường & AI** | `CoinGeckoMarketDataProvider`, `SimulatedMarketDataProvider`, `OpenRouterClient` + `BuildDeterministicFallbackReport` | Hỗ trợ đồng bộ thật từ CoinGecko hoặc chạy offline/chấm bài bằng `Simulated` profile; AI có cơ chế xoay vòng model `:free` và tự động fallback bằng engine định lượng nội bộ khi không có API key. |
| **Phạm vi mô phỏng / vô hiệu hóa giao dịch vì tuân thủ (Compliance-Gated)** | `Trading`, `Wallet`, `Ledger`, `Kyc` (và các route `/trade`, `/wallet`, `/convert`, `/assets`, `/account/kyc`) | Đã xây dựng đầy đủ mô hình dữ liệu, domain logic và unit tests ở tầng kiến trúc nền; trên giao diện đã khóa hoàn toàn bằng `ComplianceRedirectNotice` để đảm bảo 100% phi lưu ký và không phát sinh giao dịch tiền thật. |
| **Triển khai** | Docker Compose local (`TimescaleDB`, `Redis`, `Mailpit`, `Aspire Dashboard`) + Kestrel (`:5080`) + Vite (`:5173`) | Vận hành ổn định trên môi trường local container hóa; chưa đưa lên domain cloud production. |

---

## 1.4 Công nghệ sử dụng

**Bảng 1.1. Công nghệ sử dụng trong đồ án CoinBucket**

| Thành phần | Công nghệ / Phiên bản | Vai trò trong đồ án |
|---|---|---|
| **Ngôn ngữ Backend** | C# (.NET 10 SDK) | Phát triển toàn bộ backend Modular Monolith, background workers, và bộ kiểm thử. |
| **Framework Backend** | ASP.NET Core 10 Minimal APIs | Xây dựng 158 endpoint RESTful, OpenAPI/Scalar UI (`/scalar`), Health Checks (`/health`), SignalR Hub (`/hubs/market`). |
| **ORM & Migration** | Entity Framework Core 10 (Code First, Npgsql) | Ánh xạ thực thể theo từng schema, quản lý 23 migrations, thực thi truy vấn `AsNoTracking` và `SqlQuery` tham số hóa. |
| **Cơ sở dữ liệu** | PostgreSQL 17 + TimescaleDB | Lưu trữ 58 bảng nghiệp vụ/Identity trên 8 schema; Hypertable `market.price_ticks` và Continuous Aggregates `candles_1h`, `candles_1d`. |
| **Bộ nhớ đệm & Realtime** | Redis 7 (`HybridCache` L2 + Backplane) | Đệm dữ liệu `market:intelligence` (30s) và `market:screener:base` (60s), khóa phân tán Single-Leader (`SET NX PX`), backplane cho SignalR, rate limiting. |
| **Xác thực & Bảo mật** | ASP.NET Core Identity + JWT Bearer + WebAuthn + TOTP | Access Token JWT (15 phút, lưu trong RAM), Refresh Token xoay vòng (`HttpOnly; Secure; SameSite=Strict`), Google OAuth, Passkey, 2FA TOTP, HMAC API Keys. |
| **Kiến trúc & Kiểm tra** | Scrutor, FluentValidation, NetArchTest, CSharpier | Tự động đăng ký handler/validator, validation decorator trước command, kiểm tra ranh giới module bằng unit test, chuẩn hóa format code. |
| **Frontend SPA** | React 19, TypeScript 5.9, Vite 8 | Giao diện đơn trang tách rời API, hỗ trợ song ngữ `vi`/`en` (`i18next`) và dark/light theme. |
| **Routing, State & UI** | TanStack Router, TanStack Query, Tailwind CSS v4, shadcn/ui | File-based routing (43 route files), đồng bộ server state, giao diện responsive, bảng ảo hóa (`@tanstack/react-virtual`). |
| **Biểu đồ & Thời gian thực** | `lightweight-charts` 5.2, `@microsoft/signalr` 10 | Vẽ biểu đồ nến OHLC, SMA/EMA/Bollinger, Oscillator RSI/MACD và nhận tick giá WebSocket trực tiếp. |
| **Trợ lý AI** | OpenRouter API (`:free` models) + Deterministic Fallback Engine | Sinh báo cáo phân tích định lượng có Telemetry Grounding từ TimescaleDB với nhiệt độ suy luận thấp (`Temperature = 0.15`). |
| **Observability & Email Dev** | Serilog, OpenTelemetry, Aspire Dashboard, Mailpit | Thu thập log cấu trúc, trace, metrics (`localhost:18888`) và kiểm tra email xác thực/cảnh báo tại `localhost:8025`. |
| **Kiểm thử tự động** | xUnit v3, Shouldly, NSubstitute, Testcontainers, Vitest | Kiểm thử đơn vị, kiểm thử kiến trúc, kiểm thử tích hợp API với container thật và kiểm thử UI/logic frontend. |

---

## 1.5 Danh sách các chức năng (Theo cấu trúc ĐSDK)

**Bảng 1.2. Danh sách chức năng tổng hợp của hệ thống CoinBucket**

| Chức năng | GV đánh giá các chức năng |
|---|---|
| **I. Nhóm chức năng Quản trị, Bảo mật & Tuân thủ (Admin & System)** | |
| 1. **Cổng quản trị & Phân quyền RBAC:** Trang quản trị `/admin` bảo vệ bằng JWT + Role `Admin`; tự động làm mới token qua `HttpOnly` cookie và từ chối truy cập trái phép (401/403). | |
| 2. **Quản lý người dùng (`/admin/users`):** Tìm kiếm, lọc, xem chi tiết tài khoản; thực hiện khóa (`Freeze`), mở khóa (`Unfreeze`) kèm lý do bắt buộc và cưỡng chế thu hồi toàn bộ phiên đăng nhập (`Force-logout`). | |
| 3. **Nhật ký kiểm toán toàn vẹn (`/admin/audit`):** Ghi log append-only băm nối tiếp SHA-256 (`previous_hash` → `hash`) với `pg_advisory_xact_lock`; cho phép tìm kiếm theo hành động/tài khoản, xác minh chuỗi toàn vẹn (`GET /api/audit/verify`) và xuất CSV. | |
| 4. **Kiểm soát tuân thủ pháp lý (Compliance Controls):** Vô hiệu hóa các route kế thừa (`/trade`, `/wallet`, `/convert`, `/assets`, `/account/kyc`, `/account/verification`) bằng `ComplianceRedirectNotice`; hiển thị huy hiệu phi lưu ký và miễn trừ trách nhiệm học thuật toàn trang. | |
| 5. **Đồng bộ dữ liệu & Giám sát hạ tầng:** Worker `MarketDataSyncWorker` đồng bộ Top 100 coin định kỳ (60s) qua khóa phân tán Redis; duy trì chính sách nén chunk > 7 ngày và lưu giữ 90 ngày trên TimescaleDB; cung cấp `/health`, `/health/ready`, `/scalar` và Aspire OpenTelemetry. | |
| **II. Nhóm chức năng Người dùng cuối & Nghiên cứu Định lượng (End-user)** | |
| 6. **Bảng thị trường trực tiếp (`/`):** Hiển thị Top 100 đồng tiền theo vốn hóa, giá live qua SignalR (`TickerUpdated`), thanh Global Stats, ticker marquee, sparklines 7 ngày, tìm kiếm Omnibox (`Cmd+K`), lọc theo ngành và quy đổi `USD`/`VND`. | |
| 7. **Tổng quan Thị trường (`/insights`):** Tính và hiển thị chỉ số tâm lý **Sentiment Index (0–100)** từ 4 trụ cột (Breadth 30%, Momentum 35%, Stability 20%, Liquidity 15%), bảng Market Breadth, Top thanh khoản `Vol/MCap` và hiệu suất theo ngành. | |
| 8. **Bộ lọc Định lượng (`/screener`):** Sàng lọc đa tiêu chí (`RSI Zone`, `MACD State`, `TrendSignal`, `LiquidityTier`, `Category`, `MinScore`) trên Top 40 tài sản và xếp hạng theo `CompositeScore` (`[-100, +100]`). | |
| 9. **Chi tiết Đồng tiền, Biểu đồ & DCA (`/coins/$slug`):** Biểu đồ nến OHLC (`15m`, `1h`, `4h`, `1d`) từ TimescaleDB, lớp phủ `SMA(7/25)`, `EMA(12/26)`, `Bollinger(20,2σ)`, biểu đồ `RSI`/`MACD`, bảng rủi ro định lượng và công cụ **DCA Simulator**. | |
| 10. **So sánh Đa tài sản & What-If (`/compare`):** So sánh 2–4 coin theo `% Return` hoặc `Base 100`, tính **Ma trận tương quan Pearson** trên giao điểm nến log-return, và mô phỏng định giá giả định theo vốn hóa (What-If Market Cap). | |
| 11. **Trợ lý Nghiên cứu AI Chống Ảo giác (`/analyst`):** Phân tích định lượng song ngữ (`vi`/`en`) theo 5 phương pháp luận dựa trên telemetry thực từ TimescaleDB, xoay vòng model OpenRouter `:free` và tự động fallback bằng engine định lượng nội bộ. | |
| 12. **Tài khoản & Bảo mật nâng cao (`/login`, `/register`, `/account/security`, `/settings/*`):** Đăng ký xác thực email (Mailpit), quên/đặt lại mật khẩu, đăng nhập Demo 1 chạm, Google OAuth, Passkey (WebAuthn), 2FA (TOTP + Recovery Codes), Anti-phishing code, quản lý phiên đăng nhập, lịch sử đăng nhập và API Keys HMAC (`/api/v1/*`). | |
| 13. **Theo dõi Danh mục & Cảnh báo giá (`/watchlist`, `/account/alerts`, `/account/notifications`):** Đồng bộ Watchlist cá nhân lên server (hoặc lưu tạm khi chưa đăng nhập), bật chế độ **Paper Portfolio** cục bộ phi lưu ký, tạo cảnh báo giá (`Above`/`Below`/`Change%`) tự động đánh giá mỗi chu kỳ sync và gửi thông báo in-app/email. | |

---

## 1.6 Kế hoạch thực hiện và phân công

### Bảng 1.3. Kế hoạch thực hiện theo giai đoạn

| Giai đoạn | Thời gian | Nội dung công việc chính |
|---|---|---|
| **1. Khởi tạo nền tảng & Kiến trúc** | Tuần 1–2 | Dựng Monorepo Modular Monolith `.NET 10`, Docker Compose (TimescaleDB, Redis, Mailpit, Aspire), `BuildingBlocks`, `CoinBucket.ArchitectureTests`, CI pipeline. |
| **2. Module Identity, Audit & Notifications** | Tuần 3–4 | Xây dựng ASP.NET Identity, JWT + Refresh Cookie xoay vòng, 2FA, Passkey, Sessions, API Keys HMAC, Audit Trail hash-chain, Email Outbox & In-App Notifications. |
| **3. Module Market & TimescaleDB** | Tuần 5–7 | Thiết kế schema `market`, hypertable `price_ticks`, Continuous Aggregates `candles_1h`/`candles_1d`, `MarketDataSyncWorker` + Redis Lock, SignalR `MarketHub`, Watchlist & Price Alerts. |
| **4. Định hướng Tuân thủ, Định lượng & Grounded AI** | Tuần 8–10 | Tái định vị nền tảng nghiên cứu phi lưu ký (`ComplianceRedirectNotice`), cài đặt `QuantitativeIndicators` (`decimal`), trang `/insights`, `/screener`, `/compare`, DCA/What-If và Grounded AI (`/analyst`). |
| **5. Kiểm thử & Hoàn thiện Báo cáo** | Tuần 11–12 | Viết/chạy bộ unit tests (643 tests backend, 184 tests frontend), test tích hợp Testcontainers, kiểm tra hiệu năng/format (CSharpier, ESLint), biên soạn báo cáo và slide bảo vệ. |

### Bảng 1.4. Bảng phân công thành viên

| STT | Thành viên (`MSSV – Họ tên`) | Nhiệm vụ chính | % đóng góp |
|---|---|---|---|
| 1 | `[MSSV]` – Nguyễn Văn Mạnh (`VanManhh`) | Kiến trúc hệ thống, Module `Market` (TimescaleDB, Sync Worker, Quantitative Indicators, Screener, Grounded AI), Frontend nghiên cứu, tài liệu báo cáo. | `[...%]` |
| 2 | `[MSSV]` – Trần Huỳnh Quang Đạt (`datttt1`) | Module `Identity` & Bảo mật (JWT, Refresh Cookie, 2FA, Passkey, Sessions, API Keys), tích hợp kiểm thử & giao diện tài khoản. | `[...%]` |
| 3 | `[MSSV]` – `[Thành viên 3 – xuannhat999]` | Phát triển tính năng cốt lõi Backend/Frontend, `Notifications`, `Audit`, tối ưu UI/UX & kiểm thử tích hợp. | `[...%]` |
| 4 | `[MSSV]` – `[Thành viên 4 – HuynhPTa]` | Thiết kế CSDL/ERD, Module hỗ trợ & kiểm soát tuân thủ (`ComplianceRedirectNotice`), kiểm thử chức năng & chuẩn bị dữ liệu demo. | `[...%]` |
