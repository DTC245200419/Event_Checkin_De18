# Đề 18 — Hệ thống đăng ký sự kiện và check-in

Đồ án môn **Phát triển ứng dụng phân tán** (.NET 10 / ASP.NET Core).
Hệ thống quản lý đăng ký và check-in tại sự kiện, tập trung vào luồng sự kiện **pub/sub**.

## Kiến trúc mục tiêu

```
Participant Client → Event API → Database
                        │
                        ▼
                 RabbitMQ Topic Exchange
                   ┌────┴────┐
                   ▼         ▼
          Dashboard Service  Audit Worker
                   │
                 SignalR
                   ▼
            Dashboard Client
```

## Lộ trình 8 tuần

| Tuần | Nội dung | Trạng thái |
|------|----------|-----------|
| 1 | Event API (REST) — 6 endpoint, dữ liệu in-memory, chạy bằng Docker | ✅ Xong |
| 2 | Cơ sở dữ liệu (EF Core + SQLite) + tách Models/Dtos/Data + Swagger UI | ✅ Xong |
| 3 | RabbitMQ pub/sub (topic exchange) + 2 subscriber (Dashboard, Audit) | ✅ Xong |
| 4 | SignalR Hub — đẩy số liệu realtime từ Dashboard.Service | ✅ Xong |
| 5 | Dashboard Client (trang HTML hiển thị số liệu realtime) | ✅ Xong |
| 6 | Audit Worker lưu nhật ký vào database + Participant Client | ⬜ |
| 7 | Xử lý lỗi: idempotency, retry, dead-letter queue | ⬜ |
| 8 | Hoàn thiện Docker Compose + README + báo cáo | ⬜ |

## Cấu trúc code (sau Tuần 2)

```
src/Event.Api/
├── Models/        EventItem.cs, Registration.cs   (thực thể database)
├── Dtos/          Dtos.cs                          (hợp đồng dữ liệu API)
├── Data/          AppDbContext.cs                  (EF Core + seed dữ liệu)
└── Program.cs     cấu hình + 6 endpoint (dùng database)
```

- **Lưu trữ:** EF Core + **SQLite** (`events.db`), tạo tự động bằng `EnsureCreated()` khi khởi động (kèm 3 sự kiện mẫu). Không cần chạy migration.
- **Tài liệu API:** OpenAPI tại `/openapi/v1.json`, giao diện **Swagger UI** tại `/swagger`.

## API (Tuần 1)

| Method | Route | Chức năng |
|--------|-------|-----------|
| GET | `/events` | Danh sách sự kiện + số chỗ còn lại |
| GET | `/events/{id}` | Chi tiết một sự kiện |
| POST | `/events/{id}/registrations` | Đăng ký + sinh mã |
| DELETE | `/registrations/{id}` | Hủy đăng ký |
| POST | `/registrations/{id}/checkin` | Check-in (chặn trùng) |
| GET | `/events/{id}/registrations` | Danh sách người tham dự + trạng thái check-in |

## Tuần 3 — Pub/Sub với RabbitMQ (topic exchange)

Sau mỗi thao tác ghi, **Event.Api** publish một sự kiện lên **topic exchange** `event.exchange`:

| Thao tác REST | Routing key | Message |
|---------------|-------------|---------|
| Đăng ký | `participant.registered` | `ParticipantRegistered` (kèm mã) |
| Hủy đăng ký | `participant.cancelled` | `ParticipantCancelled` |
| Check-in | `participant.checkedin` | `ParticipantCheckedIn` |

Hai **subscriber độc lập**, mỗi service có **hàng đợi riêng** cùng ràng buộc mẫu `participant.#`
(nên cùng một sự kiện được gửi tới cả hai, xử lý tách biệt):

- **Dashboard.Service** — gom số liệu (đăng ký / hủy / check-in theo từng sự kiện), xem tại `GET /stats`.
- **Audit.Worker** — worker nền ghi nhật ký kiểm toán mỗi sự kiện ra log.

Hợp đồng message (record + hằng số tên exchange/queue/routing key) nằm ở thư viện dùng chung **Event.Contracts**.

## Cấu trúc code (sau Tuần 3)

```
src/
├── Event.Contracts/     Topology.cs, ParticipantEvents.cs   (hợp đồng pub/sub dùng chung)
├── Event.Api/           + Messaging/ (IEventPublisher, RabbitMqEventPublisher)
├── Dashboard.Service/   DashboardState.cs, DashboardConsumer.cs, /stats
└── Audit.Worker/        AuditConsumer.cs  (worker nền)
```


## Tuần 4 — SignalR: đẩy số liệu realtime

**Dashboard.Service** có thêm hub SignalR tại `/hubs/dashboard`. Mỗi khi consumer nhận một sự kiện
từ RabbitMQ và cập nhật `DashboardState`, service đẩy ngay xuống **mọi client đang kết nối**:

| Hàm phía client | Khi nào được gọi | Dữ liệu |
|-----------------|------------------|---------|
| `StatsUpdated` | Khi client vừa kết nối + sau mỗi sự kiện | Toàn bộ số liệu (`events`, `recent`) |
| `ActivityReceived` | Sau mỗi sự kiện | Hoạt động vừa xảy ra (`type`, `eventId`, `participantName`, `text`...) |

Client cũng có thể gọi lên hub hàm `GetStats()` để lấy số liệu hiện tại.

- Hub kiểu mạnh `Hub<IDashboardClient>` (file `Hubs/DashboardHub.cs`): sai tên hàm sẽ báo lỗi khi biên dịch.
- Consumer dùng `IHubContext<DashboardHub, IDashboardClient>` để gửi từ bên ngoài hub.
- Ack RabbitMQ **trước** khi đẩy SignalR: nếu đẩy lỗi, số liệu vẫn nằm trong `DashboardState` và lấy lại được qua `/stats`.

**Thử nghiệm:** mở http://localhost:5020/hub-test.html (trang thử tối thiểu), rồi đăng ký / check-in qua
Swagger của API — message `ActivityReceived` và `StatsUpdated` hiện ra ngay, không cần tải lại trang.
Giao diện dashboard đầy đủ: xem Tuần 5 bên dưới.

## Tuần 5 — Dashboard Client

Trang web hiển thị số liệu realtime, mở tại http://localhost:5020/. Trang do chính **Dashboard.Service**
phục vụ (thư mục `wwwroot/`), dùng HTML + CSS + JavaScript thuần và thư viện client `signalr.js`.

```
src/Dashboard.Service/wwwroot/
├── index.html           khung trang
├── css/dashboard.css    giao diện (co giãn theo màn hình điện thoại)
├── js/dashboard.js      kết nối hub + vẽ số liệu
└── hub-test.html        trang thử hub của Tuần 4
```

- **Số liệu tổng** và **số liệu từng sự kiện**: đăng ký, hủy, đang tham dự, check-in, tỉ lệ check-in.
- **Hoạt động gần đây:** 20 hoạt động mới nhất, dòng vừa tới được làm nổi bật.
- **Mất kết nối:** trang báo trạng thái và tự thử lại mỗi 3 giây; nối lại xong hub gửi ngay số liệu hiện tại.
- Tên người tham dự được gán bằng `textContent`, không dùng `innerHTML`, để tránh chèn mã độc (XSS).
- Endpoint kiểm tra dịch vụ chuyển từ `/` sang `/health`.

**Giới hạn hiện tại:** `DashboardState` nằm trong bộ nhớ nên số liệu về 0 khi khởi động lại Dashboard.Service.
Trang tải `signalr.js` từ CDN nên máy cần có Internet.

## Chạy bằng Docker Compose (khuyến nghị)

Chạy cả cụm (RabbitMQ + API + 2 subscriber) bằng một lệnh:

```bash
docker compose up --build
```

- Event API: http://localhost:5018 — Swagger UI: http://localhost:5018/swagger
- **Dashboard Client: http://localhost:5020/** — số liệu JSON: http://localhost:5020/stats — trang thử SignalR: http://localhost:5020/hub-test.html
- RabbitMQ Management UI: http://localhost:15672 (tài khoản `guest` / `guest`)

Thử luồng pub/sub: đăng ký / check-in qua Swagger của API, rồi xem Dashboard Client
cập nhật và log của service `audit` ghi nhận sự kiện.

Dừng cụm: `docker compose down` (thêm `-v` để xóa cả dữ liệu RabbitMQ).

### Chạy riêng Event.Api (cách cũ, Tuần 1–2)

```bash
docker build -t event-api:de18 -f src/Event.Api/Dockerfile src
docker run --rm -p 5018:8080 event-api:de18
```
