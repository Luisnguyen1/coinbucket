# KẾT LUẬN, HƯỚNG PHÁT TRIỂN & PHỤ LỤC

## KẾT LUẬN & HƯỚNG PHÁT TRIỂN

### Kết quả đạt được

Nhóm đã xây dựng hoàn chỉnh nền tảng **CoinBucket** theo đúng định hướng nền tảng tra cứu dữ liệu thị trường tiền mã hóa, phân tích định lượng thời gian thực và trợ lý AI chống ảo giác (phi lưu ký) trên **.NET 10**:
- **Kiến trúc & Quy mô hệ thống:** Modular Monolith gồm **9 module** (`Market`, `Identity`, `Audit`, `Notifications`, `PublicApi` và 4 module nền kiến trúc tuân thủ `Trading`, `Wallet`, `Ledger`, `Kyc`), **158 mapped endpoints** Minimal APIs, **58 bảng EF Core** trên 8 schema PostgreSQL độc lập (kèm **23 migrations** và **2 TimescaleDB Continuous Aggregates** `candles_1h`, `candles_1d`), cùng **43 file route** React 19 + TypeScript.
- **Kỹ thuật nổi bật:** Áp dụng thành công TimescaleDB Hypertable + Continuous Aggregates + Retention policy; Redis HybridCache + Distributed Lock Single-Leader + SignalR Backplane; bảo mật JWT + HttpOnly Rotating Refresh Cookie + Passkey WebAuthn + 2FA TOTP + HMAC API Keys; nhật ký kiểm toán Hash-chain SHA-256 chống giả mạo; kiểm soát tuân thủ pháp lý qua `ComplianceRedirectNotice`; và Trợ lý AI có Telemetry Grounding chống ảo giác kèm Deterministic Quantitative Fallback.
- **Chất lượng kiểm thử:** Kiểm chứng tự động đạt **643/643** backend architecture & unit tests và **184/184** frontend Vitest tests; toàn bộ ranh giới module được bảo vệ nghiêm ngặt bằng `CoinBucket.ArchitectureTests`.

**Bảng 4.1. Tổng hợp trạng thái hoàn thành chức năng**

| Nhóm chức năng | Nội dung chính | Trạng thái |
|---|---|---|
| Thị trường & Realtime | Top 100 coins, SignalR `/hubs/market`, Sparklines, Categories, FX `USD`/`VND`, Omnibox `Cmd+K` | Hoàn thành |
| Tổng quan & Bộ lọc | Sentiment Index 0–100, Market Breadth, Liquidity Leaders, Screener đa điều kiện & `CompositeScore` | Hoàn thành |
| Biểu đồ, So sánh & Mô phỏng | Nến OHLC, SMA/EMA/Bollinger, RSI/MACD, Ma trận tương quan Pearson, DCA & What-If Simulator | Hoàn thành |
| Trợ lý AI Chống Ảo giác | Telemetry Grounding từ TimescaleDB, 5 phương pháp luận, OpenRouter fallback + Deterministic Engine | Hoàn thành |
| Tài khoản, Bảo mật & Cá nhân | Identity JWT/Refresh Cookie, 2FA, Passkeys, Sessions, Watchlist, Paper Portfolio, Price Alerts, Notifications | Hoàn thành |
| Quản trị & Tuân thủ | Admin Users, Audit Trail Hash-chain Verify & CSV Export, `ComplianceRedirectNotice` | Hoàn thành |

### Hạn chế

- **Triển khai thực tế:** Hệ thống hiện chạy và trình diễn trên môi trường local Docker Compose; chưa thiết lập CI/CD triển khai tự động lên cloud production (`FND-008`).
- **Tốc độ & giới hạn API ngoài:** Khi dùng provider `CoinGecko` bản miễn phí hoặc các model OpenRouter `:free`, hệ thống có thể gặp giới hạn tần suất (rate-limit `429`), cần chuyển sang profile `Simulated` hoặc fallback engine nội bộ khi lưu lượng cao.
- **Kiểm thử giao diện E2E tự động:** Đã có 184 unit/component tests trên Vitest và integration tests Testcontainers cho backend, nhưng chưa bổ sung bộ Playwright E2E tự động chạy trong CI.
- **Phạm vi tuân thủ:** Các tính năng giao dịch giao ngay, ví nạp/rút và eKYC chỉ dừng ở tầng kiến trúc nền và bị khóa trên UI để tuân thủ định hướng học thuật phi lưu ký.

### Hướng phát triển

1. **Đóng gói Production & CI/CD (`FND-008`):** Hoàn thiện multi-stage Dockerfiles cho Backend/Frontend, triển khai lên hạ tầng cloud có Managed TimescaleDB + Redis, HTTPS/WAF và secret vault.
2. **Mở rộng chiều sâu dữ liệu định lượng:** Tích hợp thêm chỉ báo On-chain, độ biến động ngầm định (IV), xuất báo cáo nghiên cứu định lượng dưới dạng PDF trực tiếp từ `/analyst` và backtest danh mục đa tài sản.
3. **Nâng cấp Trợ lý AI:** Hỗ trợ lưu lịch sử hội thoại AI trên server theo tài khoản, streaming token phản hồi theo thời gian thực (SSE) và bổ sung kiểm thử đánh giá chất lượng câu trả lời tự động (RAG/Telemetry evals).
4. **Hoàn thiện OpenAPI Codegen & E2E (`FND-007`):** Tự động sinh TypeScript client (`npm run gen:api`) trong CI để bảo đảm hợp đồng API không lệch giữa backend và frontend, kèm bộ test Playwright E2E.

---

## PHỤ LỤC

### A. Cấu trúc thư mục dự án

```text
coinbucket/
├── docker-compose.yml
├── AGENTS.md
├── backend/
│   ├── CoinBucket.slnx
│   ├── src/
│   │   ├── Api/CoinBucket.Api/
│   │   ├── BuildingBlocks/
│   │   │   ├── CoinBucket.BuildingBlocks.Domain/
│   │   │   ├── CoinBucket.BuildingBlocks.Application/
│   │   │   └── CoinBucket.BuildingBlocks.Infrastructure/
│   │   └── Modules/
│   │       ├── Market/         (Domain, Application, Infrastructure, Contracts)
│   │       ├── Identity/       (Domain, Application, Infrastructure, Contracts)
│   │       ├── Audit/          (Domain, Application, Infrastructure, Contracts)
│   │       ├── Notifications/  (Domain, Application, Infrastructure, Contracts)
│   │       ├── PublicApi/      (Application, Infrastructure)
│   │       └── [Compliance-Gated: Trading, Wallet, Ledger, Kyc]
│   └── tests/
│       ├── CoinBucket.ArchitectureTests/
│       ├── CoinBucket.IntegrationTests/
│       ├── CoinBucket.Engine.Benchmarks/
│       └── CoinBucket.Modules.*.UnitTests/ (9 projects)
├── frontend/
│   ├── package.json · vite.config.ts
│   └── src/
│       ├── routes/             (43 TanStack file-based routes)
│       ├── features/           (market, auth, account, alerts, admin, trading, wallet...)
│       ├── components/         (layout/, ui/)
│       └── lib/                (format.ts, i18n/, api/)
└── docs/
    ├── adr/                    (Architecture Decision Records)
    ├── backlog/                (features.md, backlog.json)
    ├── diagrams/               (coinbucket-erd.drawio)
    ├── report/                 (templates/, assets/, chapters/, BaoCao_DoAn_CoinBucket.docx)
    ├── architecture.md · capstone-overview.md · getting-started.md · security.md
```

### B. Cơ sở dữ liệu & Script SQL

- Toàn bộ 23 EF Core Migrations nằm trong `backend/src/Modules/<Module>/.../Database/Migrations/` (áp dụng tự động khi khởi chạy API trong môi trường `Development`).
- File SQL idempotent có thể sinh trực tiếp bằng lệnh `dotnet ef migrations script --idempotent` cho từng `DbContext` (`MarketDbContext`, `IdentityModuleDbContext`, `AuditDbContext`, `NotificationsDbContext`…).
- Dữ liệu mẫu thị trường được nạp tự động qua `MarketDataSyncWorker` (chọn `Simulated` profile nếu chạy offline).

### C. Ảnh chụp màn hình chức năng chính

Xem chi tiết 12 màn hình thực tế kèm chú thích thành phần tại **Mục 2.2.3** (`MH01` – `MH12`).

### D. Bảng phân công chi tiết

Xem **Bảng 1.4** tại **Mục 1.6**.

### E. Danh mục API tiêu biểu (Tổng 158 Endpoints)

**Bảng 4.2. Một số API tiêu biểu của hệ thống CoinBucket**

| Nhóm / Module | Method & Endpoint tiêu biểu | Phân quyền |
|---|---|---|
| **Market — Dữ liệu & Nến** | `GET /api/market/coins`, `GET /api/market/coins/{slug}`, `GET /api/market/coins/{slug}/candles`, `GET /api/market/global`, `GET /api/market/highlights`, `GET /api/market/sparklines`, `GET /api/market/fx`, `GET /api/market/categories` | Public (`AllowAnonymous`) |
| **Market — Định lượng & AI** | `GET /api/market/coins/{slug}/analysis`, `GET /api/market/intelligence`, `GET /api/market/screener`, `GET /api/market/analysis/compare`, `GET /api/market/analysis/models`, `POST /api/market/analysis/chat` | Public (`AllowAnonymous`) |
| **Market — Cá nhân & Realtime** | `GET/PUT/DELETE /api/market/watchlist`, `GET/POST/DELETE /api/market/alerts`, `SignalR /hubs/market` | `RequireAuthorization()` (trừ hub public) |
| **Identity — Auth & Bảo mật** | `POST /api/auth/register`, `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout`, `GET /api/auth/me`, `POST /api/auth/passkeys/*`, `POST /api/account/2fa/*`, `GET/POST/DELETE /api/account/sessions/*`, `GET/POST/PATCH/DELETE /api/account/api-keys` | Public (login/register) / `RequireAuthorization()` |
| **Notifications** | `GET /api/notifications`, `POST /api/notifications/{id}/read`, `GET/PUT /api/notifications/preferences` | `RequireAuthorization()` |
| **Audit & Admin** | `GET /api/auth/admin/users`, `POST /api/auth/admin/users/{id}/freeze`, `GET /api/audit`, `GET /api/audit/verify`, `GET /api/audit/export` | `RequireAuthorization(Admin)` |
| **Public API v1** | `GET /api/v1/ping`, `GET /api/v1/exchangeInfo`, `GET /api/v1/ticker/24hr`, `GET /api/v1/klines`, `GET /api/v1/account` | Public / HMAC-SHA256 |

### F. Biên bản đánh giá đồ án cuối kỳ

Xem trang ngay sau trang bìa tại đầu quyển báo cáo.

### G. Danh sách chức năng theo danh sách đăng ký

Xem **Mục 1.5** và file đính kèm `BB_DoAn_ChucNangtheoDSDK_CoinBucket.docx`.

### H. Tài liệu trình chiếu (Slide PowerPoint)

Tham khảo kịch bản demo 5 phút tại [capstone-overview.md#L257-L270](../../capstone-overview.md#L257-L270) làm dàn ý trình bày slide bản cứng trước hội đồng.
