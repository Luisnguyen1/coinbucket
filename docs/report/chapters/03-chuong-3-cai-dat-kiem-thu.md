# CHƯƠNG 3. CÀI ĐẶT – TRIỂN KHAI – KIỂM THỬ

## 3.1 Môi trường phát triển & triển khai

### Môi trường phát triển cục bộ (Local Development)

**Bảng 3.1. Cấu hình môi trường phát triển hệ thống CoinBucket**

| Thành phần | Phiên bản / Cấu hình | Vai trò & Ghi chú |
|---|---|---|
| **Hệ điều hành** | Windows 11 (x64) | Môi trường lập trình và kiểm thử toàn bộ giải pháp. |
| **Backend Runtime / SDK** | .NET 10 SDK (`global.json`), ASP.NET Core 10 | Biên dịch và chạy `CoinBucket.Api` qua Kestrel (`http://localhost:5080`). |
| **Frontend Runtime** | Node.js ≥ 22, npm 10+, Vite 8 | Phục vụ giao diện React 19 tại `http://localhost:5173`, proxy `/api` và `/hubs` về `:5080`. |
| **Cơ sở dữ liệu** | PostgreSQL 17 + TimescaleDB (`timescale/timescaledb:latest-pg17`) | Chạy trong Docker (`localhost:5432`, DB `coinbucket`), lưu 8 schema + hypertable `price_ticks`. |
| **Cache & Backplane** | Redis 7 (`redis:7-alpine`) | Chạy trong Docker (`localhost:6379`), cung cấp HybridCache L2, SignalR backplane, distributed lock. |
| **Email Dev & Telemetry** | Mailpit `v1.33` + Aspire Dashboard | Catch-all email xác thực/cảnh báo (`localhost:8025`) và OTLP logs/traces/metrics (`localhost:18888`). |
| **Công cụ lập trình** | VS Code / Visual Studio / Rider, Docker Desktop, Git | Quản lý mã nguồn Monorepo, chạy Testcontainers và CSharpier/ESLint. |

### Triển khai Server thật (Staging / Production)

Hiện tại đồ án vận hành và trình diễn chấm điểm trên môi trường **local Docker Compose + Kestrel + Vite** (chưa triển khai lên domain cloud công cộng). Khi đóng gói đưa lên server thật (Linux + Nginx/Docker hoặc Cloud Managed Postgres + Redis):
1. Đóng gói API (`dotnet publish -c Release`) và build tĩnh frontend (`cd frontend && npm run build` sinh thư mục `dist/`).
2. Cấu hình biến môi trường / Secret Manager cho `ConnectionStrings:Database`, `ConnectionStrings:Redis`, `Jwt:SigningKey`, `MarketData:CoinGecko:ApiKey`, và `OpenRouter:ApiKey` (tuyệt đối không lưu secret trong Git).
3. Chạy EF Core Migrations cho từng module trước khi chuyển traffic vào container mới, cấu hình Nginx reverse proxy với TLS/HTTPS, HSTS và WebSocket upgrade cho `/hubs/market`.

---

## 3.2 Hướng dẫn cài đặt / chạy để chấm điểm

**Bảng 3.2. Thông tin truy cập và tài khoản chấm điểm**

| Mục | Giá trị / Cách dùng |
|---|---|
| **Giao diện người dùng (Frontend)** | `http://localhost:5173` |
| **Backend API & Tài liệu Scalar** | `http://localhost:5080` · OpenAPI UI: `http://localhost:5080/scalar` · OpenAPI JSON: `/openapi/v1.json` |
| **Kiểm tra sức khỏe hạ tầng** | `http://localhost:5080/health` và `http://localhost:5080/health/ready` (Postgres + Redis) |
| **Xem email phát sinh (Mailpit)** | `http://localhost:8025` |
| **Giám sát log/trace (Aspire)** | `http://localhost:18888` |
| **Tài khoản Demo 1 chạm** | Trên `/login`, nhấn nút **"Dùng thử tài khoản Demo"** (`demo@coinbucket.local`) để tự đăng nhập và nạp sẵn BTC/ETH vào Watchlist |
| **Tuyến kiểm chứng tuân thủ** | `/trade`, `/wallet`, `/convert`, `/assets`, `/account/kyc` |

### Các bước khởi chạy từ mã nguồn

1. **Khởi động hạ tầng Docker (PostgreSQL/TimescaleDB, Redis, Mailpit, Aspire):**
   ```powershell
   docker compose up -d
   docker compose ps   # Đợi các service chuyển sang trạng thái healthy
   ```
2. **Chạy Backend API (tự động áp dụng 23 EF Migrations & seeding dữ liệu):**
   - *Chế độ lấy giá thực từ CoinGecko (cần Internet):*
     ```powershell
     dotnet run --project backend/src/Api/CoinBucket.Api
     ```
   - *Chế độ Offline / Chấm bài nhanh không phụ thuộc Internet (`Simulated`):*
     ```powershell
     dotnet run --project backend/src/Api/CoinBucket.Api --launch-profile simulated
     ```
     Profile `simulated` tự kích hoạt `MarketData:Provider = "Simulated"` với chu kỳ sync 5 giây và tự sinh lịch sử giá phục vụ biểu đồ nến, Screener, Compare và AI Analyst.
3. **Chạy Frontend React:**
   ```powershell
   cd frontend
   npm install
   npm run dev
   ```
   Mở trình duyệt tại `http://localhost:5173`. Nhờ cấu hình proxy trong `vite.config.ts` (không hard-code domain hay đường dẫn tuyệt đối), mọi lời gọi `/api` và WebSocket `/hubs` hoạt động đồng nhất cùng origin, bảo đảm cookie `HttpOnly` và SignalR vận hành ổn định.

---

## 3.3 Kiểm thử tự động & Test cases chức năng

### Kết quả kiểm thử tự động đã thực thi trên mã nguồn

Trước khi đóng gói báo cáo, nhóm đã thực thi lại toàn bộ các bộ kiểm thử tự động và ghi nhận kết quả thực tế:
- **Backend Architecture & Unit Tests (`dotnet test backend/CoinBucket.slnx --filter "FullyQualifiedName!~IntegrationTests"`):**
  - Tổng cộng **643 test cases đạt (`643 succeeded, 0 failed, 0 skipped`)** trên `CoinBucket.ArchitectureTests` (NetArchTest kiểm tra ranh giới 9 module) và 9 project `CoinBucket.Modules.*.UnitTests` (`Market`, `Identity`, `Audit`, `Notifications`, `PublicApi`, `Kyc`, `Ledger`, `Trading`, `Wallet`).
- **Frontend Unit & Component Tests (`cd frontend && npm run test` — Vitest):**
  - Tổng cộng **41 test files / 184 test cases đạt (`184 passed`)**, bao phủ format tiền tệ, i18n, auth forms (Login/2FA/Register/Reset), Watchlist, Alerts, Omnibox, Audit & Admin UI.
- **Integration Tests (`CoinBucket.IntegrationTests`):** Sử dụng `WebApplicationFactory` + Testcontainers (TimescaleDB + Redis) với provider `Simulated` để kiểm thử end-to-end các endpoint API.

### Bảng Test Cases chức năng (25 Test Cases thủ công)

**Bảng 3.3. Danh sách 25 Test Cases kiểm thử chức năng hệ thống CoinBucket**

| TC | Chức năng | Bước thực hiện | Dữ liệu đầu vào | Kết quả mong đợi | Kết quả thực tế |
|---|---|---|---|---|---|
| **TC01** | Trang chủ Thị trường (`/`) | Mở `/`, quan sát bảng giá, Global Stats, sparklines và đèn SignalR | Mặc định trang 1, `USD` | Hiển thị Top coins, đèn xanh `Trực tiếp`, giá nhấp nháy theo SignalR | Đạt |
| **TC02** | Chuyển tiền tệ `USD`/`VND` & `VI`/`EN` | Đổi dropdown `USD` → `VND` và ngôn ngữ `VI` → `EN` | `currency=VND`, `lang=en` | Toàn bộ giá, vốn hóa nhân tỷ giá FX mới nhất; nhãn giao diện chuyển tiếng Anh | Đạt |
| **TC03** | Tìm kiếm nhanh Omnibox (`Cmd+K`) | Nhấn `Ctrl+K`, gõ từ khóa và nhấn Enter | Từ khóa `"bitcoin"` | Hiện kết quả khớp BTC, điều hướng sang `/coins/bitcoin` | Đạt |
| **TC04** | Lọc ngành trên Thị trường | Bấm chọn tag ngành trên thanh lọc bảng thị trường | `Layer 1 (L1)` | Bảng cập nhật danh sách coin thuộc ngành đã chọn | Đạt |
| **TC05** | Tổng quan Thị trường (`/insights`) | Mở `/insights`, xem Gauge Sentiment và bảng Liquidity Leaders | Snapshot hiện tại | Hiển thị Sentiment Index `[0..100]`, 4 thanh thành phần, Market Breadth khớp tổng số coin | Đạt |
| **TC06** | Bộ lọc Định lượng (`/screener`) | Mở `/screener`, chọn bộ lọc kết hợp `MACD` và `Liquidity` | `macdState=bullish`, `liquidityTier=high` | Chỉ hiển thị các coin thỏa điều kiện, xếp giảm dần theo `CompositeScore` | Đạt |
| **TC07** | Chi tiết Coin & Nến OHLC (`/coins/bitcoin`) | Mở `/coins/bitcoin`, chuyển khung `15m`, `1h`, `1d`, bật `SMA 7` / `Bollinger` | `slug=bitcoin`, `interval=1h` | Biểu đồ `lightweight-charts` vẽ nến và đường overlay đúng, kèm `RSI(14)` / `MACD` | Đạt |
| **TC08** | Mô phỏng DCA (`/coins/bitcoin`) | Cuộn tới khối DCA Simulator, chọn số tiền và chu kỳ | `$100` mỗi `7` nến | Tính chính xác tổng số coin tích lũy, giá vốn TB, ROI% và hiện tuyên bố mô phỏng | Đạt |
| **TC09** | So sánh Đa tài sản (`/compare`) | Chọn `BTC`, `ETH`, `SOL`; chuyển `% Return` ↔ `Base 100` | `slugs=bitcoin,ethereum,solana` | Biểu đồ đa đường khớp mốc thời gian; Ma trận Pearson hiển thị $\rho \in [-1, 1]$ | Đạt |
| **TC10** | What-If Market Cap (`/compare`) | Chọn đồng coin A và vốn hóa mục tiêu của coin B | `ETH` đạt Market Cap của `BTC` | Tính giá giả định và hệ số nhân (`Multiplier`) dựa trên cung lưu hành | Đạt |
| **TC11** | Trợ lý AI — Grounding (`/analyst`) | Chọn BTC, chọn phương pháp `Phân tích kỹ thuật`, gửi câu hỏi tiếng Việt | *"Phân tích RSI, MACD của BTC khung 1h"* | Trả lời bằng tiếng Việt có 3 kịch bản Bull/Base/Bear; số liệu khớp bảng telemetry | Đạt |
| **TC12** | Trợ lý AI — Chống nhận nhầm mã tiếng Việt | Gửi câu hỏi chứa từ `"tạo"`, `"hai"`, `"cho"` viết thường | *"Cho tôi biết hai kịch bản cho Bitcoin"* | Chỉ phân tích `bitcoin` (không nhận nhầm mã token `CHO`, `HAI`, `TAO`) | Đạt |
| **TC13** | Trợ lý AI — Fallback Engine | Không cấu hình `OpenRouter:ApiKey` hoặc model `:free` timeout | Bất kỳ câu hỏi hợp lệ | Trả về báo cáo định lượng đầy đủ số liệu thật (`usedFallback = true`), không lỗi 503 | Đạt |
| **TC14** | Đăng ký & Mailpit (`/register`) | Điền email mới, mật khẩu mạnh, bấm Tạo tài khoản | Email hợp lệ, pass ≥ 8 ký tự | Trả HTTP `202` trung tính; email xác minh xuất hiện tại `http://localhost:8025` | Đạt |
| **TC15** | Chặn đăng ký sai mật khẩu | Nhập mật khẩu yếu hoặc không khớp | `123` | Form báo lỗi validation ngay tại client; API trả 400 `ProblemDetails` nếu gửi trực tiếp | Đạt |
| **TC16** | Đăng nhập Demo 1 chạm (`/login`) | Mở `/login`, bấm **"Dùng thử tài khoản Demo"** | `demo@coinbucket.local` | Đăng nhập thành công, chuyển về `/` kèm phiên hợp lệ | Đạt |
| **TC17** | Khóa tài khoản khi sai mật khẩu nhiều lần | Đăng nhập sai mật khẩu 5 lần liên tiếp | Mật khẩu sai | Kích hoạt Lockout 15 phút và ghi nhận `identity.login_attempts` | Đạt |
| **TC18** | Watchlist Đồng bộ & Paper Portfolio (`/watchlist`) | Bấm sao thêm `BTC`/`ETH`, mở `/watchlist` và bật Paper Portfolio | `BTC: 0.5`, giá vốn `45000` | Watchlist lưu DB server; Paper Portfolio tính lãi/lỗ chỉ lưu `localStorage` | Đạt |
| **TC19** | Tạo Cảnh báo giá (`/account/alerts`) | Tạo cảnh báo giá cho `BTC` với ngưỡng hợp lệ (`> 0`) | `Above`, `threshold=50000` | Cảnh báo xuất hiện ở trạng thái `Active`; nhập `<= 0` bị chặn validate | Đạt |
| **TC20** | Tự động kích hoạt Alert & Thông báo | Đặt ngưỡng chạm giá hiện tại ở chế độ `simulated`, chờ chu kỳ sync | `Above`, `threshold=1` | `PriceAlertEvaluator` chuyển alert sang `Triggered` và đẩy thông báo vào `/account/notifications` | Đạt |
| **TC21** | Quản lý Phiên & Đổi mật khẩu (`/account/security`) | Kiểm tra danh sách phiên tại `/settings/sessions` và thu hồi 1 phiên | Session ID khác | Phiên bị thu hồi mất hiệu lực refresh token ngay lập tức | Đạt |
| **TC22** | Quản lý API Keys HMAC (`/account/api-keys`) | Tạo API key mới có scope Read, sao chép secret, kiểm tra `/api/v1/account` | Header `X-CB-APIKEY`, `X-CB-SIGNATURE` | Secret chỉ hiện 1 lần lúc tạo; gọi `/api/v1/account` với chữ ký đúng trả 200 OK | Đạt |
| **TC23** | Cổng Admin & Freeze User (`/admin/users`) | Đăng nhập Admin, tìm user và thực hiện Freeze kèm lý do | `reason="Violation test"` | Tài khoản bị khóa, thu hồi phiên và sinh 1 bản ghi trong `audit.audit_entries` | Đạt |
| **TC24** | Xác minh chuỗi Audit Trail (`/admin/audit`) | Mở `/admin/audit`, bấm nút **Verify Chain** và **Export CSV** | Chuỗi log hiện tại | Trả trạng thái hợp lệ (`valid = true`), tải được file CSV | Đạt |
| **TC25** | Kiểm chứng Tuân thủ Pháp lý (`/trade`, `/wallet`, `/account/kyc`) | Truy cập trực tiếp URL `/trade`, `/wallet`, `/account/kyc` trên trình duyệt | Đường dẫn trực tiếp | Hiển thị `ComplianceRedirectNotice` khóa giao dịch/lưu ký/KYC và dẫn về trang nghiên cứu | Đạt |
