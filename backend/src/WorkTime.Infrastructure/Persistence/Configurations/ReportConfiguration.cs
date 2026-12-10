using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="Report"/> на таблицу reports (schema.sql v2, строки 198-209).
/// </summary>
public class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    /// <summary>
    /// Настраивает маппинг сущности <see cref="Report"/> на таблицу reports.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("reports");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.WorkDayId)
            .HasColumnName("work_day_id")
            .IsRequired();

        // [EF5] TEXT явно, иначе Pomelo обрезал бы текст до VARCHAR(255).
        builder.Property(e => e.Text)
            .HasColumnName("text")
            .HasColumnType("text")
            .IsRequired();

        // CreatedAt пишет EF (UTC); DEFAULT в контракте — только metadata ([EF10]).
        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("datetime")
            .IsRequired();

        // updated_at NULL до первой правки (BR12).
        builder.Property(e => e.UpdatedAt)
            .HasColumnName("updated_at")
            .HasColumnType("datetime");

        // [4b] решение руководителя: отчёт — ребёнок смены (schema.sql:208 -> ON DELETE CASCADE).
        // Каскад воспроизводит эталон: у InMemory удаление смены отчётом не блокируется.
        builder.HasOne<WorkDay>()
            .WithMany()
            .HasForeignKey(e => e.WorkDayId)
            .HasConstraintName("fk_reports_work_day")
            .OnDelete(DeleteBehavior.Cascade);

        // [D37] не более одного отчёта на рабочий день.
        builder.HasIndex(e => e.WorkDayId)
            .HasDatabaseName("uq_reports_work_day")
            .IsUnique();

        builder.Property<long>(ApplicationDbContext.RowVersionColumnName)
            .HasColumnName(ApplicationDbContext.RowVersionColumnName)
            .HasColumnType("bigint")
            .HasDefaultValue(0L)
            .IsConcurrencyToken();
    }
}
