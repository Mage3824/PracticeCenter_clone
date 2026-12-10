using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="Department"/> на таблицу departments (schema.sql v2, строки 57-66).
/// </summary>
public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    /// <summary>
    /// Применяет настройки маппинга сущности к построителю схемы EF Core.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("departments");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.Name)
            .HasColumnName("name")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(e => e.ParentId)
            .HasColumnName("parent_id");

        // Иерархия отделов без навигации в домене. Удалить отдел, к которому привязаны
        // сотрудники или дочерние отделы, контракт запрещает → Restrict.
        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(e => e.ParentId)
            .HasConstraintName("fk_departments_parent")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.ParentId).HasDatabaseName("ix_departments_parent_id");

        // [EF8] office_location — легаси v1: свойства Department.OfficeLocation нет, EF Core
        // её не заполняет (INSERT → NULL). Объявлена теневым свойством ради паритета схемы.
        builder.Property<string>("office_location")
            .HasColumnName("office_location")
            .HasMaxLength(150);

        // [EF8] created_at — свойства Department.CreatedAt нет; значение держит DEFAULT.
        // ValueGeneratedOnAdd нужен, чтобы EF Core не посылал колонку при вставке.
        builder.Property<DateTime>("created_at")
            .HasColumnName("created_at")
            .HasColumnType("datetime")
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .ValueGeneratedOnAdd();

        // row_version у departments контрактом не предусмотрен ([D33]: только users,
        // accounting_periods, absences, work_shifts, shift_breaks, reports).
    }
}
