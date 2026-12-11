# Cấu hình Orchestrator — chạy agent xuyên đêm

Thiết lập ở thư mục gốc repo (`opencode.jsonc`), áp dụng ngay cho mọi session mới
(không cần restart; gõ `/reload` nếu TUI chưa nhận):

| Vai trò | Agent | Model | Việc chính |
|---|---|---|---|
| Điều phối | `orchestrator` (mặc định) | `opencode-go/minimax-m4#max` | Lập kế hoạch, chia việc, nghiệm thu — bị cấm tự sửa file (`edit: deny`) |
| Triển khai | `implementer` (subagent) | `opencode-go/muse-ember-1.1-free#max` | Viết code end-to-end, build/test tới xanh |
| Phản biện | `reviewer` (subagent) | `opencode-go/minimax-m4#max` | Rà diff: phạm vi phi lưu ký, module boundaries, số liệu thật, vi/en |

## Cách chạy xuyên đêm

1. Mở OpenCode ở thư mục repo, chọn agent **orchestrator** (mặc định khi mở session mới).
2. Gõ `/overnight`. Orchestrator tự đọc `AGENTS.md`/`PRODUCT.md`/`DESIGN.md`/
   `docs/capstone-overview.md`, lập todo, giao việc cho `implementer`,
   nhờ `reviewer` rà soát, rồi lặp vòng improve — không hỏi người dùng.
3. Tiến độ từng vòng được ghi vào `docs/overnight-progress.md` để sáng dậy đọc lại
   hoặc để phiên sau nối tiếp.

Kiểm tra nhanh bất kỳ lúc nào: `/demo-check`.

## Giới hạn cần biết

- Ngân sách usage (5 giờ) là của tài khoản/provider — agent không tự nới được;
  khi gần cạn, `/overnight` yêu cầu orchestrator dừng và tổng kết vào
  `docs/overnight-progress.md` thay vì treo giữa chừng.
- `default_agent` chỉ áp dụng cho session mới; session đang mở giữ nguyên agent.
- Token OpenRouter để trong `.env` gốc repo (`BASE_URL`, `API_TOKEN`) — backend đọc
  qua `DotEnvConfiguration` + `OpenRouterOptions`; không commit `.env`.
- Nếu MiniMax M4 hết quota, đổi tạm bằng cách sửa `model` của `orchestrator`
  trong `opencode.jsonc` (ví dụ `opencode-go/minimax-m3.1-flash#max`).
