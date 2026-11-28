# Tiến độ backlog

## OBS-001 — Structured logging & tracing (Serilog + OpenTelemetry)
- Đã làm: xác minh Serilog/OTLP, Redis, Npgsql, HTTP và SignalR đã được bật; thêm template console có TraceId và 9 unit test cho enricher trace id/che email-secret.
- Test: build 0 warning/0 error, API unit 9/9, architecture 50/50, integration 189/189, CSharpier sạch.
- Nhánh: feat/obs-001-observability (kèm cherry-pick c343c54 để sửa integration test vốn đỏ trên main).
- Commit: adfd97b.
- Tiếp theo: xác minh mục P0 kế tiếp trước khi code.
