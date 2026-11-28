# Tiến độ backlog

## DTL-004 — Live price on detail page
- Đã làm: nến cuối cùng trên trang chi tiết cập nhật theo ticker SignalR qua `series.update` (close/high/low), không refetch và không reset zoom; giá đã có sẵn flash xanh/đỏ; thêm helper `withLivePrice` + 4 unit test.
- Test: frontend typecheck/build OK, 180/180 test pass, Prettier và ESLint trên file thay đổi sạch; backend build 0 warning/0 error, toàn bộ unit test pass, architecture 50/50, integration 189/189, CSharpier sạch.
- Nhánh: feat/dtl-004-live-detail-candle (kèm cherry-pick c343c54 để integration xanh trên main).
- Commit: 699c486.
- Tiếp theo: đã đủ 3 mục trong đợt này; dừng, không merge/PR/push main.
