using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="PeriodClosure"/> на таблицу accounting_periods (schema.sql v2, строки 110-126).
/// </summary>
public class PeriodClosureConfiguration : IEntityTypeConfiguration<PeriodClosure>
{
    /// <summary>
    /// Применяет настройки EF Core для сущности PeriodClosure: колонки, внешние ключи, индексы и версионность строки.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<PeriodClosure> builder)
    {
        builder.ToTable("accounting_periods");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        // Колонки year_num/month_num: year/month коллизировали бы с SQL YEAR()/MONTH().
        builder.Property(e => e.Year)
            .HasColumnName("year_num")
            .IsRequired();

        builder.Property(e => e.Month)
            .HasColumnName("month_num")
            .IsRequired();

        builder.Property(e => e.IsClosed)
            .HasColumnName("is_closed")
            .HasDefaultValue(false)
            .IsRequired();

        builder.Property(e => e.ClosedAt)
            .HasColumnName("closed_at")
            .HasColumnType("datetime");

        builder.Property(e => e.ClosedBy)
            .HasColumnName("closed_by");

        // [EF5] Тип text задаётся явно: без HasColumnType Pomelo дал бы длинный текст или строку до 255 символов.
        builder.Property(e => e.ReopenReason)
            .HasColumnName("reopen_reason")
            .HasColumnType("text");

        builder.Property(e => e.ReopenedByUserId)
            .HasColumnName("reopened_by_user_id");

        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(e => e.DepartmentId)
            .HasConstraintName("fk_period_department")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.ClosedBy)
            .HasConstraintName("fk_period_closed_by")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.ReopenedByUserId)
            .HasConstraintName("fk_period_reopened_by")
            .OnDelete(DeleteBehavior.Restrict);

        // Порядок колонок — как в контракте ([D34]): (year_num, month_num, department_id).
        builder.HasIndex(e => new { e.Year, e.Month, e.DepartmentId })
            .HasDatabaseName("uq_accounting_periods_dept_month")
            .IsUnique();

        // department_id не покрывается левым столбцом этого UNIQUE → отдельный индекс под FK.
        builder.HasIndex(e => e.DepartmentId).HasDatabaseName("ix_accounting_periods_department_id");
        builder.HasIndex(e => e.ClosedBy).HasDatabaseName("ix_accounting_periods_closed_by");
        builder.HasIndex(e => e.ReopenedByUserId).HasDatabaseName("ix_accounting_periods_reopened_by_user_id");

        builder.Property<long>(ApplicationDbContext.RowVersionColumnName)
            .HasColumnName(ApplicationDbContext.RowVersionColumnName)
            .HasColumnType("bigint")
            .HasDefaultValue(0L)
            .IsConcurrencyToken();
    }
}
