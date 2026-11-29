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

## Lộ trình 5 tuần

| Tuần | Nội dung | Trạng thái |
|------|----------|-----------|
| 1 | Event API (REST) — 6 endpoint, dữ liệu in-memory, chạy bằng Docker | ✅ Xong |
| 2 | Cơ sở dữ liệu (EF Core + SQLite) + tách Models/Dtos/Data + Swagger UI | ✅ Xong |
| 3 | RabbitMQ pub/sub + 2 subscriber (Dashboard, Audit) | ⬜ |
| 4 | SignalR realtime dashboard | ⬜ |
| 5 | Docker Compose + xử lý lỗi + báo cáo | ⬜ |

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

## Chạy bằng Docker

```bash
cd src/Event.Api
docker build -t event-api:de18 .
docker run --rm -p 5018:8080 event-api:de18
```

- Danh sách sự kiện: http://localhost:5018/events
- Swagger UI: http://localhost:5018/swagger
