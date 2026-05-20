using Microsoft.EntityFrameworkCore;
using SmartScada.Infrastructure.Storage.Db.Entities;

namespace SmartScada.Infrastructure.Storage.Db;

public sealed class SmartScadaDbContext : DbContext
{
    public SmartScadaDbContext(DbContextOptions<SmartScadaDbContext> options)
        : base(options)
    {
    }

    public DbSet<SystemLogEntity> SystemLogs => Set<SystemLogEntity>();
    public DbSet<TagHistoryEntity> TagHistories => Set<TagHistoryEntity>();
    public DbSet<EventHistoryEntity> EventHistories => Set<EventHistoryEntity>();
    public DbSet<MesUploadTaskEntity> MesUploadTasks => Set<MesUploadTaskEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SystemLogEntity>(entity =>
        {
            entity.ToTable("SystemLogs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Level).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Module).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Message).HasMaxLength(1024).IsRequired();
            entity.Property(x => x.Details).HasMaxLength(4096);
            entity.HasIndex(x => x.Timestamp);
            entity.HasIndex(x => new { x.Module, x.Timestamp });
            entity.HasIndex(x => new { x.Level, x.Timestamp });
        });

        modelBuilder.Entity<TagHistoryEntity>(entity =>
        {
            entity.ToTable("TagHistory");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TagName).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Value).HasMaxLength(1024);
            entity.Property(x => x.Quality).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ArchiveReason).HasMaxLength(64).IsRequired();
            entity.HasIndex(x => new { x.TagName, x.Timestamp });
        });

        modelBuilder.Entity<EventHistoryEntity>(entity =>
        {
            entity.ToTable("EventHistory");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EventType).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Source).HasMaxLength(128).IsRequired();
            entity.Property(x => x.BusinessKey).HasMaxLength(256);
            entity.Property(x => x.Severity).HasMaxLength(32);
            entity.Property(x => x.Message).HasMaxLength(1024).IsRequired();
            entity.Property(x => x.PayloadJson).HasMaxLength(8192);
            entity.HasIndex(x => new { x.EventType, x.Timestamp });
            entity.HasIndex(x => x.BusinessKey);
        });

        modelBuilder.Entity<MesUploadTaskEntity>(entity =>
        {
            entity.ToTable("MesUploadTasks");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasMaxLength(128);
            entity.Property(x => x.WorkOrderNo).HasMaxLength(128).IsRequired();
            entity.Property(x => x.TaskType).HasMaxLength(64).IsRequired();
            entity.Property(x => x.BusinessKey).HasMaxLength(256).IsRequired();
            entity.Property(x => x.PayloadJson).HasMaxLength(8192);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.DeadLetterReason).HasMaxLength(2048);
            entity.Property(x => x.ErrorMessage).HasMaxLength(2048);
            entity.HasIndex(x => new { x.WorkOrderNo, x.CreatedAt });
            entity.HasIndex(x => new { x.TaskType, x.BusinessKey }).IsUnique();
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => new { x.Status, x.NextRetryAt });
        });
    }
}
