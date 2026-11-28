# Tiến độ backlog

## OBS-002 — Production metrics, dashboards & frontend error tracking
- Đã làm: thêm meter `CoinBucket.Market` (ingestion lag, lỗi provider, thời lượng sync, số coin) và `CoinBucket.SignalR` (kết nối theo hub); Sentry frontend với release/environment và chặn PII; stack Grafana LGTM + dashboard tự provision + tài liệu vận hành.
- Test: build 0 warning/0 error; API unit 2/2; Market unit 79/79; architecture 50/50; integration 189/189; CSharpier sạch; frontend typecheck/build OK và 179 test pass; đã chạy thử LGTM thấy lag, coin counter, SignalR gauge trên Prometheus và dashboard; lint frontend còn 5 lỗi cũ ở count-up/transfer-history không thuộc OBS-002.
- Nhánh: feat/obs-002-production-observability (kèm cherry-pick c343c54 để integration xanh trên main).
- Commit: c1c75b2.
- Tiếp theo: xác minh một mục P1 còn thiếu trước khi code, hoặc dừng sau mục thứ 2.
