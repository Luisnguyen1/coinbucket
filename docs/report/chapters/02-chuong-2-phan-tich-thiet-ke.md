# CHƯƠNG 2. PHÂN TÍCH & THIẾT KẾ

## 2.1. PHÂN TÍCH HỆ THỐNG

### 2.1.1 Đối tượng sử dụng

**Bảng 2.1. Đối tượng sử dụng hệ thống CoinBucket**

| Đối tượng | Mô tả | Quyền & Phạm vi thao tác chính |
|---|---|---|
| **Khách (Guest)** | Người truy cập chưa đăng nhập | Xem trang Thị trường (`/`), Tổng quan (`/insights`), Bộ lọc (`/screener`), So sánh (`/compare`), Chi tiết & DCA (`/coins/$slug`), Trợ lý AI (`/analyst`), tìm kiếm `Cmd+K`, đổi tiền tệ `USD`/`VND` và ngôn ngữ `VI`/`EN`, lưu Watchlist tạm ở trình duyệt; đăng ký/đăng nhập. |
| **Người dùng đã xác thực (Authenticated User)** | Tài khoản đã đăng nhập qua JWT / Demo (`demo@coinbucket.local`) / Google OAuth / Passkey | Toàn bộ quyền của Guest + đồng bộ Watchlist lên server, quản lý Paper Portfolio cục bộ, tạo/hủy Price Alerts, nhận thông báo In-App/Email, cấu hình 2FA TOTP, Recovery Codes, Passkeys, Anti-phishing code, quản lý phiên đăng nhập, tạo API Keys HMAC, xuất dữ liệu cá nhân hoặc đóng tài khoản. |
| **Nhà phát triển / Tích hợp API (API Consumer)** | Ứng dụng/script bên ngoài gọi Public API bằng HMAC-SHA256 | Truy vấn nhóm endpoint `/api/v1/*` sử dụng bộ header `X-CB-APIKEY`, `X-CB-TIMESTAMP`, `X-CB-RECV-WINDOW`, `X-CB-SIGNATURE` theo phân quyền scope và IP whitelist. |
| **Quản trị viên (Admin)** | Tài khoản có vai trò `Admin`, truy cập khu vực `/admin` | Toàn quyền quản trị hệ thống: tìm kiếm/xem chi tiết người dùng, khóa/mở khóa (`Freeze`/`Unfreeze`), cưỡng chế đăng xuất (`Force-logout`), tra cứu và xác minh tính toàn vẹn chuỗi Audit Trail (`/admin/audit`), xuất CSV. |

Phân quyền được thực thi nghiêm ngặt tại backend bằng `.RequireAuthorization(...)` trên các endpoint Minimal API (lấy định danh người dùng từ `IUserContext` dựa trên JWT claims, tuyệt đối không tin `userId` từ request body) và trên frontend bằng route guards + ẩn/hiện menu theo trạng thái phiên.

---

### 2.1.2 Danh sách chức năng

#### A. End-user (Tra cứu, Định lượng, AI & Cá nhân hóa)
- **Thị trường & Khám phá:** Bảng xếp hạng Top 100 coin (phân trang, sắp xếp theo Rank/Giá/24h/Volume/MCap), tìm kiếm theo tên/mã, lọc theo ngành (`CoinCategories`), Global Stats, Top Gainers/Losers/Trending 24h, Sparklines 7 ngày, cập nhật giá thời gian thực qua SignalR `/hubs/market`.
- **Tổng quan Thị trường (`/insights`):** Tính chỉ số tâm lý **Sentiment Index (0–100)** từ 4 thành phần định lượng, Market Breadth (số coin tăng/đi ngang/giảm), bảng Top thanh khoản `Vol/MCap` và hiệu suất theo ngành.
- **Bộ lọc Định lượng (`/screener`):** Sàng lọc đa điều kiện (`RSI Zone`, `MACD State`, `TrendSignal`, `LiquidityTier`, `Category`, `MinScore`) trên Top 40 tài sản và xếp hạng theo `CompositeScore` (`[-100, +100]`).
- **Chi tiết & Biểu đồ (`/coins/$slug`):** Biểu đồ nến OHLC (`15m`, `1h`, `4h`, `1d`) từ TimescaleDB trên `lightweight-charts`, lớp phủ `SMA(7/25)`, `EMA(12/26)`, `Bollinger(20, 2σ)`, biểu đồ dao động `RSI(14)` / `MACD(12,26,9)`, bảng rủi ro (`Volatility`, `Max Drawdown`, `Sharpe-like`, `FDV/MCap`, `ATH Drawdown`) và công cụ giả lập **DCA Simulator**.
- **So sánh Đa tài sản (`/compare`):** So sánh 2–4 đồng tiền trên cùng trục chuẩn hóa `% Return` / `Base 100`, **Ma trận tương quan Pearson** trên giao điểm thời gian log-return, và mô phỏng **What-If Market Cap**.
- **Trợ lý AI Chống Ảo giác (`/analyst`):** Phân tích định lượng song ngữ `VI`/`EN` theo 5 phương pháp luận (`comprehensive`, `technical`, `fundamental`, `comparative`, `outlook`) gắn khối telemetry thật từ TimescaleDB.
- **Tài khoản, Watchlist & Cảnh báo:** Đăng ký xác thực email, quên/đặt lại mật khẩu, đăng nhập Demo 1 chạm, Google OAuth, Passkey, 2FA TOTP, quản lý phiên/lịch sử đăng nhập, API Keys HMAC, đồng bộ Watchlist + Paper Portfolio cục bộ, tạo/hủy Price Alerts và xem Thông báo.

#### B. Admin & Kiểm soát Tuân thủ
- **Quản trị người dùng (`/admin/users`):** Tìm kiếm/lọc người dùng, xem hồ sơ chi tiết, khóa/mở khóa tài khoản kèm lý do, cưỡng chế đăng xuất tất cả phiên.
- **Nhật ký kiểm toán toàn vẹn (`/admin/audit`):** Tra cứu các sự kiện bảo mật/quản trị nối tiếp nhau bằng mã băm SHA-256, chạy xác minh chuỗi (`Verify Chain`) phát hiện sửa đổi trái phép, xuất CSV.
- **Kiểm soát tuân thủ (`ComplianceRedirectNotice`):** Khóa hoàn toàn các đường dẫn `/trade`, `/trade/$pair`, `/wallet`, `/convert`, `/assets`, `/account/kyc`, `/account/verification` và điều hướng người dùng về các tuyến nghiên cứu an toàn.

---

### 2.1.3 Đặc tả luồng thao tác (12 chức năng trọng tâm)

Mọi thất bại nghiệp vụ tại tầng Application đều trả về `Result`/`Error` và được `IEndpoint` ánh xạ qua `result.Match(...)` sang chuẩn **RFC 7807 `ProblemDetails`** (400 Validation/Domain error, 401 Unauthorized, 403 Forbidden, 404 NotFound, 409 Conflict, 429 RateLimited).

**Chức năng 1: Đăng ký tài khoản & Xác thực Email**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Đăng ký tài khoản và xác thực email |
| Mục tiêu | Tạo tài khoản người dùng mới an toàn, chống spam và xác minh sở hữu email. |
| Người thực hiện | Khách (Guest) |
| Dữ liệu vào | `email`, `displayName`, `password`, `confirmPassword`. |
| Dữ liệu ra | Phản hồi HTTP `202 Accepted` trung tính (không tiết lộ email đã tồn tại hay chưa) + email xác thực gửi qua `EmailOutbox` (xem tại Mailpit). |
| Điều kiện trước | Chưa đăng nhập; thỏa mãn Rate Limit (`5` lượt / `10` phút theo IP). |
| Luồng chính | B1: Nhập form tại `/register`, FluentValidation kiểm tra định dạng email và độ mạnh mật khẩu. B2: Gửi `POST /api/auth/register`. B3: `Identity` băm mật khẩu bằng PBKDF2, tạo `User` với `email_confirmed = false`, phát hành token xác thực một lần và đưa email vào hàng đợi `notifications.email_messages` / `email_outbox`. B4: Người dùng mở link tại `/verify-email` → `POST /api/auth/verify-email` kích hoạt `email_confirmed = true`. |
| Luồng lỗi/ngoại lệ | Vượt ngưỡng request → HTTP 429 kèm thời gian chờ (`useRateLimitCooldown`). Token hết hạn/không hợp lệ → HTTP 400 `ProblemDetails`, cho phép gửi lại qua `POST /api/auth/resend-verification`. |
| Quy tắc/ràng buộc | Không tiết lộ sự tồn tại của email khi đăng ký/quên mật khẩu (anti-enumeration); mật khẩu băm PBKDF2. |

**Chức năng 2: Đăng nhập JWT + Refresh Token Xoay vòng & 2FA**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Đăng nhập (JWT + Refresh Cookie + 2FA) |
| Mục tiêu | Xác thực danh tính, cấp Access Token ngắn hạn và phiên làm việc an toàn. |
| Người thực hiện | Guest / User / Admin |
| Dữ liệu vào | `email`, `password` (và `totpCode` hoặc `recoveryCode` nếu bật 2FA). |
| Dữ liệu ra | Access Token JWT (hạn `15 phút`, lưu chỉ trong RAM trình duyệt) + Refresh Token xoay vòng (hạn `7 ngày`) trong cookie `HttpOnly; Secure; SameSite=Strict`. |
| Điều kiện trước | Tài khoản chưa bị khóa (`lockout_end`) và thỏa rate limit (`10` lượt / `1` phút). |
| Luồng chính | B1: Gửi `POST /api/auth/login`. B2: Kiểm tra mật khẩu và trạng thái khóa; ghi nhận bản ghi vào `identity.login_attempts`. B3: Nếu bật 2FA, trả challenge yêu cầu nhập mã TOTP 6 số hoặc Recovery Code. B4: Tạo `UserSession` + `RefreshToken` (lưu dạng hash), phát Access Token JWT và set cookie refresh. B5: Khi Access Token hết hạn, client tự động gọi `POST /api/auth/refresh` để xoay vòng token mới. |
| Luồng lỗi/ngoại lệ | Sai mật khẩu ≥ 5 lần → khóa tạm 15 phút (`Lockout`). Phát hiện dùng lại Refresh Token đã thu hồi (token reuse) → thu hồi toàn bộ họ token của phiên đó (`ADR-0004`). |
| Quy tắc/ràng buộc | Access Token không bao giờ lưu `localStorage`; Refresh Token xoay vòng một lần dùng. |

**Chức năng 3: Đăng nhập không mật khẩu bằng Passkey (WebAuthn) & Google OAuth**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Xác thực Passkey (FIDO2/WebAuthn) và liên kết Google OAuth |
| Mục tiêu | Tăng cường bảo mật chống phishing và đăng nhập nhanh trên thiết bị tin cậy. |
| Người thực hiện | Guest / Authenticated User |
| Dữ liệu vào | Challenge assertion từ trình duyệt (`@simplewebauthn/browser`) hoặc mã OAuth callback. |
| Dữ liệu ra | Cặp JWT + Refresh Cookie; bản ghi `identity.passkey_credentials` cập nhật `sign_count` và `last_used_at`. |
| Điều kiện trước | Trình duyệt hỗ trợ WebAuthn (với Passkey) hoặc đã cấu hình Google OAuth client. |
| Luồng chính | B1: Client gọi `POST /api/auth/passkeys/passwordless/options` nhận challenge. B2: Người dùng xác thực sinh trắc học/PIN trên thiết bị. B3: Gửi chữ ký tới `POST /api/auth/passkeys/passwordless/verify`. B4: Server kiểm tra public key, `sign_count`, cấp phiên đăng nhập và ghi audit. |
| Luồng lỗi/ngoại lệ | Chữ ký sai hoặc `sign_count` bất thường (dấu hiệu clone authenticator) → từ chối HTTP 401. |
| Quy tắc/ràng buộc | Public key và `credential_id` lưu nhị phân (`bytea`), cho phép thu hồi từng thiết bị. |

**Chức năng 4: Đồng bộ Dữ liệu Thị trường & Phát sóng SignalR (`Single-Leader`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Đồng bộ giá thị trường định kỳ & Push realtime |
| Mục tiêu | Cập nhật giá Top 100 coin vào TimescaleDB, xóa cache và đẩy live tick tới trình duyệt. |
| Người thực hiện | Background Worker (`MarketDataSyncWorker`) |
| Dữ liệu vào | Dữ liệu từ `CoinGeckoMarketDataProvider` hoặc `SimulatedMarketDataProvider` (mỗi 60s, hoặc 5s ở profile `simulated`). |
| Dữ liệu ra | Cập nhật `market.coins`, chèn `market.price_ticks`, vô hiệu hóa Redis cache tag `market`, push `TickerUpdated` & `CoinTickUpdated` qua `/hubs/market`. |
| Điều kiện trước | Worker giành được khóa phân tán Redis `coinbucket:market:sync-leader` (lease 15s, gia hạn mỗi 5s). |
| Luồng chính | B1: Giành lock Redis. B2: Nạp snapshot mới nhất và backfill 7–30 ngày nếu cần. B3: `MarketDataSyncService` upsert `coins` và append `price_ticks`. B4: Xóa cache theo tag `MarketCacheTags.Market`. B5: Broadcast SignalR tới group `tickers:all` và `coin:{slug}`. B6: Kích hoạt `PriceAlertEvaluator.EvaluateAsync(...)`. |
| Luồng lỗi/ngoại lệ | Instance không giữ lock → đứng chờ (`standing by`), không ghi trùng. CoinGecko trả 429 → ghi log warning `[LoggerMessage]`, giữ dữ liệu cũ hoặc dùng profile `Simulated`. |
| Quy tắc/ràng buộc | Mọi trường giá/vốn hóa/khối lượng dùng `decimal` / `numeric(38,18)`. |

**Chức năng 5: Tra cứu, Tìm kiếm, Lọc ngành & Quy đổi Tiền tệ (`/`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Tra cứu danh sách tiền mã hóa phân trang |
| Mục tiêu | Giúp người dùng tìm kiếm, sắp xếp, lọc theo ngành và xem giá theo USD hoặc VND. |
| Người thực hiện | Guest / User |
| Dữ liệu vào | `page`, `pageSize` (1–250), `sort`, `search`, `category`, `currency` (`USD`/`VND`). |
| Dữ liệu ra | `PagedResult<CoinSummaryDto>` gồm danh sách coin, tổng số dòng và sparkline 7 ngày. |
| Điều kiện trước | Dữ liệu thị trường và tỷ giá `market.fx_rates` đã được đồng bộ. |
| Luồng chính | B1: Gọi `GET /api/market/coins` kèm tham số lọc. B2: `GetCoinsValidator` kiểm tra hợp lệ. B3: `GetCoinsHandler` đọc cache `HybridCache` (`market:coins:...`, chỉ cache bản USD để tránh phình cache). B4: `IFxService` nhân tỷ giá `VND/USD` nếu `currency=VND`. B5: UI cập nhật thêm tick live từ SignalR. |
| Luồng lỗi/ngoại lệ | `pageSize > 250` hoặc `sort` không hợp lệ → HTTP 400 với danh sách field lỗi. |
| Quy tắc/ràng buộc | Đọc từ DB dùng `.AsNoTracking()` + projection sang DTO; không fan-out cache theo tiền tệ. |

**Chức năng 6: Xem Chi tiết Đồng tiền, Biểu đồ Nến & DCA Simulator (`/coins/$slug`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Phân tích kỹ thuật chi tiết & Mô phỏng tích lũy DCA |
| Mục tiêu | Cung cấp biểu đồ nến OHLC đa khung thời gian, bộ chỉ báo kỹ thuật/rủi ro và mô phỏng DCA. |
| Người thực hiện | Guest / User |
| Dữ liệu vào | `slug` (vd `bitcoin`), `interval` (`15m`, `1h`, `4h`, `1d`), `limit`; cấu hình DCA (`amount`, `stepCandles`). |
| Dữ liệu ra | Chuỗi nến OHLC, đối tượng phân tích `QuantitativeIndicators` (`RSI`, `MACD`, `BB`, `Volatility`, `Sharpe`, `MaxDrawdown`, `CompositeScore`), bộ đếm lượt xem theo giờ. |
| Điều kiện trước | Đồng tiền `slug` tồn tại trong `market.coins`. |
| Luồng chính | B1: Gọi song song `GET /api/market/coins/{slug}`, `candles`, `analysis` và `POST /api/market/coins/{slug}/view`. B2: `TimescaleCandleReader` đọc từ `market.candles_1h`/`candles_1d` (hoặc `time_bucket` trực tiếp cho `15m`/`4h`). B3: UI vẽ nến bằng `lightweight-charts`, bật/tắt overlay SMA/EMA/Bollinger và chạy `dca-simulator.tsx` phía client. |
| Luồng lỗi/ngoại lệ | `slug` không tồn tại → `MarketErrors.CoinNotFound` (HTTP 404). Thiếu nến (< 15 cho RSI hoặc < 35 cho MACD) → chỉ báo trả `null` an toàn, UI ẩn/chú thích rõ. |
| Quy tắc/ràng buộc | `RecordCoinViewHandler` gộp lượt xem theo bucket giờ (`ExecuteUpdateAsync`) tránh phình log; DCA luôn kèm tuyên bố chỉ mang tính mô phỏng. |

**Chức năng 7: Tổng quan Tâm lý Thị trường (`/insights`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Phân tích vĩ mô & Chỉ số Tâm lý Thị trường (0–100) |
| Mục tiêu | Đo lường mức độ hưng phấn/sợ hãi và phân bổ dòng tiền toàn thị trường. |
| Người thực hiện | Guest / User |
| Dữ liệu vào | Snapshot toàn thị trường + nến `1h` của Bitcoin từ TimescaleDB. |
| Dữ liệu ra | `SentimentIndex` (0–100), `SentimentRegime` (`extreme_fear`..`extreme_greed`), 4 điểm thành phần, Market Breadth, Top Liquidity Leaders, hiệu suất theo ngành. |
| Điều kiện trước | Có ít nhất dữ liệu coin đang hoạt động trong `market.coins`. |
| Luồng chính | B1: Client gọi `GET /api/market/intelligence`. B2: `GetMarketIntelligenceHandler` kiểm tra `HybridCache` (`market:intelligence`, TTL 30s). B3: Tính Breadth (30%), Momentum từ BTC RSI-14 (35%), Stability từ biến động BTC (20%), Liquidity toàn thị trường (15%). B4: Render đồng hồ đo (gauge) và các bảng xếp hạng. |
| Luồng lỗi/ngoại lệ | Thiếu nến BTC → tự fallback momentum theo biến động 24h trung bình gia quyền vốn hóa. |
| Quy tắc/ràng buộc | Mỗi điểm thành phần được `clamp` chặt trong `[0, 100]`. |

**Chức năng 8: Bộ lọc Định lượng Đa tiêu chí (`/screener`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Sàng lọc tài sản theo chỉ báo kỹ thuật & thanh khoản |
| Mục tiêu | Cho phép nhà nghiên cứu lọc nhanh các coin thỏa mãn tổ hợp điều kiện kỹ thuật. |
| Người thực hiện | Guest / User |
| Dữ liệu vào | `rsiZone`, `macdState`, `trendSignal`, `liquidityTier`, `category`, `minScore`. |
| Dữ liệu ra | Danh sách coin đạt điều kiện (trích từ Top 40 theo vốn hóa), sắp xếp giảm dần theo `CompositeScore`. |
| Điều kiện trước | Dữ liệu nến `1h` của Top 40 coins sẵn sàng. |
| Luồng chính | B1: Người dùng chọn bộ lọc tại `/screener`. B2: `GET /api/market/screener` nạp tập nền từ `HybridCache` (`market:screener:base`, TTL 60s). B3: Áp dụng `ScoreCoin` (6 nhân tố) và lọc theo các tham số truy vấn. B4: Hiển thị bảng kết quả kèm nút chuyển nhanh sang `/compare` hoặc `/analyst`. |
| Luồng lỗi/ngoại lệ | Không có tài sản khớp điều kiện → trả mảng rỗng, UI gợi ý nút đặt lại bộ lọc. |
| Quy tắc/ràng buộc | `CompositeScore` giới hạn trong `[-100, +100]`; phân tích thống nhất trên khung `1h`. |

**Chức năng 9: So sánh Đa tài sản, Ma trận Pearson & What-If (`/compare`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | So sánh tương quan & Giả lập vốn hóa đa tài sản |
| Mục tiêu | Đối chiếu hiệu suất tương đối, độ tương quan biến động và định giá giả định giữa 2–4 coin. |
| Người thực hiện | Guest / User |
| Dữ liệu vào | `slugs` (2–4 đồng tiền), `interval`, `limit`. |
| Dữ liệu ra | Chuỗi giá chuẩn hóa `% Return` và `Base 100`, **Ma trận tương quan Pearson** `ComputeCorrelationMatrix`, thông số nguồn cung cho What-If Simulator. |
| Điều kiện trước | Chọn tối thiểu 2 đồng tiền hợp lệ. |
| Luồng chính | B1: Người dùng chọn 2–4 coin (hoặc nhấn "So sánh" từ bảng). B2: Gọi `GET /api/market/analysis/compare`. B3: Backend đồng bộ các mốc thời gian giao nhau (`commonTimes`), tính log-return và hệ số tương quan $\rho_{A,B} \in [-1, 1]$. B4: UI vẽ biểu đồ đa đường và cho phép chọn cặp coin A/B trong khối What-If Market Cap. |
| Luồng lỗi/ngoại lệ | Số coin < 2 hoặc > 4 → HTTP 400 validation error. Cặp coin có < 3 điểm thời gian trùng → hệ số tương quan trả `null` ("Không đủ điểm giao"). |
| Quy tắc/ràng buộc | Mọi hệ số tương quan được `clamp` về `[-1, 1]`. |

**Chức năng 10: Trợ lý Nghiên cứu AI Chống Ảo giác (`/analyst`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Phân tích định lượng bằng AI có Telemetry Grounding |
| Mục tiêu | Tổng hợp nhận định học thuật bám sát số liệu thật từ TimescaleDB, tuyệt đối không bịa số. |
| Người thực hiện | Guest / User |
| Dữ liệu vào | `messages` (lịch sử hội thoại), `focusSlugs`, `interval`, `methodology`, `preferredModel`. |
| Dữ liệu ra | Báo cáo Markdown (`reply`), danh sách coin đã phân tích, `modelUsed`, cờ `usedFallback` và khối số liệu bằng chứng kèm theo. |
| Điều kiện trước | Tin nhắn hợp lệ (không rỗng). |
| Luồng chính | B1: Gửi `POST /api/market/analysis/chat`. B2: `ResolveTargetSlugs` nhận diện tối đa 4 coin (bảo vệ 41 mã ngắn dễ trùng tiếng Việt như `AI`, `CHO`, `HAI`, `TAO`). B3: Nạp tối đa 120 nến, chạy `QuantitativeIndicators` và tải ngữ cảnh vĩ mô + tỷ giá VND. B4: Đóng gói khối `REAL-TIME COINBUCKET MARKET TELEMETRY` vào System Prompt (`Temperature = 0.15`), gọi chuỗi model `:free` trên OpenRouter. B5: Nếu lỗi/hết quota/thiếu key → chạy `BuildDeterministicFallbackReport`. |
| Luồng lỗi/ngoại lệ | Model trả HTTP 429, timeout > 18s hoặc rỗng `content` → lập tức chuyển sang model kế tiếp trong ngân sách 38s, cuối cùng rơi về `quantitative-fallback-engine` nên không bao giờ trả lỗi 503. |
| Quy tắc/ràng buộc | Luôn kèm 3 kịch bản Bull/Base/Bear, mốc vô hiệu hóa và tuyên bố miễn trừ trách nhiệm. |

**Chức năng 11: Watchlist Đồng bộ, Paper Portfolio & Cảnh báo Giá (`/watchlist`, `/account/alerts`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Theo dõi danh mục cá nhân & Cảnh báo giá tự động |
| Mục tiêu | Lưu danh sách coin quan tâm và tự động thông báo khi giá chạm ngưỡng đặt trước. |
| Người thực hiện | Authenticated User (riêng Watchlist hỗ trợ lưu tạm cho Guest rồi đồng bộ) |
| Dữ liệu vào | `slug`, loại cảnh báo (`above`, `below`, `change_pct`), `thresholdValue`. |
| Dữ liệu ra | Danh sách `WatchlistItem` / `PriceAlert`; thông báo `Notification` (In-App + Email) khi điều kiện kích hoạt. |
| Điều kiện trước | Đã đăng nhập (cho sync server và alerts); `thresholdValue > 0`. |
| Luồng chính | B1: Thêm/xóa coin qua `PUT/DELETE /api/market/watchlist/{slug}`. B2: Tạo cảnh báo qua `POST /api/market/alerts`. B3: Sau mỗi chu kỳ đồng bộ giá, `PriceAlertEvaluator` đối chiếu alert `Active`, cập nhật trạng thái `Triggered` (lưu `SaveChangesAsync` trước để không bắn trùng), rồi gọi `INotificationsApi.NotifyUserAsync(...)`. |
| Luồng lỗi/ngoại lệ | Ngưỡng ≤ 0 hoặc slug sai → HTTP 400/404. Lỗi gửi thông báo được bắt log, không làm gãy chu kỳ đồng bộ thị trường. |
| Quy tắc/ràng buộc | Paper Portfolio tính lãi/lỗ chỉ lưu cục bộ (`localStorage`), hoàn toàn phi lưu ký; alert kích hoạt xong chuyển terminal state `Triggered`. |

**Chức năng 12: Quản trị Người dùng & Kiểm toán Toàn vẹn (`/admin/users`, `/admin/audit`)**

| Trường | Đặc tả |
|---|---|
| Tên chức năng | Điều hành tài khoản & Xác minh Audit Trail nối chuỗi băm |
| Mục tiêu | Cho phép Admin xử lý tài khoản vi phạm và chứng minh nhật ký hệ thống không bị chỉnh sửa ngầm. |
| Người thực hiện | Admin (Role `Admin`) |
| Dữ liệu vào | Bộ lọc tìm kiếm user/audit, `reason` khi khóa tài khoản, hoặc yêu cầu `GET /api/audit/verify`. |
| Dữ liệu ra | Danh sách user/audit log, kết quả xác minh chuỗi (`valid`, `checkedEntries`, `brokenAtId`), file xuất CSV. |
| Điều kiện trước | Đã đăng nhập với quyền `Admin`. |
| Luồng chính | B1: Admin khóa tài khoản (`POST /api/auth/admin/users/{id}/freeze`) kèm lý do bắt buộc → hệ thống khóa user, thu hồi phiên và gọi `IAuditLog.AppendAsync(...)` dưới `pg_advisory_xact_lock` tính `hash = SHA256(previous_hash + payload)`. B2: Khi kiểm tra tại `/admin/audit`, bấm "Xác minh chuỗi" (`GET /api/audit/verify`) để duyệt lại toàn bộ chuỗi từ bản ghi gốc. |
| Luồng lỗi/ngoại lệ | Tài khoản thường truy cập `/admin/*` → HTTP 403 Forbidden. Nếu có bản ghi bị sửa trực tiếp trong DB → `Verify` chỉ rõ `brokenAtId`. |
| Quy tắc/ràng buộc | Bảng `audit.audit_entries` chỉ cho phép nối thêm (append-only), mọi thao tác quản trị đều phải để lại dấu vết kiểm toán. |

---

## 2.2. THIẾT KẾ GIAO DIỆN & LUỒNG MÀN HÌNH

### 2.2.1 Sơ đồ Sitemap / Screen-flow

Giao diện React SPA (`frontend/src/routes/`) được tổ chức theo TanStack File-Based Routing gồm 43 file route, phân thành 4 nhánh điều hướng rõ ràng:
1. **Nhánh Công khai (Public):** `/`, `/insights`, `/screener`, `/compare`, `/coins/$slug`, `/analyst`.
2. **Nhánh Xác thực & Cá nhân hóa (Researcher / Account):** `/login`, `/register`, `/forgot-password`, `/reset-password`, `/verify-email`, `/auth/callback`, `/watchlist`, `/account/*`, `/settings/*`.
3. **Nhánh Quản trị & Tài liệu hệ thống (Admin & Docs):** `/admin`, `/admin/users`, `/admin/audit`, cùng Scalar OpenAPI (`/scalar`) và Health UI (`/health`).
4. **Nhánh Khóa Tuân thủ (Compliance Gate):** `/trade`, `/trade/$pair`, `/wallet`, `/convert`, `/assets`, `/account/kyc`, `/account/verification` — đều trỏ chung về `ComplianceRedirectNotice`.

![Sơ đồ Sitemap và Luồng màn hình hệ thống CoinBucket](../assets/sitemap.png)

*Hình 2.1. Sơ đồ sitemap và luồng màn hình hệ thống CoinBucket*

---

### 2.2.2 Danh sách màn hình

**Bảng 2.2. Danh sách các màn hình chính của hệ thống CoinBucket**

| Mã MH | Tên màn hình & Đường dẫn | Đối tượng | Mô tả ngắn |
|---|---|---|---|
| **MH01** | Thị trường (`/`) | Mọi người dùng | Bảng giá Top 100 coin, ticker marquee SignalR, Global Stats, Top tăng/giảm/trending, lọc ngành, sparklines, `USD`/`VND`. |
| **MH02** | Tổng quan Thị trường (`/insights`) | Mọi người dùng | Đồng hồ Sentiment Index (0–100) + 4 thành phần, Market Breadth, Top thanh khoản `Vol/MCap`, hiệu suất ngành. |
| **MH03** | Bộ lọc Định lượng (`/screener`) | Mọi người dùng | Bộ lọc đa tiêu chí (`RSI`, `MACD`, `TrendSignal`, `Liquidity`, `MinScore`), bảng xếp hạng theo `CompositeScore`. |
| **MH04** | So sánh Đa tài sản (`/compare`) | Mọi người dùng | So sánh 2–4 coin (`% Return` / `Base 100`), Ma trận tương quan Pearson, What-If Market Cap Simulator. |
| **MH05** | Chi tiết Coin & DCA (`/coins/$slug`) | Mọi người dùng | Biểu đồ nến `lightweight-charts` (`15m/1h/4h/1d`), overlay SMA/EMA/BB, RSI/MACD, rủi ro định lượng, DCA Simulator. |
| **MH06** | Trợ lý Nghiên cứu AI (`/analyst`) | Mọi người dùng | Giao diện hội thoại AI theo 5 phương pháp luận, nạp telemetry thật từ DB, hiển thị bằng chứng & lịch sử phiên. |
| **MH07** | Đăng nhập (`/login`) | Guest | Đăng nhập email/mật khẩu, nút dùng thử Demo (`demo@coinbucket.local`), Google OAuth, Passkey, thách thức 2FA. |
| **MH08** | Đăng ký & Xác minh (`/register`, `/verify-email`) | Guest | Form đăng ký kiểm tra chính sách mật khẩu trực quan, màn hình chờ xác nhận email và kích hoạt token. |
| **MH09** | Quên & Đặt lại mật khẩu (`/forgot-password`, `/reset-password`) | Guest | Nhập email nhận link reset (Mailpit), đặt mật khẩu mới và tự đăng xuất phiên cũ. |
| **MH10** | Theo dõi & Paper Portfolio (`/watchlist`) | Guest / User | Danh sách coin yêu thích đồng bộ server + chế độ Paper Portfolio giả lập lưu cục bộ (phi lưu ký). |
| **MH11** | Cảnh báo giá (`/account/alerts`) | User | Tạo cảnh báo `Above` / `Below` / `Change%`, theo dõi trạng thái `Active` / `Triggered` / `Canceled`. |
| **MH12** | Thông báo (`/account/notifications`) | User | Hộp thư thông báo in-app (khi alert chạm giá hoặc bảo mật) và cài đặt kênh nhận Email / In-App. |
| **MH13** | Hồ sơ & Bảo mật (`/account/profile`, `/account/security`) | User | Cập nhật tên hiển thị, ngôn ngữ, tiền tệ mặc định, bật/tắt 2FA TOTP, mã khôi phục, Passkeys, Anti-phishing code. |
| **MH14** | Phiên & Lịch sử đăng nhập (`/settings/sessions`, `/settings/login-history`) | User | Xem thiết bị đang đăng nhập, thu hồi từng phiên hoặc tất cả phiên; tra cứu lịch sử đăng nhập theo IP/vị trí. |
| **MH15** | Quản lý API Keys (`/account/api-keys`, `/settings/api-keys`) | User | Tạo API key HMAC có scope và IP whitelist, hiển thị secret một lần duy nhất, thu hồi key. |
| **MH16** | Quản trị Người dùng (`/admin/users`) | Admin | Tìm kiếm tài khoản, xem trạng thái xác thực/2FA/khóa, Freeze/Unfreeze kèm lý do, Force-logout. |
| **MH17** | Nhật ký Kiểm toán (`/admin/audit`) | Admin | Tra cứu bảng `audit_entries`, kiểm tra toàn vẹn chuỗi SHA-256 (`Verify`), xuất file CSV. |
| **MH18** | Thông báo Tuân thủ (`/trade`, `/wallet`, `/convert`, `/assets`, `/account/kyc`) | Mọi người dùng | Màn hình `ComplianceRedirectNotice` thông báo tính năng giao dịch/lưu ký/KYC đã vô hiệu hóa và điều hướng về 4 trang nghiên cứu. |

---

### 2.2.3 Screenshot giao diện (Chụp thực tế từ hệ thống đang chạy)

Các ảnh chụp dưới đây được ghi nhận trực tiếp từ hệ thống CoinBucket vận hành tại `http://localhost:5174` kết nối Backend API `http://localhost:5080`, PostgreSQL/TimescaleDB và Redis.

#### MH01 — Trang chủ Thị trường (`/`)
- **Thành phần & Input/Validate:** Thanh điều hướng 6 mục nghiên cứu, nút chấm xanh `Trực tiếp` (SignalR), ô tìm kiếm nhanh (`Ctrl+K`), bộ chuyển `USD`/`VND`, `VI`/`EN`, theme sáng/tối; dải ticker chạy liên tục, 4 thẻ Global Stats, 3 khối Top Tăng giá / Giảm giá / Xu hướng tra cứu, thanh lọc theo ngành (`Layer 1 (L1)`…) và bảng xếp hạng có sparkline 7 ngày.

![MH01 - Trang chủ Thị trường CoinBucket](../assets/mh01_market.png)

*Hình 2.2. Giao diện Trang chủ Thị trường (`/`)*

#### MH02 — Tổng quan & Tín hiệu Thị trường (`/insights`)
- **Thành phần & Input/Validate:** Đồng hồ đo **Chỉ số Tâm lý Thị trường (0–100)** kèm nhãn trạng thái (`Sợ hãi`, `Trung tính`, `Tham lam`…), 4 thanh tiến trình thành phần (`Độ rộng`, `Động lượng BTC`, `Độ ổn định`, `Thanh khoản`), khối **Độ rộng Thị trường (24h)**, nút hỏi AI về toàn cảnh thị trường, và bảng **Top Thanh khoản Dẫn đầu** theo tỷ lệ `KL/Vốn hóa`.

![MH02 - Tổng quan và Tín hiệu Thị trường](../assets/mh02_insights.png)

*Hình 2.3. Giao diện Tổng quan Thị trường (`/insights`)*

#### MH03 — Bộ lọc Định lượng (`/screener`)
- **Thành phần & Input/Validate:** Các dropdown/chip lọc (`RSI Zone`, `MACD State`, `TrendSignal`, `LiquidityTier`, `Ngành`, `Điểm tối thiểu`), nút xóa bộ lọc và bảng xếp hạng Top 40 coin theo `CompositeScore` kèm nút chuyển nhanh sang So sánh hoặc AI.

![MH03 - Bộ lọc Định lượng](../assets/mh03_screener.png)

*Hình 2.4. Giao diện Bộ lọc Định lượng (`/screener`)*

#### MH04 — So sánh Đa tài sản & Tương quan (`/compare`)
- **Thành phần & Input/Validate:** Bộ chọn 2–4 đồng tiền, nút chuyển chế độ biểu đồ `% Return` / `Base 100`, chọn khung thời gian, **Ma trận tương quan Pearson** và khối **What-If Market Cap Simulator** cho phép tính giá giả định khi tài sản A đạt vốn hóa của tài sản B.

![MH04 - So sánh Đa tài sản và Ma trận Tương quan](../assets/mh04_compare.png)

*Hình 2.5. Giao diện So sánh Đa tài sản (`/compare`)*

#### MH05 — Chi tiết Đồng tiền, Biểu đồ & DCA (`/coins/bitcoin`)
- **Thành phần & Input/Validate:** Header thông tin giá/biến động 24h, nút thêm Watchlist/So sánh/Phân tích AI; biểu đồ nến `lightweight-charts` có nút bật/tắt `SMA 7`, `SMA 25`, `EMA 12`, `Bollinger` và chọn khung `15m`/`1h`/`4h`/`1d`; biểu đồ dao động `RSI(14)` / `MACD(12,26,9)`; bảng thống kê tokenomics và công cụ DCA Simulator bên dưới.

![MH05 - Chi tiết Đồng tiền Bitcoin và Biểu đồ Nến](../assets/mh05_coin_detail.png)

*Hình 2.6. Giao diện Chi tiết Đồng tiền Bitcoin (`/coins/bitcoin`)*

#### MH06 — Trợ lý Nghiên cứu AI Chống Ảo giác (`/analyst`)
- **Thành phần & Input/Validate:** Cột trái lưu lịch sử phiên nghiên cứu; thanh chọn 5 phương pháp luận (`Tổng hợp toàn diện`, `Phân tích kỹ thuật`, `Cơ bản & Tokenomics`, `So sánh đa đồng tiền`, `Kịch bản & Rủi ro`), bộ chọn coin trọng tâm, khung thời gian (`1h`/`4h`/`1d`), chọn model OpenRouter (`Nemotron 3.5 Lightning (Free)`…), khối **Dữ liệu tham chiếu trực tiếp** hiển thị sẵn các chỉ số thật (`RSI`, `MACD`, `Vol`, `Liq`, `Score`), và các câu hỏi gợi ý nhanh.

![MH06 - Trợ lý Nghiên cứu AI](../assets/mh06_analyst.png)

*Hình 2.7. Giao diện Trợ lý Nghiên cứu AI (`/analyst`)*

#### MH07 — Đăng nhập Tài khoản (`/login`)
- **Thành phần & Input/Validate:** Ô nhập Email (kiểm tra định dạng) và Mật khẩu (nút hiện/ẩn), nút **Đăng nhập**, nút **"Dùng thử tài khoản Demo"** (`demo@coinbucket.local`) giúp hội đồng chấm bài trải nghiệm ngay bằng 1 cú nhấp, tùy chọn đăng nhập Passkey và Google OAuth.

![MH07 - Đăng nhập Tài khoản](../assets/mh07_login.png)

*Hình 2.8. Giao diện Đăng nhập (`/login`)*

#### MH08 — Danh sách Theo dõi & Paper Portfolio (`/watchlist`)
- **Thành phần & Input/Validate:** Hiển thị các đồng tiền được gắn sao (`Bitcoin`, `Ethereum`) đồng bộ với server, nút mở **Paper Portfolio** (nhập số lượng nắm giữ và giá vốn giả lập lưu cục bộ trên trình duyệt), nút chuyển nhanh sang So sánh hoặc Phân tích AI.

![MH08 - Danh sách Theo dõi](../assets/mh08_watchlist.png)

*Hình 2.9. Giao diện Danh sách Theo dõi (`/watchlist`)*

#### MH09 — Cảnh báo Giá (`/account/alerts`)
- **Thành phần & Input/Validate:** Form tạo cảnh báo mới (chọn đồng tiền, điều kiện giá vượt trên / xuống dưới / biến động %, nhập ngưỡng số dương > 0 có validate), danh sách cảnh báo theo trạng thái và nút hủy cảnh báo.

![MH09 - Cảnh báo Giá](../assets/mh09_alerts.png)

*Hình 2.10. Giao diện Cảnh báo Giá (`/account/alerts`)*

#### MH10 — Cài đặt Bảo mật Tài khoản (`/account/security`)
- **Thành phần & Input/Validate:** Quản lý xác thực hai lớp 2FA (mã QR TOTP + Recovery Codes), đăng ký/thu hồi Passkey (WebAuthn), thiết lập mã chống giả mạo email (Anti-phishing code), đổi mật khẩu và quản lý phiên đăng nhập.

![MH10 - Bảo mật Tài khoản](../assets/mh10_security.png)

*Hình 2.11. Giao diện Bảo mật Tài khoản (`/account/security`)*

#### MH11 — Thông báo Hệ thống (`/account/notifications`)
- **Thành phần & Input/Validate:** Danh sách thông báo in-app (kèm trạng thái đã đọc/chưa đọc, nút đánh dấu tất cả đã đọc) và bảng tùy chọn bật/tắt nhận thông báo qua Email hoặc In-App theo từng danh mục.

![MH11 - Thông báo Hệ thống](../assets/mh11_notifications.png)

*Hình 2.12. Giao diện Thông báo Hệ thống (`/account/notifications`)*

#### MH12 — Màn hình Kiểm soát Tuân thủ (`/trade`)
- **Thành phần & Input/Validate:** Hiển thị huy hiệu *"Chỉ tra cứu & nghiên cứu dữ liệu"*, thông báo *"Tính năng giao dịch & lưu ký tài sản không khả dụng"* giải thích lý do tuân thủ pháp luật Việt Nam, kèm 4 nút điều hướng an toàn về Thị trường, So sánh Coin, Bộ lọc Kỹ thuật và Trợ lý AI.

![MH12 - Thông báo Kiểm soát Tuân thủ trên route /trade](../assets/mh12_compliance.png)

*Hình 2.13. Giao diện Kiểm soát Tuân thủ `ComplianceRedirectNotice` (`/trade`)*

---

## 2.3. THIẾT KẾ CƠ SỞ DỮ LIỆU

Hệ thống sử dụng **PostgreSQL 17 + TimescaleDB**, tuân thủ nguyên tắc **Schema Isolation** (mỗi module sở hữu một schema độc lập; không đặt khóa ngoại FK xuyên schema mà chỉ lưu tham chiếu ID logic). Tổng cộng có **58 bảng thực thể EF Core** trải trên 8 schema (`market`: 8 bảng, `identity`: 14 bảng gồm 7 bảng mở rộng + 7 bảng ASP.NET Identity, `audit`: 2 bảng, `notifications`: 4 bảng, và 4 schema nền kiến trúc/compliance-gated gồm `kyc`: 9 bảng, `ledger`: 6 bảng, `trading`: 8 bảng, `wallet`: 7 bảng) cùng **2 Continuous Aggregates** (`market.candles_1h`, `market.candles_1d`) — vượt xa yêu cầu tối thiểu 25 bảng của học phần.

### 2.3.1 Mô hình ERD

![Mô hình ERD tổng thể hệ thống CoinBucket](../assets/erd.png)

*Hình 2.14. Mô hình thực thể kết hợp (Logical ERD) của hệ thống CoinBucket (xuất từ [coinbucket-erd.drawio](file:///c:/Users/Manh/Desktop/Project/coinbucket/docs/diagrams/coinbucket-erd.drawio))*

---

### 2.3.2 Lược đồ cơ sở dữ liệu RDM

Quy ước ký hiệu: `cột_gạch_chân` (in đậm) là khóa chính (PK), `#cột` là khóa ngoại cùng schema (FK), `^cột` là tham chiếu ID logic tới module khác (không tạo FK vật lý).

**Schema `market` (Hoạt động chính — 8 bảng + 2 Continuous Aggregates):**
- `market.coins` (**`id`**, `external_id`, `slug`, `symbol`, `name`, `image_url`, `rank`, `price_usd`, `change24h_pct`, `market_cap_usd`, `volume24h_usd`, `high24h_usd`, `low24h_usd`, `circulating_supply`, `total_supply`, `max_supply`, `ath_usd`, `ath_date`, `categories_synced_at`, `last_updated_at`)
- `market.price_ticks` (**`#coin_id`**, **`time`**, `price_usd`, `volume24h_usd`) — *TimescaleDB Hypertable*
- `market.coin_categories` (**`id`**, `external_id`, `name`)
- `market.coin_category_links` (**`#coin_id`**, **`#category_id`**)
- `market.coin_view_counts` (**`#coin_id`**, **`hour`**, `view_count`)
- `market.fx_rates` (**`currency`**, `rate_per_usd`, `updated_at`)
- `market.watchlist_items` (**`^user_id`**, **`#coin_id`**, `added_at`)
- `market.price_alerts` (**`id`**, `^user_id`, `#coin_id`, `kind`, `threshold_value`, `threshold_pct`, `status`, `trigger_price`, `created_at`, `triggered_at`, `canceled_at`)

**Schema `identity` (Hoạt động chính — 14 bảng):**
- `identity.users` (**`id`**, `email`, `normalized_email`, `user_name`, `normalized_user_name`, `password_hash`, `display_name`, `email_confirmed`, `two_factor_enabled`, `two_factor_secret`, `anti_phishing_code`, `preferred_currency`, `language`, `theme`, `time_zone`, `access_failed_count`, `lockout_enabled`, `lockout_end`, `security_stamp`, `concurrency_stamp`, `created_at`)
- `identity.user_sessions` (**`id`**, `#user_id`, `device_name`, `device_type`, `ip_address`, `country`, `city`, `user_agent`, `created_at`, `last_seen_at`, `revoked_at`, `revoked_reason`)
- `identity.refresh_tokens` (**`id`**, `#user_id`, `#session_id`, `token_hash`, `replaced_by_token_id`, `browser`, `os`, `device_name`, `ip_address`, `user_agent_fingerprint`, `created_at`, `expires_at`, `revoked_at`)
- `identity.passkey_credentials` (**`id`**, `#user_id`, `credential_id`, `public_key`, `sign_count`, `label`, `transports`, `created_at`, `last_used_at`, `revoked_at`)
- `identity.recovery_codes` (**`id`**, `#user_id`, `code_hash`, `created_at`, `used_at`)
- `identity.login_attempts` (**`id`**, `#user_id`, `#session_id`, `email_hash`, `method`, `succeeded`, `failure_reason`, `ip_address`, `country`, `city`, `device_name`, `user_agent`, `occurred_at`)
- `identity.known_devices` (**`id`**, `#user_id`, `device_hash`, `first_seen_at`, `last_seen_at`)
- `identity.api_keys` (**`id`**, `#user_id`, `key_id`, `label`, `scopes`, `secret_ciphertext`, `created_at`, `expires_at`, `last_used_at`, `last_used_ip`, `revoked_at`)
- Cùng 6 bảng chuẩn của ASP.NET Core Identity: `identity.roles`, `identity.role_claims`, `identity.user_claims`, `identity.user_logins`, `identity.user_roles`, `identity.user_tokens`.

**Schema `audit` (Hoạt động chính — 2 bảng):**
- `audit.audit_entries` (**`id`**, `occurred_at`, `actor_type`, `^actor_user_id`, `action`, `subject_type`, `subject_id`, `ip_address`, `user_agent`, `before_json`, `after_json`, `previous_hash`, `hash`)
- `audit.user_anonymizations` (**`id`**, `^original_user_id`, `anonymous_id`, `created_at`, `closed_at`)

**Schema `notifications` (Hoạt động chính — 4 bảng):**
- `notifications.notifications` (**`id`**, `^user_id`, `type`, `category`, `title`, `body`, `data`, `read_at`, `created_at`)
- `notifications.notification_preferences` (**`^user_id`**, **`category`**, `email_enabled`, `in_app_enabled`, `updated_at`)
- `notifications.email_messages` (**`id`**, `^user_id`, `to_email`, `template_key`, `template_version`, `locale`, `category`, `dedup_key`, `model_json`, `status`, `attempts`, `next_attempt_at`, `locked_until`, `last_error`, `created_at`, `sent_at`)
- `notifications.email_outbox` (**`id`**, `^user_id`, `to_email`, `template`, `locale`, `category`, `subject`, `body_html`, `body_text`, `template_params`, `status`, `attempts`, `next_attempt_at`, `last_error`, `created_at`, `sent_at`)

**Các schema nền kiến trúc đã khóa giao dịch trên UI vì tuân thủ (30 bảng):**
- `trading` (8 bảng): `pairs`, `orders`, `trade_executions`, `fee_tiers`, `user_fee_tiers`, `portfolio_snapshots`, `command_log`, `engine_snapshots`.
- `ledger` (6 bảng): `assets`, `accounts`, `journal_entries`, `postings`, `adjustments`, `integrity_checks`.
- `wallet` (7 bảng): `networks`, `asset_networks`, `deposit_addresses`, `deposits`, `withdrawals`, `custody_movements`, `reconciliation_checks`.
- `kyc` (9 bảng): `applicants`, `verifications`, `kyc_reviews`, `review_notes`, `tier_limits`, `limit_usages`, `limit_consumptions`, `provider_webhook_events`, `expiry_reminders`.

---

### 2.3.3 Data Dictionary (Đặc tả các bảng cốt lõi)

Kiểu dữ liệu dưới đây được trích trực tiếp từ các EF Core Migration Snapshot trên PostgreSQL 17. Cột `Null`: `✓` = cho phép rỗng.

#### Nhóm 1: Schema `market` (Dữ liệu thị trường & Chuỗi thời gian)

**1. Bảng `market.coins`** — Danh mục Top đồng tiền mã hóa và snapshot giá mới nhất.

| Cột | Kiểu (PostgreSQL) | Khóa | Null | Mô tả / Ràng buộc |
|---|---|---|---|---|
| `id` | `uuid` | PK | | Định danh UUID v7 (`Guid.CreateVersion7()`) |
| `external_id` | `varchar(128)` | UK | | Mã định danh từ nhà cung cấp (vd `bitcoin`) |
| `slug` | `varchar(128)` | UK | | Đường dẫn thân thiện URL, duy nhất |
| `symbol` | `varchar(32)` | | | Ký hiệu mã coin (vd `BTC`, `ETH`) |
| `name` | `varchar(128)` | | | Tên đầy đủ của đồng tiền |
| `image_url` | `varchar(512)` | | ✓ | URL biểu tượng đồng tiền |
| `rank` | `integer` | IX | ✓ | Thứ hạng theo vốn hóa thị trường |
| `price_usd` | `numeric(38,18)` | | | Giá USD mới nhất |
| `change24h_pct` | `numeric(38,18)` | | ✓ | Biến động giá 24 giờ (%) |
| `market_cap_usd` | `numeric(38,18)` | | ✓ | Vốn hóa thị trường (USD) |
| `volume24h_usd` | `numeric(38,18)` | | ✓ | Khối lượng giao dịch 24 giờ (USD) |
| `high24h_usd`, `low24h_usd` | `numeric(38,18)` | | ✓ | Đỉnh / Đáy trong 24 giờ |
| `circulating_supply`, `total_supply`, `max_supply` | `numeric(38,18)` | | ✓ | Cung lưu hành, tổng cung, cung tối đa |
| `ath_usd`, `ath_date` | `numeric(38,18)` / `timestamptz` | | ✓ | Đỉnh lịch sử (ATH) và thời điểm đạt ATH |
| `categories_synced_at`, `last_updated_at` | `timestamptz` | | ✓ / | Thời điểm đồng bộ ngành và giá gần nhất |

- *Chỉ mục:* `UNIQUE (external_id)`, `UNIQUE (slug)`, `INDEX (rank)`.

**2. Bảng `market.price_ticks`** — TimescaleDB Hypertable lưu chuỗi giá theo thời gian.

| Cột | Kiểu (PostgreSQL) | Khóa | Null | Mô tả / Ràng buộc |
|---|---|---|---|---|
| `coin_id` | `uuid` | PK, FK | | Tham chiếu `market.coins(id)` |
| `time` | `timestamptz` | PK | | Mốc thời gian UTC; khóa phân mảnh chunk 7 ngày |
| `price_usd` | `numeric(38,18)` | | | Giá USD tại thời điểm `time` |
| `volume24h_usd` | `numeric(38,18)` | | ✓ | Khối lượng 24h ghi nhận tại thời điểm `time` |

- *Chính sách TimescaleDB:* Chunk 7 ngày; tự động nén (`timescaledb.compress`, `segmentby = coin_id`, `orderby = time DESC`) sau 7 ngày; chính sách lưu giữ (`retention`) 90 ngày. Ngoài ra có 2 Continuous Aggregates `market.candles_1h` và `market.candles_1d` (`materialized_only = false`).

**3. Bảng `market.coin_categories` & `market.coin_category_links`** — Phân loại ngành và liên kết nhiều–nhiều.

| Bảng | Cột chính | Khóa | Mô tả |
|---|---|---|---|
| `market.coin_categories` | `id: uuid`, `external_id: varchar(128)`, `name: varchar(128)` | PK(`id`), UK(`external_id`) | Nhóm ngành (`layer-1`, `decentralized-finance-defi`…) |
| `market.coin_category_links` | `coin_id: uuid`, `category_id: uuid` | PK(`coin_id`, `category_id`), FK | Liên kết coin với ngành, `INDEX (category_id)` |

**4. Bảng `market.coin_view_counts`** — Bộ đếm lượt xem gộp theo từng giờ phục vụ Trending 24h.

| Cột | Kiểu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `coin_id` | `uuid` | PK, FK | | Tham chiếu `market.coins(id)` |
| `hour` | `timestamptz` | PK | | Mốc đầu giờ UTC (làm tròn theo giờ) |
| `view_count` | `integer` | | | Số lượt xem tích lũy trong giờ đó |

**5. Bảng `market.fx_rates`** — Tỷ giá quy đổi tiền tệ (`USD` → `VND`…).

| Cột | Kiểu | Khóa | Null | Mô tả |
|---|---|---|---|---|
| `currency` | `varchar(3)` | PK | | Mã tiền tệ ISO 4217 (vd `VND`) |
| `rate_per_usd` | `numeric(38,18)` | | | Tỷ giá quy đổi trên 1 USD |
| `updated_at` | `timestamptz` | | | Thời điểm cập nhật gần nhất |

**6. Bảng `market.watchlist_items` & `market.price_alerts`** — Theo dõi và cảnh báo cá nhân hóa.

| Bảng | Cột chính | Khóa & Chỉ mục | Mô tả |
|---|---|---|---|
| `market.watchlist_items` | `user_id: uuid`, `coin_id: uuid`, `added_at: timestamptz` | PK(`user_id`, `coin_id`), FK(`coin_id`), IX(`coin_id`) | Lưu coin người dùng theo dõi (không tạo FK sang `identity.users`) |
| `market.price_alerts` | `id: uuid`, `user_id: uuid`, `coin_id: uuid`, `kind: varchar(16)`, `threshold_value: numeric(38,18)`, `threshold_pct: numeric(38,18)?`, `status: varchar(16)`, `trigger_price: numeric(38,18)?`, `created_at`, `triggered_at?`, `canceled_at?` | PK(`id`), FK(`coin_id`), IX(`user_id`), IX(`status, coin_id`) | Cảnh báo giá (`above`/`below`/`change_pct`); chuyển trạng thái `Active` → `Triggered` / `Canceled` |

#### Nhóm 2: Schema `identity` (Xác thực, Phiên, 2FA, Passkey, API Keys)

| Bảng | Cột tiêu biểu & Kiểu | Khóa & Chỉ mục | Vai trò nghiệp vụ |
|---|---|---|---|
| `identity.users` | `id: uuid`, `email`, `password_hash`, `display_name: varchar(64)`, `email_confirmed: bool`, `two_factor_enabled: bool`, `two_factor_secret`, `anti_phishing_code: varchar(20)?`, `preferred_currency: int`, `language: int`, `theme: int`, `lockout_end` | PK(`id`), UK(`normalized_user_name`), IX(`normalized_email`) | Tài khoản kế thừa `IdentityUser<Guid>`, bổ sung tùy chọn giao diện & bảo mật. |
| `identity.user_sessions` | `id: uuid`, `user_id: uuid`, `device_name`, `device_type: int`, `ip_address`, `country`, `city`, `created_at`, `last_seen_at`, `revoked_at?`, `revoked_reason?` | PK(`id`), FK(`user_id`), IX(`user_id`) | Theo dõi các phiên thiết bị đang hoạt động để cho phép thu hồi từ xa. |
| `identity.refresh_tokens` | `id: uuid`, `user_id: uuid`, `session_id: uuid`, `token_hash: varchar(128)`, `replaced_by_token_id: uuid?`, `expires_at`, `revoked_at?` | PK(`id`), FK(`user_id`, `session_id`), IX(`token_hash`, `session_id`) | Lưu hash refresh token phục vụ xoay vòng và phát hiện đánh cắp (token reuse). |
| `identity.passkey_credentials` | `id: uuid`, `user_id: uuid`, `credential_id: bytea`, `public_key: bytea`, `sign_count: bigint`, `label`, `transports`, `revoked_at?` | PK(`id`), FK(`user_id`), IX(`credential_id`, `user_id`) | Lưu khóa công khai WebAuthn/FIDO2 cho đăng nhập sinh trắc học. |
| `identity.recovery_codes` | `id: uuid`, `user_id: uuid`, `code_hash: varchar(128)`, `used_at?` | PK(`id`), FK(`user_id`), IX(`user_id`) | Mã dự phòng dùng 1 lần khi mất thiết bị 2FA. |
| `identity.login_attempts` & `known_devices` | `email_hash: varchar(64)`, `method: varchar(16)`, `succeeded: bool`, `failure_reason?`, `ip_address`, `device_hash: varchar(64)` | PK(`id`), IX(`user_id, occurred_at`), IX(`user_id, device_hash`) | Nhật ký lịch sử đăng nhập & phát hiện thiết bị mới. |
| `identity.api_keys` | `id: uuid`, `user_id: uuid`, `key_id: varchar(36)`, `label`, `scopes: int`, `secret_ciphertext: bytea`, `last_used_ip`, `revoked_at?` | PK(`id`), FK(`user_id`), UK(`key_id`), IX(`user_id`) | Khóa truy cập Public API ký HMAC-SHA256. |

#### Nhóm 3: Schema `audit` & `notifications`

| Bảng | Cột tiêu biểu | Khóa & Chỉ mục | Vai trò |
|---|---|---|---|
| `audit.audit_entries` | `id: uuid`, `occurred_at`, `actor_type: varchar(16)`, `actor_user_id: uuid?`, `action: varchar(128)`, `subject_type`, `subject_id`, `before_json: jsonb?`, `after_json: jsonb?`, `previous_hash: varchar(64)`, `hash: varchar(64)` | PK(`id`), IX(`action`, `actor_user_id`, `occurred_at`, `subject_type+subject_id`) | Chuỗi nhật ký bất biến nối bằng SHA-256 chống giả mạo. |
| `audit.user_anonymizations` | `id: uuid`, `original_user_id: uuid`, `anonymous_id: uuid`, `closed_at` | PK(`id`), IX(`original_user_id`, `anonymous_id`) | Ánh xạ ẩn danh khi đóng tài khoản (bảo toàn tính toàn vẹn audit). |
| `notifications.notifications` | `id: uuid`, `user_id: uuid`, `type: varchar(64)`, `category: varchar(16)`, `title`, `body`, `data: jsonb?`, `read_at?`, `created_at` | PK(`id`), IX(`user_id, read_at, created_at`) | Hộp thư thông báo in-app (ví dụ khi cảnh báo giá kích hoạt). |
| `notifications.notification_preferences` | `user_id: uuid`, `category: varchar(16)`, `email_enabled: bool`, `in_app_enabled: bool` | PK(`user_id`, `category`) | Cài đặt kênh nhận thông báo của từng người dùng. |
| `notifications.email_messages` & `email_outbox` | `id: uuid`, `to_email`, `template_key`/`template`, `dedup_key`, `status`, `attempts`, `next_attempt_at`, `sent_at?` | PK(`id`), IX(`dedup_key`, `status+next_attempt_at`) | Hàng đợi gửi email bền vững (Transactional Outbox + Retry). |

#### Nhóm 4: Tóm tắt 30 bảng thuộc 4 schema nền kiến trúc (`kyc`, `ledger`, `trading`, `wallet`)
- `trading` (8 bảng): `pairs`, `orders`, `trade_executions`, `fee_tiers`, `user_fee_tiers`, `portfolio_snapshots`, `command_log`, `engine_snapshots` — lưu cấu trúc lệnh, khớp lệnh, snapshot engine (hiện route UI khóa bằng `ComplianceRedirectNotice`).
- `ledger` (6 bảng): `assets`, `accounts`, `journal_entries`, `postings`, `adjustments`, `integrity_checks` — hạch toán kép bất biến với `idempotency_key`.
- `wallet` (7 bảng): `networks`, `asset_networks`, `deposit_addresses`, `deposits`, `withdrawals`, `custody_movements`, `reconciliation_checks` — cấu trúc đối soát ví & duyệt đa cấp.
- `kyc` (9 bảng): `applicants`, `verifications`, `kyc_reviews`, `review_notes`, `tier_limits`, `limit_usages`, `limit_consumptions`, `provider_webhook_events`, `expiry_reminders`.

---

### 2.3.4 Quy tắc dữ liệu quan trọng

1. **Độ chính xác số học tài chính (`ADR-0005`):** Toàn bộ cột giá, vốn hóa, khối lượng, nguồn cung, ngưỡng cảnh báo và số dư dùng `decimal` ánh xạ `numeric(38,18)`. Cấm dùng `float`/`double` ngoài lớp DTO của provider hoặc tính toán hàm toán học cục bộ (`Math.Sqrt`, `Math.Log`) rồi quy đổi về `decimal`.
2. **Mốc thời gian & Định danh:** Mọi khóa chính dùng `Guid.CreateVersion7()` giúp index B-tree tăng dần theo thời gian; mọi thời điểm dùng `DateTimeOffset` (UTC) thông qua `TimeProvider` (không gọi `DateTime.Now`).
3. **Cô lập Schema giữa các Module:** Không tồn tại khóa ngoại vật lý xuyên schema. Trao đổi đồng bộ đi qua interface `Contracts` (`IIdentityApi`, `INotificationsApi`, `IMarketApi`); trao đổi bất đồng bộ qua `IEventBus`.
4. **Tính bất biến của Nhật ký Kiểm toán (`AUD-001`):** Khi ghi một bản ghi mới vào `audit.audit_entries`, `AuditLog` mở transaction và giữ khóa tư vấn PostgreSQL `pg_advisory_xact_lock(6283185307158)` để đọc `hash` cuối cùng, tính `hash` mới từ `previous_hash` rồi mới commit, bảo đảm không bao giờ phân nhánh chuỗi.
5. **Quản lý dữ liệu chuỗi thời gian (TimescaleDB):** Hypertable `market.price_ticks` tự chia chunk 7 ngày, nén chunk cũ hơn 7 ngày và xóa tự động dữ liệu thô quá 90 ngày qua `TimescaleMaintenance.ApplyRetentionAsync(...)` mỗi khi leader khởi động.

---

### 2.3.5 Cài đặt CSDL

Cơ sở dữ liệu được quản lý hoàn toàn theo hướng **Code-First Migrations** (23 file migration trên 8 `DbContext`) và tự động tạo khi ứng dụng khởi chạy ở môi trường `Development`:
1. Chạy `docker compose up -d` để khởi động container `timescale/timescaledb:latest-pg17` (cổng `5432`, database `coinbucket`).
2. Khi chạy `CoinBucket.Api`, cờ `Database:MigrateOnStartup = true` trong `appsettings.Development.json` tự động áp dụng toàn bộ 23 EF Core Migrations theo từng schema và tạo Hypertable / Continuous Aggregates / Retention Policies.
3. Để sinh file `.sql` kiểm tra hoặc triển khai thủ công cho từng module, sử dụng lệnh:
   ```powershell
   dotnet ef migrations script --idempotent --project backend/src/Modules/Market/CoinBucket.Modules.Market.Infrastructure --startup-project backend/src/Api/CoinBucket.Api --context MarketDbContext -o market.sql
   ```

---

## 2.4. THIẾT KẾ XỬ LÝ & CẤU TRÚC SOURCE

### 2.4.1 Kiến trúc thư mục & quy ước code

Backend áp dụng kiến trúc **Modular Monolith** đặt tại `backend/src/`, kết hợp Frontend **Feature-based SPA** tại `frontend/src/`.

![Kiến trúc tổng thể hệ thống CoinBucket](../assets/architecture.png)

*Hình 2.15. Kiến trúc tổng thể Modular Monolith và hạ tầng dữ liệu CoinBucket*

**Cấu trúc thư mục chính:**
```text
coinbucket/
├── docker-compose.yml                      # TimescaleDB PG17, Redis 7, Mailpit, Aspire Dashboard
├── backend/
│   ├── CoinBucket.slnx
│   ├── src/
│   │   ├── Api/CoinBucket.Api/             # Composition root (Program.cs, DI, OpenTelemetry, Scalar)
│   │   ├── BuildingBlocks/                 # Shared kernel: Result/Error, CQRS-lite, IEndpoint, EF helpers
│   │   └── Modules/<Module>/               # 9 module: Market, Identity, Audit, Notifications, PublicApi...
│   │       ├── *.Domain/                   # Entities, Value Objects, Domain Errors (0 phụ thuộc EF/ASP.NET)
│   │       ├── *.Application/              # 1 file / use-case (Command/Query + Validator + Handler)
│   │       ├── *.Infrastructure/           # DbContext, Migrations, Endpoints/, Workers/, SignalR/
│   │       └── *.Contracts/                # Giao diện IXxxApi và Integration Events công khai
│   └── tests/                              # ArchitectureTests, IntegrationTests, 9x UnitTests, Benchmarks
├── frontend/
│   └── src/
│       ├── routes/                         # TanStack File-based routing (43 route files)
│       ├── features/<feature>/             # market, auth, account, alerts, admin, trading, wallet...
│       ├── components/                     # layout (header, footer), ui (shadcn/ui)
│       └── lib/                            # format.ts, i18n/, api/
└── docs/                                   # ADRs, architecture.md, capstone-overview.md, report/
```

**Quy ước code & Bảo đảm kiến trúc:**
- **CQRS-lite không dùng MediatR (`ADR-0003`):** Mỗi use-case là 1 file duy nhất chứa `record` (`ICommand`/`IQuery`), `AbstractValidator` (nếu có) và `internal sealed class ...Handler`. Tất cả được đăng ký tự động qua **Scrutor** kèm Validation Decorator.
- **Xử lý lỗi không dùng Exception cho nghiệp vụ:** Handler trả `Result` / `Result<T>`; Endpoint (`internal sealed class` kế thừa `IEndpoint`) chuyển kết quả qua `result.Match(...)` trả về RFC 7807 `ProblemDetails`.
- **Kiểm chứng ranh giới tự động:** Project `CoinBucket.ArchitectureTests` (NetArchTest) tự động thất bại nếu một module tham chiếu project nội bộ của module khác (chỉ được phép tham chiếu `.Contracts`), nếu `Domain` tham chiếu EF/ASP.NET, hoặc nếu `Handler`/`Endpoint` không để `internal sealed`.

---

### 2.4.2 Thiết kế module

**Bảng 2.3. Tổng hợp thiết kế các Module trong Backend**

| Module | Schema | Thành phần & API chính | Trạng thái |
|---|---|---|---|
| **Market** | `market` | `MarketDataSyncWorker`, `TimescaleCandleReader`, `TimescaleSparklineReader`, `QuantitativeIndicators`, `AnalyzeWithAi`, `GetMarketIntelligence`, `ScreenCoins`, `CompareCoins`, `PriceAlertEvaluator`, `MarketHub` (`/hubs/market`), `/api/market/*` | Hoạt động |
| **Identity** | `identity` | `AuthEndpoints` (`/api/auth/*`), `PasskeyEndpoints`, `TwoFactorEndpoints`, `ExternalAuthEndpoints`, `SessionEndpoints`, `ApiKeyEndpoints`, `AdminUserEndpoints` (`/api/auth/admin/users/*`) | Hoạt động |
| **Audit** | `audit` | `AuditLog` (`IAuditLog`), `AuditChainVerifier`, `AuditEndpoints` (`/api/audit/*`), `AccountEndpoints` (`/api/account/data-export`, `/api/account/close`) | Hoạt động |
| **Notifications** | `notifications` | `NotificationEndpoints` (`/api/notifications/*`), `NotificationPreferenceEndpoints`, `EmailQueue` + `EmailWorker` (Liquid templates → Mailpit/SMTP) | Hoạt động |
| **PublicApi** | — | `/api/v1/*` (`ping`, `time`, `exchangeInfo`, `depth`, `ticker/24hr`, `klines`, `account`) xác thực HMAC-SHA256 | Hoạt động |
| **Trading / Wallet / Ledger / Kyc** | `trading`, `wallet`, `ledger`, `kyc` | Khung sàn khớp lệnh, sổ cái kép, ví custody, xác minh KYC (lưu trữ ở mức kiến trúc nền, route UI khóa bằng `ComplianceRedirectNotice`) | Compliance-Gated |

**Luồng xử lý một Request tiêu biểu (ví dụ `POST /api/market/analysis/chat`):**
1. Minimal API Endpoint (`AnalysisEndpoints`) tiếp nhận request → kích hoạt Rate Limiting (nếu có) và ràng buộc DTO.
2. Dispatcher gọi `ValidationDecorator` chạy toàn bộ `FluentValidation` validator trước khi vào Handler; nếu sai dữ liệu trả ngay `400 ProblemDetails`.
3. `AnalyzeWithAiHandler` nạp dữ liệu nến từ `ICandleReader` (`TimescaleCandleReader`), tính chỉ báo qua `QuantitativeIndicators`, gọi `OpenRouterClient` (hoặc fallback engine).
4. Endpoint gọi `result.Match(...)` chuyển `Result<AnalyzeWithAiResponse>` thành HTTP `200 OK` (JSON) hoặc mã lỗi RFC 7807 tương ứng.

---

### 2.4.3 10 truy vấn SQL / TimescaleDB tiêu biểu

Các truy vấn dưới đây được trích trực tiếp từ mã nguồn thực tế (tệp `TimescaleCandleReader.cs`, `TimescaleSparklineReader.cs`, `20261111164728_AddMarketDiscoveryAndCaggs.cs`, `AuditLog.cs`, `GetCoins.cs`, `RecordCoinView.cs`…) dưới dạng SQL tham số hóa hoặc EF Core LINQ tương đương:

**(1) Đọc nến `1h` / `1d` từ Continuous Aggregate kết hợp Real-time Aggregation (`TimescaleCandleReader.cs`):**
- *Mục đích:* Phục vụ biểu đồ nến và bộ tính chỉ báo; tự hợp nhất phần đã materialize với tick mới nhất chưa kịp materialize.
- *Input/Output:* `@coinId`, `@from`, `@limit` → `time`, `open`, `high`, `low`, `close`.
```sql
SELECT extract(epoch FROM bucket)::bigint AS time,
       open_price  AS open,
       high_price  AS high,
       low_price   AS low,
       close_price AS close
FROM market.candles_1h c
WHERE c.coin_id = @coinId AND c.bucket >= @from
ORDER BY bucket DESC
LIMIT @limit;
```

**(2) Tổng hợp nến `15m` / `4h` trực tiếp từ Hypertable bằng `time_bucket` (`TimescaleCandleReader.cs`):**
- *Mục đích:* Sinh nến OHLC cho các khung thời gian phụ không dùng materialized view riêng.
```sql
SELECT extract(epoch FROM time_bucket(@bucket, t.time))::bigint AS time,
       first(t.price_usd, t.time) AS open,
       max(t.price_usd)           AS high,
       min(t.price_usd)           AS low,
       last(t.price_usd, t.time)  AS close
FROM market.price_ticks t
WHERE t.coin_id = @coinId AND t.time >= @from
GROUP BY 1
ORDER BY 1;
```

**(3) Lấy dữ liệu Sparkline 7 ngày cho hàng loạt đồng tiền trong một truy vấn (`TimescaleSparklineReader.cs`):**
- *Mục đích:* Tránh bài toán N+1 query khi vẽ sparkline trên bảng Top 50/100 coin; nằm trong ngưỡng 7 ngày chưa nén.
```sql
SELECT t.coin_id AS coin_id,
       extract(epoch FROM time_bucket(make_interval(secs => @bucketSeconds), t.time))::bigint AS time,
       last(t.price_usd, t.time) AS price
FROM market.price_ticks t
WHERE t.coin_id = ANY(@coinIds) AND t.time >= @from
GROUP BY t.coin_id, 2
ORDER BY t.coin_id, 2;
```

**(4) Khởi tạo Continuous Aggregate `market.candles_1h` và chính sách làm mới (`AddMarketDiscoveryAndCaggs`):**
- *Mục đích:* Tự động tổng hợp nến mỗi 30 phút cho cửa sổ 3 ngày gần nhất.
```sql
CREATE MATERIALIZED VIEW IF NOT EXISTS market.candles_1h
WITH (timescaledb.continuous, timescaledb.materialized_only = false) AS
SELECT coin_id,
       time_bucket(INTERVAL '1 hour', time) AS bucket,
       first(price_usd, time) AS open_price, max(price_usd) AS high_price,
       min(price_usd) AS low_price, last(price_usd, time) AS close_price,
       max(volume24h_usd) AS volume24h
FROM market.price_ticks
GROUP BY coin_id, bucket WITH NO DATA;

SELECT add_continuous_aggregate_policy('market.candles_1h',
    start_offset => INTERVAL '3 days', end_offset => INTERVAL '1 hour',
    schedule_interval => INTERVAL '30 minutes', if_not_exists => TRUE);
```

**(5) Áp dụng chính sách lưu giữ dữ liệu thô Idempotent (`TimescaleMaintenance.cs`):**
- *Mục đích:* Tự động dọn chunk `market.price_ticks` cũ hơn `rawTickRetentionDays` (90 ngày) dùng `make_interval` an toàn tham số.
```sql
SELECT remove_retention_policy('market.price_ticks', if_exists => TRUE);
SELECT add_retention_policy('market.price_ticks', make_interval(days => @rawTickRetentionDays), if_not_exists => TRUE);
```

**(6) Lọc danh sách coin theo từ khóa, ngành và phân trang (`GetCoins.cs`):**
- *Mục đích:* Hiển thị bảng xếp hạng thị trường theo trang kết hợp `AsNoTracking()` và `HybridCache`.
```sql
SELECT c.id, c.slug, c.symbol, c.name, c.rank, c.price_usd, c.change24h_pct, c.market_cap_usd, c.volume24h_usd
FROM market.coins c
WHERE (@search IS NULL OR lower(c.name) LIKE '%' || @search || '%' OR lower(c.symbol) LIKE '%' || @search || '%')
  AND (@category IS NULL OR EXISTS (
        SELECT 1 FROM market.coin_category_links l
        JOIN market.coin_categories cat ON cat.id = l.category_id
        WHERE l.coin_id = c.id AND cat.external_id = @category))
ORDER BY c.rank ASC NULLS LAST
LIMIT @pageSize OFFSET (@page - 1) * @pageSize;
```

**(7) Ghi nhận lượt xem theo bucket giờ chống xung đột đồng thời (`RecordCoinView.cs`):**
- *Mục đích:* Tăng bộ đếm bằng một lệnh `UPDATE` theo khóa chính tổng hợp `(coin_id, hour)` thay vì lưu hàng triệu dòng sự kiện lẻ.
```sql
UPDATE market.coin_view_counts
SET view_count = view_count + 1
WHERE coin_id = @coinId AND hour = @hourBucket;
-- Nếu affected_rows = 0 -> INSERT (coin_id, hour, 1), nếu đua PK -> fallback UPDATE.
```

**(8) Nối bản ghi Audit Trail an toàn dưới khóa tư vấn PostgreSQL (`AuditLog.cs`):**
- *Mục đích:* Đảm bảo 2 request ghi log đồng thời không đọc trùng cùng một `previous_hash` gây gãy chuỗi.
```sql
BEGIN;
SELECT pg_advisory_xact_lock(6283185307158);
SELECT hash FROM audit.audit_entries ORDER BY id DESC LIMIT 1;
INSERT INTO audit.audit_entries (id, occurred_at, actor_type, actor_user_id, action, previous_hash, hash, ...)
VALUES (@id, @now, @actorType, @actorUserId, @action, @prevHash, @newHash, ...);
COMMIT;
```

**(9) Truy vấn các Cảnh báo giá đang kích hoạt khớp lô đồng bộ (`PriceAlertEvaluator.cs`):**
- *Mục đích:* Chỉ nạp các alert `Active` thuộc danh sách đồng tiền vừa thay đổi giá trong chu kỳ sync.
```sql
SELECT a.*, c.slug, c.symbol
FROM market.price_alerts a
JOIN market.coins c ON c.id = a.coin_id
WHERE a.status = 'Active' AND c.slug = ANY(@syncedSlugs);
```

**(10) Thu hồi toàn bộ Refresh Token của một phiên hoặc khi phát hiện tái sử dụng token (`Identity`):**
- *Mục đích:* Chặn ngay lập tức kẻ tấn công nếu phát hiện Refresh Token cũ bị gửi lại (`ADR-0004`).
```sql
UPDATE identity.refresh_tokens
SET revoked_at = @now
WHERE session_id = @sessionId AND revoked_at IS NULL;

UPDATE identity.user_sessions
SET revoked_at = @now, revoked_reason = @reason
WHERE id = @sessionId AND revoked_at IS NULL;
```

---

### 2.4.4 Thiết kế Động cơ Định lượng & Trợ lý AI Chống Ảo giác

Toàn bộ các chỉ báo kỹ thuật, định lượng rủi ro, chỉ số tâm lý và điểm tổng hợp được cài đặt trong `QuantitativeIndicators.cs` sử dụng kiểu `decimal` trên chuỗi giá đóng cửa $\{C_0, C_1, \dots, C_{n-1}\}$:
- **Wilder's RSI(14):** Làm mượt hàm mũ với $P = 14$ ($\overline{G}_t = (\overline{G}_{t-1}\cdot 13 + G_t)/14$), phân vùng `oversold` ($\le 30$), `overbought` ($\ge 70$), `neutral`.
- **EMA(12/26) & MACD(12, 26, 9):** Yêu cầu tối thiểu $35$ nến; phân loại `bullish` / `bearish` / `neutral`.
- **Bollinger Bands(20, 2$\sigma$):** Tính $\mu_{20} \pm 2\sigma_{20}$, `%B` và `Bandwidth (%)`.
- **Định lượng rủi ro & Tương quan:** Dựa trên log-return $r_t = \ln(C_t / C_{t-1})$ để tính Biến động năm hóa ($\sigma_{\text{annual}} = s_r \cdot \sqrt{N_{\text{year}}} \times 100$), `Max Drawdown %`, `Sharpe-like Ratio`, và Ma trận tương quan Pearson $\rho_{A,B} \in [-1, 1]$ trên tập mốc thời gian giao nhau `commonTimes`.
- **CompositeScore (`[-100, +100]`):** Tổng hợp từ 6 nhân tố: RSI(14), MACD, MA Alignment ($P, \text{SMA}_7, \text{SMA}_{25}$), Bollinger `%B`, Biến động 24h, và Thanh khoản (`Vol/MCap`).
- **Sentiment Index (0–100):** $0.30\,S_{\text{breadth}} + 0.35\,S_{\text{momentum}} + 0.20\,S_{\text{stability}} + 0.15\,S_{\text{liquidity}}$.

![Pipeline Trợ lý AI Chống Ảo giác CoinBucket](../assets/grounded_ai_flow.png)

*Hình 2.16. Pipeline Grounded AI và cơ chế Fallback đa tầng trên OpenRouter*
