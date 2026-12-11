# Nhật ký phiên triển khai xuyên đêm — CoinBucket Capstone

> Mục đích: để orchestrator (`/overnight`, xem `docs/agent-orchestration.md`) và người dùng
> nối tiếp công việc mà không cần hỏi lại. Cập nhật sau mỗi vòng improve.

## Trạng thái cuối phiên 2026-12-12 (múi giờ máy dev)

**App chạy được end-to-end và đã kiểm chứng trực tiếp trên trình duyệt:**

- `docker compose up -d` (TimescaleDB + Redis + Mailpit + Aspire) → API simulated
  (`dotnet run --project backend/src/Api/CoinBucket.Api --launch-profile simulated`,
  http://localhost:5080) → frontend (`cd frontend && npm run dev`, http://localhost:5173).
- Mọi route chính render đúng dữ liệu thật: `/`, `/insights`, `/screener`, `/compare`,
  `/analyst`, `/coins/bitcoin`, `/watchlist`, `/login`. `/trade` hiện ComplianceRedirectNotice.
- Chatbot AI trả lời thật qua OpenRouter `:free` (token trong `.env` gốc repo):
  `nvidia/nemotron-3.5-lightning:free`, grounded theo RSI/MACD/Bollinger tính từ nến DB,
  có fallback `quantitative-fallback-engine` khi model lỗi. Đã test cả qua API lẫn UI.
- Nút "Dùng thử tài khoản Demo" đăng nhập được, watchlist seed sẵn BTC/ETH.
- SignalR live ("Trực tiếp" trên header), chuyển USD/VND tức thì.

### Kiểm tra tự động (đều xanh)

| Hạng mục | Kết quả |
|---|---|
| `dotnet build backend/CoinBucket.slnx` | 0 warning / 0 error |
| Market unit tests (gồm Analysis validators + QuantitativeIndicators) | 99/99 |
| Architecture tests | 50/50 |
| Frontend `typecheck` + `lint` | pass (0 error; 7 warning cũ) |
| Frontend tests | 184/184 |
| Frontend `build` | pass |

### Việc đã sửa trong phiên này (trên nền code capstone của phiên trước)

1. **Setup orchestrator** (`opencode.jsonc` + `docs/agent-orchestration.md`):
   `orchestrator` = MiniMax M4 `#max` (mặc định, bị cấm tự sửa file),
   `implementer` = Muse Ember 1.1 `#max`, `reviewer` = MiniMax M4 `#max`;
   lệnh `/overnight` và `/demo-check`.
2. **Backend build vỡ do advisory NuGet mới** (NU1902/NU1903): bump
   `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Identity.Stores`,
   `Microsoft.EntityFrameworkCore(.Design)`, `System.Formats.Cbor` lên 10.0.16 và thêm
   transitive pin `Microsoft.Bcl.Cryptography` + `Microsoft.Extensions.Identity.Core` 10.0.16
   trong `backend/Directory.Packages.props`.
3. **CategorySyncService lỗi EF tracking mỗi chu kỳ** (`CoinCategoryLink` identity conflict):
   thay `ExecuteDelete` + `Add` bằng diff tracked (remove phần không còn khớp, add phần mới).
   Log sync hiện sạch.
4. **Frontend lint 7 lỗi `no-explicit-any`** trong `admin-api.ts`: thay `(api as any)` bằng
   typed `rawApi` escape-hatch (schema OpenAPI chưa có `/api/admin/kyc/*` — regen bằng
   `npm run gen:api` khi API đang chạy rồi gỡ escape-hatch).
5. **2 test frontend fail do drift i18n/policy**: test sessions-card tìm nút "Sign out all"
   trong khi UI là "Sign out all devices"; test reset-password kỳ vọng thông điệp class cũ
   ("must contain a digit") trong khi policy SEC-006 chỉ còn min 12 ký tự — cập nhật test
   và sửa luôn dòng mô tả sai policy trong `reset-password-form.tsx`.

### Biết trước (chưa xử lý — ngoài phạm vi demo)

- **Trading module vẫn chạy nền** (demo bot, ledger drift, `FeeTierRecalcWorker` overflow
  trên dữ liệu DB cũ). UI đã vô hiệu hóa toàn bộ `/trade`, `/wallet`, `/convert`, `/assets`,
  KYC bằng `ComplianceRedirectNotice` nên không ảnh hưởng bản demo nghiên cứu; cân nhắc
  tắt hẳn engine host này trong bản nộp đồ án.
- Console trình duyệt có 401 ở `/api/auth/refresh` khi chưa đăng nhập (hành vi sẵn có).
- Nến `1d` trong simulated profile còn ít (~8 nến) — biểu đồ so sánh 1d vì vậy ngắn;
  dùng profile mặc định (CoinGecko) nếu muốn lịch sử dài, hoặc giữ simulated cho ổn định.
- Chạy API bằng `dotnet run` cần `dotnet` trong PATH; máy dev hiện chỉ có ở
  `C:\Program Files\dotnet\dotnet.exe` (đã ghi vào runbook trong `docs/agent-orchestration.md`).

## Backlog improve tiếp (orchestrator tự chạy theo thứ tự)

1. Regen `frontend/src/lib/api/schema.d.ts` (`npm run gen:api`) rồi gỡ `rawApi` trong `admin-api.ts`.
2. Tắt/gọn Trading background workers khi chạy profile capstone (một cấu hình trong appsettings).
3. Bổ sung kịch bản demo 5 phút đã có trong `docs/capstone-overview.md` §6 — kiểm tra lại
   từng bước trên môi trường sạch (`docker compose down -v` rồi lên lại từ đầu).
4. Ảnh chụp các trang chính để đưa vào báo cáo đồ án (đã chụp home + analyst trong phiên này).
