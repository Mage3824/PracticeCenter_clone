using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="Break"/> на таблицу shift_breaks (schema.sql v2, строки 181-191).
/// </summary>
public class BreakConfiguration : IEntityTypeConfiguration<Break>
{
    /// <summary>
    /// Описывает схему сущности <see cref="Break"/> для EF Core: колонки, ключ, индекс и каскад.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<Break> builder)
    {
        builder.ToTable("shift_breaks");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        // [D23] Колонка work_shift_id переименована в work_day_id.
        builder.Property(e => e.WorkDayId)
            .HasColumnName("work_day_id")
            .IsRequired();

        // [EF3] [D09] время суток → TIME.
        builder.Property(e => e.StartTime)
            .HasColumnName("start_time")
            .HasColumnType("time")
            .IsRequired();

        builder.Property(e => e.EndTime)
            .HasColumnName("end_time")
            .HasColumnType("time");

        // [EF4] Duration → duration_minutes INT (минуты, округление вниз); NULL = открытый перерыв.
        // DEFAULT 0 из контракта ([D39]) не объявлен: EF пометит колонку ValueGeneratedOnAdd и вернёт 0 вместо null.
        builder.Property(e => e.Duration)
            .HasColumnName("duration_minutes")
            .HasColumnType("int")
            .HasConversion(WorkTimeValueConverters.DurationMinutes);

        builder.Property(e => e.CountedInReports)
            .HasColumnName("counted_in_reports")
            .HasDefaultValue(true)
            .IsRequired();

        // [D41] Перерывы — дети смены, удаляются вместе со сменой; каскад воспроизводит эталон
        // (DevRepositories.WorkTime.cs:186-188), Schema.sql:190 — ON DELETE CASCADE.
        builder.HasOne<WorkDay>()
            .WithMany()
            .HasForeignKey(e => e.WorkDayId)
            .HasConstraintName("fk_breaks_shift")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => e.WorkDayId).HasDatabaseName("ix_shift_breaks_work_day_id");

        builder.Property<long>(ApplicationDbContext.RowVersionColumnName)
            .HasColumnName(ApplicationDbContext.RowVersionColumnName)
            .HasColumnType("bigint")
            .HasDefaultValue(0L)
            .IsConcurrencyToken();
    }
}
