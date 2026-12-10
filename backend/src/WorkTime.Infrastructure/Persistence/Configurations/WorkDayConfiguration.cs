using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="WorkDay"/> на таблицу work_shifts (schema.sql v2, строки 155-173).
/// </summary>
public class WorkDayConfiguration : IEntityTypeConfiguration<WorkDay>
{
    /// <summary>
    /// Настраивает схему сущности <see cref="WorkDay"/>: имена столбцов, типы, уникальный
    /// индекс «сотрудник + дата» и ограничение внешнего ключа пользователя.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<WorkDay> builder)
    {
        builder.ToTable("work_shifts");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        // [EF1]/[EF2]: Date -> work_date DATE, временная часть обнуляется при записи.
        builder.Property(e => e.Date)
            .HasColumnName("work_date")
            .HasColumnType("date")
            .HasConversion(WorkTimeValueConverters.DateOnly)
            .IsRequired();

        // [EF3] [D08] время суток, а не дата-время → TIME.
        builder.Property(e => e.StartTime)
            .HasColumnName("start_time")
            .HasColumnType("time")
            .IsRequired();

        builder.Property(e => e.EndTime)
            .HasColumnName("end_time")
            .HasColumnType("time");

        // [EF6] [D05] статус несёт и смысл «закрыт системой» (AutoFinished).
        builder.Property(e => e.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasColumnType("ENUM('Active','Finished','AutoFinished')")
            .IsRequired();

        builder.Property(e => e.CountedInReports)
            .HasColumnName("counted_in_reports")
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(e => e.IsBreakLimitExceeded)
            .HasColumnName("is_break_limit_exceeded")
            .HasDefaultValue(false)
            .IsRequired();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .HasConstraintName("fk_shifts_user")
            .OnDelete(DeleteBehavior.Restrict);

        // [D34] одна смена на сотрудника на дату; левый столбец покрывает FK user_id,
        // поэтому отдельный индекс на user_id не нужен.
        builder.HasIndex(e => new { e.UserId, e.Date })
            .HasDatabaseName("uq_work_shifts_user_date")
            .IsUnique();

        // [EF8] net_work_minutes — производный показатель WorkTimeService, свойства нет.
        builder.Property<int>("net_work_minutes")
            .HasColumnName("net_work_minutes")
            .HasDefaultValue(0)
            .IsRequired();

        // [EF8] created_at/updated_at — свойств WorkDay.CreatedAt/UpdatedAt нет;
        // «ON UPDATE CURRENT_TIMESTAMP» из контракта в EF не выражается (см. отчёт).
        builder.Property<DateTime>("created_at")
            .HasColumnName("created_at")
            .HasColumnType("datetime")
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .ValueGeneratedOnAdd();

        builder.Property<DateTime>("updated_at")
            .HasColumnName("updated_at")
            .HasColumnType("datetime")
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .ValueGeneratedOnAdd();

        builder.Property<long>(ApplicationDbContext.RowVersionColumnName)
            .HasColumnName(ApplicationDbContext.RowVersionColumnName)
            .HasColumnType("bigint")
            .HasDefaultValue(0L)
            .IsConcurrencyToken();
    }
}
