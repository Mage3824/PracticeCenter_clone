using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="Absence"/> на таблицу absences (schema.sql v2, строки 132-146).
/// </summary>
public class AbsenceConfiguration : IEntityTypeConfiguration<Absence>
{
    /// <summary>
    /// Настраивает маппинг <see cref="Absence"/> на таблицу absences: колонки, ключ, индексы и внешние ограничения.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<Absence> builder)
    {
        builder.ToTable("absences");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        // [EF1]/[EF2]: Date -> absence_date DATE, временная часть обнуляется при записи.
        builder.Property(e => e.Date)
            .HasColumnName("absence_date")
            .HasColumnType("date")
            .HasConversion(WorkTimeValueConverters.DateOnly)
            .IsRequired();

        // [EF1]/[EF6]: Reason -> type ENUM с точными именами AbsenceReason.
        builder.Property(e => e.Reason)
            .HasColumnName("type")
            .HasConversion<string>()
            .HasColumnType("ENUM('Sick','Leave','DayOff','Absence')")
            .IsRequired();

        // [D17]/[D18] created_by_user_id NULL — легаси-записи без автора допускаются.
        builder.Property(e => e.CreatedByUserId)
            .HasColumnName("created_by_user_id");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .HasConstraintName("fk_absences_user")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.CreatedByUserId)
            .HasConstraintName("fk_absences_creator")
            .OnDelete(DeleteBehavior.Restrict);

        // [D35] один статус на сотрудника на дату (гонка AbsenceService).
        builder.HasIndex(e => new { e.UserId, e.Date })
            .HasDatabaseName("uq_absences_user_date")
            .IsUnique();

        // user_id покрывается левым столбцом uq_absences_user_date; индекс нужен
        // только для created_by_user_id.
        builder.HasIndex(e => e.CreatedByUserId).HasDatabaseName("ix_absences_created_by_user_id");

        // [EF8] created_at: свойства Absence.CreatedAt нет — DEFAULT держат метаданные EF Core.
        builder.Property<DateTime>("created_at")
            .HasColumnName("created_at")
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
