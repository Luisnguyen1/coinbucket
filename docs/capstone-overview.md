# Báo cáo Tổng quan Đồ án Tốt nghiệp — CoinBucket

> **Chủ đề:** Nền tảng Tra cứu Dữ liệu Thị trường Tiền mã hóa, Phân tích Định lượng Thời gian thực & Trợ lý Nghiên cứu AI Chống Ảo giác (Phi lưu ký)  
> **Kiến trúc cốt lõi:** Modular Monolith (.NET 10, TimescaleDB, Redis) · React 19 + TypeScript · Grounded AI (OpenRouter)  
> **Phạm vi tuân thủ:** Nền tảng thông tin & nghiên cứu định lượng — Không lưu ký tài sản, không trung gian thanh toán, không cung cấp lời khuyên đầu tư.

---

## 1. Định vị Sản phẩm & Tuân thủ Pháp luật Việt Nam

### 1.1. Lý do chuyển hướng từ Sàn giao dịch/Lưu ký sang Nền tảng Nghiên cứu Phi lưu ký

Trong giai đoạn đầu, kiến trúc kỹ thuật của hệ thống từng dự trù các module đặc thù của một sàn giao dịch tiền mã hóa tập trung (`Trading`, `Wallet`, `Ledger`, `Kyc`). Tuy nhiên, đối chiếu với bối cảnh pháp lý hiện hành tại Việt Nam đối với tài sản số/tài sản mã hóa (chưa có hành lang cấp phép vận hành sàn giao dịch giao ngay hoặc hoạt động trung gian thanh toán/lưu ký đại chúng ngoài các cơ chế thí điểm có điều kiện), việc triển khai một sản phẩm mang tính chất lưu ký (custodial), nạp/rút tiền hoặc khớp lệnh giao dịch thực sẽ phát sinh rủi ro pháp lý nghiêm trọng cho một đồ án tốt nghiệp đại học.

Do đó, đồ án được tái định vị rõ ràng và nhất quán thành **Nền tảng Tra cứu Thông tin Thị trường, So sánh Định lượng, Theo dõi Danh mục & Trợ lý Nghiên cứu AI (Phi lưu ký — Non-custodial Market Intelligence & Quantitative Research Platform)**:

| Tiêu chí | Mô hình Sàn giao dịch cũ (Đã vô hiệu hóa) | Mô hình CoinBucket hiện tại (Nghiên cứu Phi lưu ký) |
|---|---|---|
| **Chức năng cốt lõi** | Khớp lệnh giao dịch, nạp/rút, quản lý số dư ví | Tra cứu giá realtime, biểu đồ kỹ thuật, bộ lọc định lượng, tương quan đa tài sản, mô phỏng nghiên cứu & AI Analyst |
| **Lưu ký tài sản** | Có (quản lý private key / số dư người dùng) | **Không** (100% phi lưu ký; Paper Portfolio & DCA chỉ mô phỏng cục bộ để nghiên cứu) |
| **Thu thập hồ sơ KYC** | Yêu cầu eKYC, định danh giấy tờ tùy thân | **Không thu thập KYC**; tài khoản chỉ phục vụ đồng bộ Watchlist và Price Alerts |
| **Tuyên bố pháp lý** | Sàn giao dịch tài sản số | Công cụ tham khảo thông tin và phân tích dữ liệu học thuật/nghiên cứu |

### 1.2. Các biện pháp kỹ thuật thực thi tuân thủ (Compliance Controls)

Để bảo đảm tính nhất quán từ tầng giao diện đến luồng điều hướng và thông điệp hiển thị, hệ thống áp dụng 3 lớp kiểm soát kỹ thuật:

1. **Vô hiệu hóa toàn bộ route giao dịch, lưu ký và eKYC bằng `ComplianceRedirectNotice`:**
   - Thành phần [`ComplianceRedirectNotice`](../frontend/src/features/market/components/compliance-redirect-notice.tsx) được gắn làm giao diện duy nhất cho tất cả các route kế thừa trước đây gồm:
     - `/trade` ([`frontend/src/routes/trade/index.tsx`](../frontend/src/routes/trade/index.tsx)) và `/trade/$pair` ([`frontend/src/routes/trade/$pair.tsx`](../frontend/src/routes/trade/$pair.tsx))
     - `/wallet` ([`frontend/src/routes/wallet.tsx`](../frontend/src/routes/wallet.tsx))
     - `/convert` ([`frontend/src/routes/convert.tsx`](../frontend/src/routes/convert.tsx))
     - `/assets` ([`frontend/src/routes/assets.tsx`](../frontend/src/routes/assets.tsx))
     - `/account/kyc` ([`frontend/src/routes/account/kyc.tsx`](../frontend/src/routes/account/kyc.tsx))
     - `/account/verification` ([`frontend/src/routes/account/verification.tsx`](../frontend/src/routes/account/verification.tsx))
   - Khi người dùng truy cập trực tiếp hoặc qua bookmark cũ vào bất kỳ đường dẫn nào trên đây, hệ thống hiển thị thông báo *"Tính năng giao dịch & lưu ký tài sản không khả dụng"* kèm huy hiệu *"Chỉ tra cứu & nghiên cứu dữ liệu"* và 4 nút điều hướng an toàn về `/`, `/compare`, `/screener`, `/analyst`.
2. **Loại bỏ hoàn toàn khỏi điều hướng chính (Header & Footer):**
   - Trong [`header.tsx`](../frontend/src/components/layout/header.tsx), thanh điều hướng `NAV_ITEMS` chỉ giữ lại 6 tuyến nghiên cứu cốt lõi: **Thị trường** (`/`), **Tổng quan** (`/insights`), **Bộ lọc** (`/screener`), **So sánh** (`/compare`), **Trợ lý AI** (`/analyst`) và **Theo dõi** (`/watchlist`).
   - Trong [`footer.tsx`](../frontend/src/components/layout/footer.tsx), khối liên kết dịch vụ chỉ hiển thị **Cảnh báo giá** (`/account/alerts`), **Đăng nhập** (`/login`) và **Đăng ký** (`/register`).
3. **Gắn tuyên bố miễn trừ trách nhiệm học thuật/thông tin xuyên suốt hệ thống:**
   - Footer toàn trang ([`vi.json`](../frontend/src/lib/i18n/vi.json)): *"Dữ liệu và phân tích AI chỉ mang tính chất tham khảo, nghiên cứu thông tin — không lưu ký tài sản, không trung gian thanh toán và không phải lời khuyên đầu tư."*
   - Huy hiệu định vị tại trang chủ: *"Phi lưu ký · Chỉ tra cứu & phân tích dữ liệu"*.
   - Tuyên bố riêng tại **DCA Simulator** (*"Mô phỏng dựa trên giá đóng cửa nến lịch sử để nghiên cứu — kết quả quá khứ không đại diện cho hiệu suất tương lai"*), **Paper Portfolio** (*"Số liệu giả lập chỉ lưu cục bộ trên thiết bị để nghiên cứu danh mục — CoinBucket không lưu ký hay quản lý tài sản thực"*), và **AI Analyst** (bắt buộc trong System Prompt lẫn Deterministic Fallback Report).

---

## 2. Kiến trúc Hệ thống (Modular Monolith .NET 10 + React 19 + TimescaleDB + Redis)

### 2.1. Tổ chức Modular Monolith & Quy tắc Kiến trúc

Backend được xây dựng trên **.NET 10 (ASP.NET Core Minimal APIs)** theo kiến trúc **Modular Monolith** tại `backend/src/`, bao gồm:
- **`Api/CoinBucket.Api`**: Composition Root (cấu hình DI, middleware, OpenTelemetry, Scalar/OpenAPI).
- **`BuildingBlocks/`**: Shared Kernel cung cấp `Result`/`Result<T>`, `Error`, CQRS interfaces (`ICommand`, `IQuery`, `ICommandHandler`, `IQueryHandler`), FluentValidation pipeline decorator, `IEndpoint`, `TimeProvider`, `IUserContext`.
- **`Modules/<Module>`**: Mỗi module tách bạch 4 tầng:
  - `.Domain` (entities, value objects, domain errors — không phụ thuộc EF Core/ASP.NET)
  - `.Application` (use cases một file/chức năng, FluentValidation validators, abstractions)
  - `.Infrastructure` (EF Core `DbContext` theo schema riêng, PostgreSQL/TimescaleDB readers, SignalR hubs, workers, endpoints `internal sealed`)
  - `.Contracts` (bề mặt giao tiếp công khai giữa các module qua `IXxxApi` và `IIntegrationEvent`).

Toàn bộ ranh giới module (chỉ tham chiếu `.Contracts` của module khác, Application không phụ thuộc Infrastructure/Npgsql/`Microsoft.AspNetCore.Http`, Handler/Endpoint phải `internal sealed`) được kiểm chứng tự động bằng bộ test kiến trúc **`CoinBucket.ArchitectureTests`** (NetArchTest).

### 2.2. Sơ đồ Luồng dữ liệu End-to-End

```mermaid
flowchart LR
    CG["CoinGecko API / SimulatedMarketDataProvider"] -->|"Poll moi 60s (Top 100 coins)"| WK["MarketDataSyncWorker (Redis Lock SET NX PX)"]
    WK -->|"Ghi gia moi + Backfill 30 ngay"| SYNC["MarketDataSyncService"]
    SYNC -->|"Upsert coins & Insert ticks"| TSDB[("PostgreSQL 17 + TimescaleDB (market.price_ticks)")]
    TSDB -->|"Continuous Aggregates"| CAGGS["market.candles_1h & market.candles_1d"]
    SYNC -->|"Invalidate Tag market"| CACHE[("Redis HybridCache (L1 + L2)")]
    SYNC -->|"Broadcast TickerUpdated / CoinTickUpdated"| HUB["SignalR MarketHub (/hubs/market)"]
    SYNC -->|"Danh gia dieu kien canh bao"| ALERT["PriceAlertEvaluator"]
    CAGGS -->|"OHLC Candles"| ENGINE["Analysis & Screener Engine (QuantitativeIndicators)"]
    CACHE -->|"Intelligence (30s) & Screener (60s)"| ENGINE
    ENGINE -->|"Real-time Telemetry + Metrics"| AI["AnalyzeWithAiHandler -> OpenRouterClient (:free Fallback)"]
    ENGINE -->|"REST JSON (Minimal APIs)"| FE["React 19 + TanStack Query/Router"]
    AI -->|"Markdown Report + Evidence Metrics"| FE
    HUB -->|"WebSocket Live Ticks"| FE
    FE -->|"Candlestick, EMA/SMA/BB, RSI/MACD"| CHARTS["lightweight-charts"]
```

### 2.3. Hạ tầng Dữ liệu Chuỗi thời gian (TimescaleDB) & Bộ nhớ đệm (Redis)

- **Hypertable `market.price_ticks`** ([`20261010034153_InitialMarket.cs`](../backend/src/Modules/Market/CoinBucket.Modules.Market.Infrastructure/Database/Migrations/20261010034153_InitialMarket.cs)):
  - Phân mảnh thời gian theo chunk **7 ngày** (`by_range('time', INTERVAL '7 days')`).
  - Tự động nén dữ liệu (`timescaledb.compress`, phân nhóm `coin_id`, sắp xếp `time DESC`) cho các chunk cũ hơn **7 ngày**.
  - Chính sách lưu giữ dữ liệu thô (`RawTickRetentionDays = 90` ngày) được áp dụng idempotent khi worker khởi động qua `TimescaleMaintenance`.
- **Continuous Aggregates (`market.candles_1h` & `market.candles_1d`)** ([`20261111164728_AddMarketDiscoveryAndCaggs.cs`](../backend/src/Modules/Market/CoinBucket.Modules.Market.Infrastructure/Database/Migrations/20261111164728_AddMarketDiscoveryAndCaggs.cs) & [`TimescaleCandleReader.cs`](../backend/src/Modules/Market/CoinBucket.Modules.Market.Infrastructure/Database/TimescaleCandleReader.cs)):
  - Bật `timescaledb.materialized_only = false` (Real-time Aggregation): tự động hợp nhất dữ liệu đã kết xuất (materialized) với các tick mới nhất chưa kịp kết xuất từ `market.price_ticks`.
  - Chính sách làm mới: `candles_1h` chạy mỗi **30 phút** (`start_offset: 3 days`, `end_offset: 1 hour`); `candles_1d` chạy mỗi **1 giờ** (`start_offset: 30 days`, `end_offset: 1 day`).
  - Các khung `15m` và `4h` được tổng hợp trực tiếp bằng hàm `time_bucket(...)` kết hợp `first`/`max`/`min`/`last`.
- **Single-Leader Ingestion & Real-Time Feed**:
  - [`MarketDataSyncWorker`](../backend/src/Modules/Market/CoinBucket.Modules.Market.Infrastructure/Workers/MarketDataSyncWorker.cs) dùng khóa phân tán Redis (`coinbucket:market:sync-leader`, lease `15s`, gia hạn mỗi `5s`) bảo đảm tại một thời điểm chỉ có duy nhất một instance thực hiện đồng bộ và ghi tick.
  - Sau khi `SaveChangesAsync`, hệ thống xóa cache theo tag `MarketCacheTags.Market` và đẩy `TickerUpdated` (nhóm `tickers:all` hoặc `ticker:{slug}`) và `CoinTickUpdated` (nhóm `coin:{slug}`) qua [`MarketHub`](/hubs/market).
  - Các truy vấn tính toán nặng được đệm bằng `HybridCache`: `market:intelligence` (TTL **30 giây**) và `market:screener:base` (TTL **60 giây**, quét Top 40 đồng tiền theo vốn hóa).

---

## 3. Cơ sở Toán học & Phương pháp luận Phân tích Thực tế

Toàn bộ các chỉ báo kỹ thuật, định lượng rủi ro, chỉ số cơ bản và tâm lý thị trường được cài đặt thuần toán học bằng kiểu `decimal` (chỉ chuyển `double` cục bộ cho căn bậc hai/logarit rồi đưa về `decimal` an toàn) trong [`QuantitativeIndicators.cs`](../backend/src/Modules/Market/CoinBucket.Modules.Market.Application/Analysis/QuantitativeIndicators.cs) trên chuỗi giá đóng cửa tăng dần theo thời gian $\{C_0, C_1, \dots, C_{n-1}\}$.

### 3.1. Wilder's RSI(14) & Phân vùng Quá mua / Quá bán

Yêu cầu tối thiểu $n \ge 15$ cây nến (14 bước biến động đầu tiên). Biến thiên giá mỗi phiên:
$$\Delta_i = C_i - C_{i-1}, \quad G_i = \max(\Delta_i, 0), \quad L_i = \max(-\Delta_i, 0)$$

Khởi tạo trung bình đơn giản cho 14 phiên đầu ($i = 1 \dots 14$), sau đó áp dụng làm mượt hàm mũ của Wilder (Wilder's Smoothing) với $P = 14$:
$$\overline{G}_{14} = \frac{1}{14}\sum_{i=1}^{14} G_i, \quad \overline{L}_{14} = \frac{1}{14}\sum_{i=1}^{14} L_i$$
$$\overline{G}_t = \frac{\overline{G}_{t-1} \cdot 13 + G_t}{14}, \quad \overline{L}_t = \frac{\overline{L}_{t-1} \cdot 13 + L_t}{14}$$
$$\text{RS}_t = \frac{\overline{G}_t}{\overline{L}_t}, \quad \text{RSI}_{14}(t) = \text{clamp}\left(100 - \frac{100}{1 + \text{RS}_t},\; 0,\; 100\right)$$
*(Quy ước biên: nếu $\overline{G}_t = \overline{L}_t = 0 \Rightarrow \text{RSI}=50$; nếu $\overline{L}_t = 0, \overline{G}_t > 0 \Rightarrow \text{RSI}=100$.)*

Phân loại tín hiệu (`RsiSignal`):
- $\text{RSI}_{14} \le 30$: `oversold` (Quá bán)
- $\text{RSI}_{14} \ge 70$: `overbought` (Quá mua)
- $30 < \text{RSI}_{14} < 70$: `neutral` (Trung tính)

### 3.2. Đường trung bình lũy thừa EMA(12/26) & MACD(12, 26, 9)

Với chu kỳ $p$, hệ số làm mượt $k = \frac{2}{p + 1}$. Giá trị khởi tạo tại chỉ số $p-1$ là $\text{SMA}_p$, các bước tiếp theo:
$$\text{EMA}_p(t) = C_t \cdot k + \text{EMA}_p(t-1) \cdot (1 - k)$$

Với **MACD(12, 26, 9)** (yêu cầu tối thiểu $26 + 9 = 35$ cây nến):
$$\text{MACD}_t = \text{EMA}_{12}(t) - \text{EMA}_{26}(t)$$
$$\text{Signal}_t = \text{EMA}_9(\text{MACD})_t, \quad \text{Histogram}_t = \text{MACD}_t - \text{Signal}_t$$

Trạng thái `MacdState`:
- `bullish` nếu $\text{Histogram}_t > 0$ và $\text{MACD}_t > \text{Signal}_t$
- `bearish` nếu $\text{Histogram}_t < 0$
- `neutral` trong các trường hợp còn lại

### 3.3. Bollinger Bands(20, 2σ), %B và Bandwidth %

Trên cửa sổ $P = 20$ cây nến gần nhất (với hệ số độ lệch chuẩn $m = 2$):
$$\mu_{20} = \text{SMA}_{20} = \frac{1}{20}\sum_{i=n-20}^{n-1} C_i, \quad \sigma_{20} = \sqrt{\frac{1}{20}\sum_{i=n-20}^{n-1} (C_i - \mu_{20})^2}$$
$$\text{Upper} = \mu_{20} + 2\sigma_{20}, \quad \text{Middle} = \mu_{20}, \quad \text{Lower} = \mu_{20} - 2\sigma_{20}$$
$$\text{Bandwidth (\%)} = \frac{\text{Upper} - \text{Lower}}{\text{Middle}} \times 100, \quad \%B = \frac{C_{n-1} - \text{Lower}}{\text{Upper} - \text{Lower}}$$

### 3.4. Chỉ số Định lượng Rủi ro & Tương quan đa tài sản

Định nghĩa lợi suất logarit (log-return) giữa hai nến liên tiếp có giá dương:
$$r_t = \ln\left(\frac{C_t}{C_{t-1}}\right), \quad t = 1 \dots m$$

- **Biến động năm hóa (Annualized Volatility %):** dùng độ lệch chuẩn mẫu $s_r = \sqrt{\frac{1}{m-1}\sum_{t=1}^{m}(r_t - \bar{r})^2}$ nhân với căn bậc hai số kỳ trong năm $N_{\text{year}}$ (`15m`: $35.040$; `1h`: $8.760$; `4h`: $2.190$; `1d`: $365$):
  $$\sigma_{\text{annual}} (\%) = s_r \cdot \sqrt{N_{\text{year}}} \times 100$$
- **Max Drawdown %:** mức sụt giảm đỉnh-xuống-đáy lớn nhất trong chuỗi quan sát (biểu diễn bằng số âm hoặc $0$ để nhất quán với `AthDrawdownPct`):
  $$\text{Peak}_t = \max_{0 \le k \le t} C_k, \quad \text{MaxDrawdown (\%)} = \min_{0 \le t < n} \left(\frac{C_t - \text{Peak}_t}{\text{Peak}_t} \times 100\right)$$
- **Sharpe-like Ratio:** tỷ số lợi suất kỳ vọng trên biến động quy năm (không khấu trừ lãi suất phi rủi ro, giới hạn trong $[-99.99, 99.99]$):
  $$\text{Sharpe-like} = \text{clamp}\left(\frac{\bar{r}}{s_r} \cdot \sqrt{N_{\text{year}}},\; -99.99,\; 99.99\right)$$
- **Ma trận Tương quan Pearson (`ComputeCorrelationMatrix`):** với mỗi cặp coin $(A, B)$, hệ thống lấy tập giao các mốc thời gian trùng khớp `commonTimes` (tối thiểu 3 điểm để tạo tối thiểu 2 cặp log-return $(r_{A,k}, r_{B,k})$), sau đó tính hệ số tương quan tuyến tính:
  $$\rho_{A,B} = \text{clamp}\left(\frac{\sum_{k=1}^{m} (r_{A,k} - \bar{r}_A)(r_{B,k} - \bar{r}_B)}{\sqrt{\sum_{k=1}^{m}(r_{A,k} - \bar{r}_A)^2 \cdot \sum_{k=1}^{m}(r_{B,k} - \bar{r}_B)^2}},\; -1,\; 1\right)$$

### 3.5. Chỉ số Cơ bản (Tokenomics), Điểm Tổng hợp & Ngưỡng Tín hiệu

1. **Liquidity Ratio (`Vol/MCap %`)** và phân tầng thanh khoản (`LiquidityTier`):
   $$\text{LiquidityRatio (\%)} = \frac{\text{Volume24hUsd}}{\text{MarketCapUsd}} \times 100$$
   - $\ge 8\%$: `high` · $[2\%, 8\%)$: `moderate` · $(0\%, 2\%)$: `low` · thiếu dữ liệu: `unknown`.
2. **FDV & Hệ số Pha loãng (`FDV/MCap Overhang`):**
   $$\text{FDV} = \text{PriceUsd} \times (\text{MaxSupply} \lor \text{TotalSupply} \lor \text{CirculatingSupply}), \quad \text{FDV/MCap} = \frac{\text{FDV}}{\text{MarketCapUsd}}$$
3. **ATH Drawdown %:** $\frac{\text{PriceUsd} - \text{AthUsd}}{\text{AthUsd}} \times 100$.
4. **Ngưỡng Hỗ trợ / Kháng cự gần:** lấy $\min(\text{Low})$ và $\max(\text{High})$ trong cửa sổ **30 nến gần nhất** (`SupportResistanceLookback = 30`).
5. **Điểm Tổng hợp `CompositeScore` ($\in [-100, +100]$):** tổng điểm có trọng số từ 6 nhân tố trong `ScoreCoin(...)`, sau đó clamp về $[-100, 100]$:

| Nhân tố | Điều kiện & Điểm cộng/trừ | Trạng thái (`Impact`) |
|---|---|---|
| **1. RSI (14)** | $\le 30$: `+10`; $(30, 45]$: `-10`; $(45, 55)$: `0`; $[55, 70)$: `+15`; $\ge 70$: `-15` | `bullish` / `bearish` / `neutral` |
| **2. MACD (12,26,9)** | `bullish`: `+25`; `bearish`: `-25`; `neutral`: `0` | `bullish` / `bearish` / `neutral` |
| **3. MA Alignment** | $P > \text{SMA}_7 > \text{SMA}_{25}$: `+25`; $P < \text{SMA}_7 < \text{SMA}_{25}$: `-25`; $P > \text{SMA}_{25}$: `+10`; $P < \text{SMA}_{25}$: `-10` *(nếu chỉ có SMA7: $\pm 10$)* | `bullish` / `bearish` / `neutral` |
| **4. Bollinger %B** | $[0.5, 0.85]$: `+10` (`bullish`); $> 0.85$: `-5` (`neutral`); $< 0.15$: `+5` (`neutral`); $[0.15, 0.5)$: `-5` (`bearish`) | `bullish` / `neutral` / `bearish` |
| **5. 24h Momentum** | $\ge +5\%$: `+15`; $[+1\%, +5\%)$: `+8`; $(-1\%, +1\%)$: `0`; $(-5\%, -1\%]$: `-8`; $\le -5\%$: `-15` | `bullish` / `neutral` / `bearish` |
| **6. Liquidity Tier** | `high`: `+10`; `moderate`: `+5`; `low`: `-5`; `unknown`: `0` | `bullish` / `bearish` / `neutral` |

Phân loại `TrendSignal` từ `CompositeScore`:
- $\ge +45$: `strong_bullish` · $[+15, +44]$: `bullish` · $(-15, +15)$: `neutral` · $[-44, -15]$: `bearish` · $\le -45$: `strong_bearish`.

### 3.6. Chỉ số Tâm lý Thị trường (Market Sentiment Index 0–100)

Trong [`GetMarketIntelligence.cs`](../backend/src/Modules/Market/CoinBucket.Modules.Market.Application/Analysis/GetMarketIntelligence.cs) và `QuantitativeIndicators.ComputeMarketSentiment`, chỉ số tâm lý toàn thị trường được tính từ 4 thành phần định lượng (mỗi thành phần clamp về $[0, 100]$):

1. **Breadth Score (30%):** Tỷ lệ số coin tăng giá trong 24h (vượt dải trung tính $\pm 0.05\%$):
   $$S_{\text{breadth}} = \text{clamp}\left(\frac{\text{Advancers}}{\text{TotalCoins}} \times 100,\; 0,\; 100\right)$$
2. **Momentum Score (35%):** Dùng $\text{RSI}_{14}$ khung `1h` của Bitcoin nếu có; nếu thiếu nến thì fallback theo biến động 24h ($\Delta_{24\text{h}}$ của BTC hoặc trung bình gia quyền vốn hóa):
   $$S_{\text{momentum}} = \text{clamp}(\text{RSI}_{14}^{\text{BTC}},\; 0,\; 100) \quad \text{hoặc} \quad \text{clamp}(50 + 5 \cdot \Delta_{24\text{h}},\; 0,\; 100)$$
3. **Stability Score (20%):** Nghịch đảo của biến động năm hóa Bitcoin (tham chiếu trần $150\%$):
   $$S_{\text{stability}} = \text{clamp}\left(100 - \frac{\sigma_{\text{annual}}^{\text{BTC}} \times 100}{150},\; 0,\; 100\right)$$
4. **Liquidity Score (15%):** Độ sâu luân chuyển dòng tiền toàn thị trường (tỷ lệ Volume/MCap nhân hệ số 10):
   $$S_{\text{liquidity}} = \text{clamp}\left(\left(\frac{\sum \text{Volume}_{24\text{h}}}{\sum \text{MarketCap}} \times 100\right) \times 10,\; 0,\; 100\right)$$

Tổng hợp chỉ số và phân vùng tâm lý (`SentimentRegime`):
$$\text{SentimentIndex} = 0.30\,S_{\text{breadth}} + 0.35\,S_{\text{momentum}} + 0.20\,S_{\text{stability}} + 0.15\,S_{\text{liquidity}}$$
- $[0, 20]$: `extreme_fear` · $(20, 40]$: `fear` · $(40, 60]$: `neutral` · $(60, 80]$: `greed` · $(80, 100]$: `extreme_greed`.

### 3.7. Mô phỏng DCA Lịch sử & What-If Market Cap

- **DCA Backtester** ([`dca-simulator.tsx`](../frontend/src/features/market/components/dca-simulator.tsx)): Giả lập tích lũy đều đặn với số tiền cố định $A \in \{\$50, \$100, \$500, \$1000\}$ USD mỗi $N \in \{1, 4, 7, 14, 24\}$ cây nến trên chuỗi nến lịch sử đang xem. Với $K$ bước giải ngân:
  $$Q_{\text{acc}} = \sum_{j=0}^{K-1} \frac{A}{C_{j \cdot N}}, \quad P_{\text{avg}} = \frac{K \cdot A}{Q_{\text{acc}}}, \quad \text{ROI (\%)} = \frac{Q_{\text{acc}} \cdot P_{\text{live}} - K \cdot A}{K \cdot A} \times 100$$
- **What-If Market Cap Simulator** ([`compare.tsx`](../frontend/src/routes/compare.tsx)): Ước lượng giá giả định của đồng tiền $A$ nếu đạt vốn hóa của đồng tiền $B$:
  $$P_{\text{implied}}(A) = \begin{cases} \dfrac{\text{MarketCap}_B}{\text{CirculatingSupply}_A}, & \text{nếu có } \text{CirculatingSupply}_A > 0 \\[8pt] \dfrac{\text{MarketCap}_B}{\text{MarketCap}_A} \cdot P_A, & \text{ngược lại} \end{cases}, \quad \text{Multiplier} = \frac{P_{\text{implied}}(A)}{P_A}$$

---

## 4. Kiến trúc Trợ lý AI Chống Ảo giác (Grounded AI via OpenRouter)

Trợ lý phân tích AI tại `POST /api/market/analysis/chat` ([`AnalyzeWithAi.cs`](../backend/src/Modules/Market/CoinBucket.Modules.Market.Application/Analysis/AnalyzeWithAi.cs) & [`OpenRouterClient.cs`](../backend/src/Modules/Market/CoinBucket.Modules.Market.Infrastructure/Ai/OpenRouterClient.cs)) áp dụng mô hình **Deterministic Telemetry Grounding** — mô hình ngôn ngữ lớn (LLM) tuyệt đối không tự tra cứu Internet hay đoán số liệu mà chỉ đóng vai trò tổng hợp lập luận dựa trên dữ liệu đã được backend tính toán từ TimescaleDB.

### 4.1. Quy trình Grounding trước khi gọi LLM

1. **Tự động nhận diện tài sản (`ResolveTargetSlugs` & `DetectMentionsInText`):**
   - Thu nhận tối đa `4` đồng tiền (`MaxAnalyzedCoins = 4`) từ `FocusSlugs` của UI; nếu chưa đủ, hệ thống quét tin nhắn mới nhất (và các lượt hỏi trước đó nếu là câu hỏi nối tiếp) theo 3 vòng ưu tiên trên danh mục sắp xếp theo Market Cap Rank:
     1. Khớp theo `Slug` (boundary regex không phân biệt hoa/thường)
     2. Khớp theo `Name` (độ dài $\ge 3$ ký tự)
     3. Khớp theo `Symbol` (độ dài $\ge 2$). Đặc biệt, một danh sách `AmbiguousShortSymbols` gồm 41 mã dễ trùng từ tiếng Anh/tiếng Việt thông dụng (như `AI`, `APT`, `TON`, `TOP`, `FOR`, `NOT`, `CHO`, `HAI`, `MOT`, `NAY`, `NAM`, `SAU`, `TAO`, `VAN`…) **bắt buộc phải viết hoa chính xác** (`RegexOptions.None`) mới nhận diện là mã coin, tránh nhận nhầm câu tiếng Việt bình thường thành mã token.
   - Nếu không tìm thấy mã nào được nhắc tới, mặc định nạp `bitcoin` và `ethereum`.
2. **Tính toán chỉ số định lượng thực tế từ TimescaleDB:**
   - Truy vấn tối đa `120` nến cho mỗi coin ở khung `interval` yêu cầu (`15m`, `1h`, `4h`, `1d`). Nếu khung đã chọn có ít hơn `35` nến (không đủ cho MACD), hệ thống tự động fallback sang nến `1h` để bảo đảm đầy đủ chỉ báo.
   - Chạy `QuantitativeIndicators.Analyze(...)` cho từng coin và `ComputeCorrelationMatrix(...)` cho các cặp coin.
   - Tải ngữ cảnh vĩ mô (`LoadMarketContextSnapshotAsync`: tổng vốn hóa, tổng volume 24h, BTC Dominance %, Top 3 tăng/giảm mạnh nhất có thanh khoản $\ge \$1\text{M}$) và tỷ giá `VND/USD` từ `IFxService`.
3. **Đóng gói System Prompt có kỷ luật dữ liệu (`BuildSystemPrompt`):**
   - Nhúng toàn bộ số liệu thực tế vào khối `=== REAL-TIME COINBUCKET MARKET TELEMETRY ===`.
   - Áp dụng đúng 1 trong 5 phương pháp luận (`comprehensive`, `technical`, `fundamental`, `comparative`, `outlook`), hỗ trợ song ngữ `vi`/`en` (có bộ nhận diện dấu tiếng Việt `ContainsVietnameseSignals` để tự động trả lời tiếng Việt khi người dùng gõ tiếng Việt).
   - Ràng buộc bắt buộc: mọi con số phải trích chính xác từ telemetry; nếu giá trị là `N/A` hoặc `insufficient_data` thì phải nói rõ là thiếu nến chứ không được bịa; luôn có kịch bản **Bull / Base / Bear** kèm mốc vô hiệu hóa (invalidation levels) và tuyên bố miễn trừ trách nhiệm.

### 4.2. Cơ chế Fallback đa tầng & Deterministic Quantitative Fallback

Để bảo đảm hệ thống không bao giờ "chết" hoặc trả về lỗi 503 khi gọi các model miễn phí có rate-limit trên OpenRouter:

1. **Cấu hình suy luận tối ưu cho phân tích định lượng:** `Temperature = 0.15` (giảm tối đa độ ngẫu nhiên/ảo giác), `DefaultMaxTokens = 1600`. Đối với các model dạng reasoning (`nemotron`, `reasoning`), client chủ động truyền `reasoning: { effort: "none" }` để model xuất thẳng kết quả vào `choices[0].message.content` thay vì tiêu tốn token vào luồng suy nghĩ nội bộ dẫn đến rỗng `content`.
2. **Chuỗi xoay vòng qua nhiều model `:free` (`BuildCandidateModels`):**
   - Thứ tự thử nghiệm: `preferredModel` (nếu người dùng chọn) $\rightarrow$ `DefaultModel` (`openrouter/free`) $\rightarrow$ `FallbackModels`:
     - `google/gemma-4-31b-it:free`
     - `google/gemma-4-26b-a4b-it:free`
     - `openrouter/free`
     - `nvidia/nemotron-3.5-lightning:free`
     - `nvidia/nemotron-3-nano-omni-30b-a3b-reasoning:free`
   - Mỗi model có timeout riêng **18 giây** (`PerModelTimeout`) trong tổng ngân sách thời gian **38 giây** (`TotalBudgetTimeout`). Nếu một model trả về HTTP lỗi (429/5xx), timeout, hoặc rỗng `content`, client lập tức chuyển sang model kế tiếp.
3. **Deterministic Quantitative Fallback (`quantitative-fallback-engine`):**
   - Nếu không có OpenRouter API Key hoặc toàn bộ các model `:free` đều quá tải/không khả dụng, `AnalyzeWithAiHandler` tự động kích hoạt `BuildDeterministicFallbackReport(...)`: tổng hợp một báo cáo Markdown đầy đủ cấu trúc (Snapshot, Technical, Quantitative Risk, Fundamentals & Liquidity, Return Correlation Matrix, và 3 kịch bản Bull/Base/Bear kèm mức hỗ trợ/kháng cự) hoàn toàn từ số liệu TimescaleDB thực tế, gắn cờ `usedFallback = true` và `modelUsed = "quantitative-fallback-engine"` để UI hiển thị minh bạch cho người dùng.

---

## 5. Danh mục API Nghiên cứu & Định lượng Cốt lõi

| Nhóm | Method & Endpoint | Chức năng chính |
|---|---|---|
| **Thị trường** | `GET /api/market/coins`, `GET /api/market/coins/{slug}`, `GET /api/market/coins/{slug}/candles`, `GET /api/market/global`, `GET /api/market/highlights`, `GET /api/market/sparklines`, `GET /api/market/fx`, `GET /api/market/categories` | Tra cứu bảng giá phân trang, chi tiết đồng tiền, nến OHLC từ TimescaleDB, thống kê toàn thị trường, top tăng/giảm/trending và tỷ giá VND/USD |
| **Phân tích** | `GET /api/market/coins/{slug}/analysis` | Trả về toàn bộ bộ chỉ số kỹ thuật, định lượng rủi ro, cơ bản, `CompositeScore`, `TrendSignal` và chuỗi RSI/MACD đồng bộ nến |
| **Tổng quan** | `GET /api/market/intelligence` | Chỉ số Tâm lý thị trường (0–100), Market Breadth, Top thanh khoản Vol/MCap và hiệu suất theo ngành (`MarketCache: 30s`) |
| **Bộ lọc** | `GET /api/market/screener` | Sàng lọc đa điều kiện (`rsiZone`, `macdState`, `trendSignal`, `liquidityTier`, `category`, `minScore`) trên Top 40 coins (`MarketCache: 60s`) |
| **So sánh** | `GET /api/market/analysis/compare` | So sánh 2–4 coins: chuỗi chuẩn hóa `% Return` / `Base 100` và ma trận tương quan log-return |
| **AI Analyst** | `GET /api/market/analysis/models`, `POST /api/market/analysis/chat` | Danh sách model cấu hình và chat phân tích định lượng có grounding + fallback |
| **Cá nhân hóa** | `GET/PUT/DELETE /api/market/watchlist`, `GET/POST/DELETE /api/market/alerts` | Danh sách theo dõi đồng bộ tài khoản & cảnh báo giá đánh giá theo từng chu kỳ sync |
| **Realtime** | `SignalR /hubs/market` | Push `TickerUpdated` và `CoinTickUpdated` mỗi lần `MarketDataSyncWorker` đồng bộ |

---

## 6. Kịch bản Demo Trực tiếp (Demo Script 5 Phút cho Hội đồng Chấm đồ án)

*Chuẩn bị trước giờ trình bày:* Khởi động Docker (`PostgreSQL/TimescaleDB` + `Redis`), chạy Backend API và Frontend (`http://localhost:5173`), kiểm tra trạng thái kết nối SignalR `Trực tiếp` (chấm xanh trên Header) và chuyển tiền tệ hiển thị thử giữa `USD` / `VND`.

| Thời lượng | Tuyến trang (URL) | Thao tác trực tiếp trên màn hình | Điểm nhấn kỹ thuật trình bày với Hội đồng |
|---|---|---|---|
| **0:00 – 0:40** | `/` *(Thị trường)* | Chỉ vào huy hiệu tuân thủ, thanh Global Stats, ticker marquee chạy giá trực tiếp, lọc theo ngành (`Layer 1`, `DeFi`) và chọn nhanh 2–3 coin vào khay **So sánh**. | Chứng minh dữ liệu cập nhật thời gian thực qua `MarketDataSyncWorker` + Redis Lock + SignalR `/hubs/market`, hỗ trợ quy đổi đa tiền tệ (`USD`/`VND`) tức thì. |
| **0:40 – 1:15** | `/insights` *(Tổng quan Thị trường)* | Mở trang Market Intelligence, chỉ vào đồng hồ **Sentiment Index (0–100)** cùng 4 điểm thành phần, bảng **Market Breadth**, **Liquidity Leaders** và hiệu suất **Sectors**. | Giải thích công thức 4 trụ cột (30% Breadth, 35% Momentum từ BTC RSI-14, 20% Stability, 15% Liquidity) tính từ dữ liệu thật trong DB và cache 30s qua Redis HybridCache. |
| **1:15 – 1:50** | `/screener` *(Bộ lọc Định lượng)* | Chọn bộ lọc kết hợp, ví dụ `MACD = Bullish` + `Liquidity = High` (hoặc `RSI = Oversold`), quan sát bảng tự xếp hạng theo `CompositeScore` rồi bấm nút chuyển các đồng top sang So sánh hoặc AI. | Nhấn mạnh hệ thống tự động tính điểm tổng hợp `[-100, +100]` từ 6 nhân tố kỹ thuật & thanh khoản trên nến `1h` của Top 40 tài sản. |
| **1:50 – 2:30** | `/compare` *(So sánh & Tương quan)* | So sánh `BTC`, `ETH`, `SOL`: chuyển chế độ biểu đồ `% Return` và `Base 100`, xem **Ma trận Tương quan Pearson**, sau đó dùng **What-If Simulator** (*Nếu ETH có vốn hóa của BTC*). | Giải thích cách đồng bộ mốc thời gian giao nhau để tính log-return correlation và mô phỏng định giá vốn hóa phi giao dịch. |
| **2:30 – 3:15** | `/coins/bitcoin` *(Chi tiết & DCA)* | Bật các đường overlay (`SMA7`, `SMA25`, `EMA12`, `Bollinger`) trên `lightweight-charts`, chuyển khung `1h` / `1d`, xem **Oscillator Chart (RSI & MACD)**, bảng chỉ số và chạy thử **DCA Simulator** (`$100`, bước `7` nến). | Chứng minh continuous aggregates `candles_1h`/`candles_1d` trong TimescaleDB phục vụ biểu đồ nến và bộ chỉ báo `QuantitativeIndicators` hoàn toàn nhất quán. |
| **3:15 – 4:05** | `/analyst` *(Trợ lý AI Chống Ảo giác)* | Chọn phương pháp luận `Tổng hợp` hoặc `Kỹ thuật`, gõ câu hỏi tiếng Việt (ví dụ: *"Phân tích kỹ thuật BTC và ETH hiện tại, so sánh rủi ro Sharpe và đưa ra 3 kịch bản theo dõi"*). Chỉ vào phần **Bằng chứng & Chỉ số nền** trả về kèm câu trả lời. | Trình bày cơ chế Grounded AI: backend tự nhận diện mã coin, tính toàn bộ chỉ số từ TimescaleDB trước khi gọi LLM qua OpenRouter, cùng cơ chế xoay vòng `:free` models và `quantitative-fallback-engine`. |
| **4:05 – 4:35** | `/login` $\rightarrow$ `/watchlist` *(Demo Account & Paper Portfolio)* | Tại `/login`, bấm 1 nút **"Dùng thử tài khoản Demo"** (`demo@coinbucket.local`) để tự động đăng nhập và seed `BTC`/`ETH`, sau đó mở `/watchlist` và bật chế độ **Danh mục mô phỏng (Paper Portfolio)**. | Chứng minh trải nghiệm không rào cản cho hội đồng chấm bài, tách biệt rõ Watchlist/Price Alerts đồng bộ server với Paper Portfolio chỉ lưu cục bộ phi lưu ký. |
| **4:35 – 5:00** | `/trade` *(Kiểm chứng Tuân thủ)* | Gõ trực tiếp `/trade` (hoặc `/wallet`, `/account/kyc`) lên thanh địa chỉ trình duyệt để hiển thị màn hình `ComplianceRedirectNotice`. | Khẳng định cam kết tuân thủ pháp luật Việt Nam: vô hiệu hóa triệt để mọi luồng giao dịch/lưu ký/KYC, chỉ phục vụ nghiên cứu thông tin. |
