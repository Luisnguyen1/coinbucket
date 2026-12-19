# ERD CoinBucket — Mục đích từng bảng (P1–P3, EPIC 1–19)

![ERD CoinBucket](./coinbucket-erd.png)

File gốc: [`coinbucket-erd.drawio`](./coinbucket-erd.drawio) (mở bằng app.diagrams.net, draw.io desktop hoặc extension "Draw.io Integration" trong VS Code).

## Quy ước

- Mỗi module là một **schema Postgres riêng**.
- Các bảng chỉ tham chiếu sang module khác bằng id (đánh dấu **REF**), không dùng khóa ngoại và không JOIN giữa các schema.
- `PK` khóa chính · `FK` khóa ngoại (cùng schema) · `UK` duy nhất · `REF` id của module khác.
- `numeric` = `numeric(38,18)` · id = `uuid` v7 · thời gian = `timestamptz` (UTC) · `enum` = `varchar` + `CHECK`.

## 1. `identity`: tài khoản và bảo mật (EPIC ACC, SEC, ADM)

| Bảng | Mục đích | Tính năng |
|---|---|---|
| **users** | Tài khoản người dùng: email, mật khẩu đã băm, trạng thái xác thực email, 2FA (khóa TOTP mã hóa, recovery code đã băm), mã anti-phishing, trạng thái `active/frozen/closed`, số lần đăng nhập sai và thời điểm hết khóa. Cột `preferences` lưu cài đặt cá nhân (tiền tệ hiển thị, giao diện, múi giờ). | ACC-001/003/005/006, SEC-001/004, ADM-002 |
| **user_roles** | Gán vai trò quản trị (support, compliance, ops, finance, super_admin) cho nhân viên. Bản thân vai trò và quyền được định nghĩa trong code, bảng này chỉ lưu ai có vai trò nào. | ADM-001 |
| **refresh_tokens** | Mỗi dòng là một phiên đăng nhập (session). Lưu hash của refresh token, `family_id` để phát hiện token bị dùng lại, cùng thiết bị, IP và lần hoạt động cuối để người dùng xem và thu hồi phiên. | ACC-002, SEC-002 |
| **login_history** | Lịch sử đăng nhập thành công/thất bại (IP, thiết bị, quốc gia), lưu 90 ngày. Dùng để phát hiện đăng nhập từ thiết bị mới và gửi cảnh báo. | SEC-003, ACC-005 |
| **api_keys** | API key cho trader dùng bot: secret được mã hóa, quyền (`read/trade/withdraw`), danh sách IP được phép. Mọi request phải ký bằng HMAC. | SEC-005, API-001 |
| **external_logins** | Liên kết tài khoản với nhà cung cấp đăng nhập bên ngoài (Google). | ACC-007 |
| **passkeys** | Khóa WebAuthn/passkey của người dùng, dùng để đăng nhập không mật khẩu hoặc làm yếu tố xác thực thứ 2. | SEC-007 |

## 2. `market`: dữ liệu thị trường (EPIC MKT, LST, DTL, RT, WCH)

| Bảng | Mục đích | Tính năng |
|---|---|---|
| **coins** | Danh mục coin theo kiểu CoinMarketCap: tên, ký hiệu, slug, mô tả, cùng ảnh chụp số liệu mới nhất (giá, % 24h, vốn hóa, volume, nguồn cung, ATH). `backfilled_to` đánh dấu lịch sử giá đã được nạp tới đâu. | MKT-002/004, LST-001, DTL-001 |
| **categories** | Danh mục coin (Layer 1, DeFi, Stablecoin, Meme, AI…). | LST-004 |
| **coin_categories** | Bảng nối nhiều-nhiều giữa coin và danh mục, dùng để lọc bảng thị trường theo danh mục. | LST-004 |
| **price_ticks** | Hypertable TimescaleDB lưu từng lần ghi nhận giá của mỗi coin theo thời gian. Nến OHLCV và sparkline 7 ngày được tính từ bảng này. Dữ liệu chỉ thêm, không sửa. | MKT-003/006, DTL-002, LST-006 |
| **fx_rates** | Tỷ giá USD → VND/EUR…, cập nhật hằng giờ, để hiển thị giá theo đơn vị tiền tệ người dùng chọn. | LST-007 |
| **watchlists** | Danh sách theo dõi có tên của người dùng; mỗi người có thể có nhiều danh sách. | WCH-001/003 |
| **watchlist_items** | Các coin nằm trong từng watchlist, kèm thứ tự sắp xếp. | WCH-001/002/003 |

## 3. `kyc`: định danh và hạn mức (EPIC KYC)

| Bảng | Mục đích | Tính năng |
|---|---|---|
| **kyc_profiles** | Trạng thái KYC hiện tại của mỗi người dùng: cấp (tier 0/1/2), trạng thái (pending/review/approved/rejected/expired), mã hồ sơ bên nhà cung cấp, người duyệt và ghi chú, ngày hết hạn giấy tờ. | KYC-001/004/005 |
| **kyc_checks** | Lịch sử từng kết quả xác minh nhận từ webhook của Sumsub/Onfido. `provider_event_id` là duy nhất, nên cùng một webhook gửi lại nhiều lần chỉ được xử lý một lần. | KYC-002 |
| **tier_limits** | Hạn mức theo tier, ví dụ: tier 1 được rút tối đa X USD mỗi ngày. Có thể thay đổi mà không cần deploy lại. | KYC-003 |

## 4. `audit`: nhật ký kiểm toán và dữ liệu cá nhân (EPIC AUD)

| Bảng | Mục đích | Tính năng |
|---|---|---|
| **audit_log** | Nhật ký chỉ được thêm, không được sửa hay xóa: ai làm gì, lúc nào, từ IP nào, dữ liệu trước và sau thay đổi. Mỗi dòng chứa hash của dòng trước (`prev_hash` → `hash`), nên nếu có ai sửa dữ liệu thì sẽ phát hiện được. | AUD-001/002, ADM-001 |
| **data_requests** | Yêu cầu xuất dữ liệu cá nhân hoặc xóa tài khoản theo GDPR / Nghị định 13 (PDPD). Lưu trạng thái xử lý và link tải file. | AUD-003 |

## 5. `notifications`: thông báo (EPIC NTF)

| Bảng | Mục đích | Tính năng |
|---|---|---|
| **notifications** | Thông báo trong ứng dụng (biểu tượng chuông), có `read_at` để đếm số chưa đọc. | NTF-002 |
| **email_messages** | Hàng đợi email: template, người nhận, trạng thái, số lần thử, lỗi gần nhất và thời điểm thử lại (retry có backoff). | NTF-001, ACC-003/004, SEC-003 |
| **notification_preferences** | Người dùng bật/tắt từng loại thông báo trên từng kênh (email / in-app). Riêng thông báo bảo mật thì luôn được gửi. | NTF-003 |

## 6. `wallet`: sổ cái kế toán kép (EPIC LED)

| Bảng | Mục đích | Tính năng |
|---|---|---|
| **assets** | Danh sách tài sản giao dịch được (BTC, USDT…), kèm số chữ số thập phân và liên kết sang `market.coins`. | LED-001, TRD-001 |
| **ledger_accounts** | Tài khoản kế toán, mỗi tài khoản ứng với một tổ hợp (chủ sở hữu, tài sản, mục đích). Ví dụ: `user:123:BTC:available`, `user:123:BTC:locked`, `exchange:fees:BTC`. | LED-001 |
| **journal_entries** | Mỗi nghiệp vụ tiền (khóa tiền khi đặt lệnh, khớp lệnh, thu phí, điều chỉnh) tạo đúng một bút toán. `reference` là duy nhất, nên không bị ghi trùng. Muốn sửa sai thì tạo bút toán đảo (`reverses_entry_id`). | LED-001, TRD-005 |
| **postings** | Các dòng ghi Nợ/Có của từng bút toán. Tổng các dòng của một bút toán, tính theo từng tài sản, luôn bằng 0. Không bao giờ sửa. | LED-001/005 |
| **balances** | Số dư để đọc nhanh: `available` (khả dụng) và `locked` (đang bị khóa bởi lệnh). Được cập nhật trong cùng transaction với `postings`; ràng buộc CHECK không cho số dư âm. Job hằng giờ đối chiếu bảng này với `postings` để phát hiện sai lệch. | LED-002/005, TUI-004 |
| **adjustments** | Điều chỉnh số dư thủ công theo cơ chế maker-checker: một người tạo, một người khác duyệt. Lưu lý do, mã ticket, và bút toán sinh ra sau khi được duyệt. | LED-004 |
| **idempotency_keys** | Lưu `Idempotency-Key` cùng response gốc. Khi client gửi lại cùng request, hệ thống trả lại kết quả cũ thay vì thực hiện lại thao tác chuyển tiền. | LED-003 |

## 7. `trading`: sàn giao dịch spot (EPIC TRD, MDX, TUI, API, ADX)

| Bảng | Mục đích | Tính năng |
|---|---|---|
| **trading_pairs** | Cặp giao dịch (BTC_USDT): tài sản cơ sở và tài sản định giá, bước giá (`tick_size`), bước khối lượng (`lot_size`), giá trị lệnh tối thiểu, biên độ giá cho phép, trạng thái (đang giao dịch hoặc tạm dừng). | TRD-001/009, ADX-001 |
| **orders** | Lệnh của người dùng: limit, market hoặc stop-limit; GTC/IOC/FOK; post-only; chế độ chống tự khớp (STP); khối lượng đã khớp; trạng thái. Cặp `client_order_id` + user là duy nhất để chống đặt trùng lệnh. | TRD-002/006/007/009, TUI-003 |
| **trades** | Hypertable lưu mỗi lần khớp lệnh: lệnh maker và taker, giá, khối lượng, phí từng bên, thời điểm đã ghi vào sổ cái (`settled_at`). Nến và ticker 24h của sàn được tính từ bảng này. | TRD-005, MDX-002/003, TUI-003 |
| **fee_tiers** | Bảng phí maker/taker theo cấp VIP, xét theo khối lượng giao dịch 30 ngày. | TRD-008, ADX-001 |
| **user_fee_tiers** | Cấp phí hiện tại của từng người dùng, tính lại hằng ngày từ khối lượng 30 ngày. | TRD-008 |
| **engine_commands** | Nhật ký lệnh của matching engine (đặt, hủy, sửa), đánh số tuần tự theo từng cặp. Phát lại nhật ký này thì engine dựng lại đúng trạng thái cũ. | TRD-004, ADX-002 |
| **engine_snapshots** | Ảnh chụp định kỳ sổ lệnh trong bộ nhớ. Khi khởi động lại, engine nạp snapshot rồi chỉ phát lại các lệnh phát sinh sau đó, để khôi phục nhanh (dưới 30 giây). | TRD-004 |

## Những thứ cố ý không làm thành bảng

- **Nến OHLCV và ticker 24h**: tính bằng `time_bucket` / continuous aggregate trên `price_ticks` và `trades`.
- **Sổ lệnh (order book depth)**: nằm trong bộ nhớ của matching engine, dựng lại từ `engine_snapshots` + `engine_commands`.
- **Coin trending, rate limit, khóa phân tán, nhóm SignalR**: lưu trong Redis.
- **Token xác thực email và reset mật khẩu**: là token có chữ ký và hạn dùng do ASP.NET Identity tạo, không cần lưu vào DB.
- **Vai trò và quyền**: định nghĩa trong code; chỉ lưu việc gán vai trò (`user_roles`).
- **Giấy tờ KYC**: chỉ lưu ở nhà cung cấp KYC; hệ thống chỉ giữ trạng thái và mã tham chiếu.
- **Hạn mức đã dùng**: tính từ sổ cái (`postings`) rồi so với `tier_limits`.

## Khác biệt so với code hiện tại

- `market.watchlist_items` hiện có khóa `(user_id, coin_id)`. Trong ERD, khóa là `(watchlist_id, coin_id)` và có thêm bảng `watchlists` để hỗ trợ nhiều watchlist (WCH-003). Cần một migration.
- `identity.refresh_tokens` có thêm các cột `device`, `ip_address`, `last_seen_at`, `family_id` để làm tính năng quản lý phiên và thiết bị (SEC-002).
