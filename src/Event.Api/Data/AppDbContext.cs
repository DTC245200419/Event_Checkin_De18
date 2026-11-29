using Event.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Event.Api.Data;

// DbContext: cầu nối giữa code và database SQLite.
public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<EventItem> Events => Set<EventItem>();
    public DbSet<Registration> Registrations => Set<Registration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Cấu hình bảng Events.
        modelBuilder.Entity<EventItem>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Name).IsRequired();

            // Quan hệ 1 sự kiện - nhiều đăng ký.
            e.HasMany(x => x.Registrations)
             .WithOne(r => r.Event!)
             .HasForeignKey(r => r.EventId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // Cấu hình bảng Registrations.
        modelBuilder.Entity<Registration>(r =>
        {
            r.HasKey(x => x.Id);
            r.Property(x => x.ParticipantName).IsRequired();
            r.Property(x => x.Code).IsRequired();
            r.HasIndex(x => x.Code).IsUnique(); // mã đăng ký là duy nhất
        });

        // Seed dữ liệu mẫu — áp dụng khi EnsureCreated tạo database.
        modelBuilder.Entity<EventItem>().HasData(
            new EventItem { Id = 1, Name = "Hội thảo .NET", Description = "Giới thiệu hệ phân tán", Capacity = 3 },
            new EventItem { Id = 2, Name = "Workshop Docker", Description = "Thực hành container", Capacity = 50 },
            new EventItem { Id = 3, Name = "Talkshow AI", Description = "Xu hướng AI 2026", Capacity = 100 }
        );
    }
}
