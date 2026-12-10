using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="User"/> на таблицу users (schema.sql v2, строки 72-102).
/// </summary>
public class UserConfiguration : IEntityTypeConfiguration<User>
{
    /// <summary>
    /// Настраивает схему сущности <see cref="User"/>: колонки, индексы и внешние ключи таблицы users.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.DepartmentId)
            .HasColumnName("department_id")
            .IsRequired();

        builder.Property(e => e.Login)
            .HasColumnName("login")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.PasswordHash)
            .HasColumnName("password_hash")
            .HasMaxLength(255)
            .IsRequired();

        // [D10] full_name — единое заполняемое поле вместо разбора фамилии, имени и отчества.
        builder.Property(e => e.FullName)
            .HasColumnName("full_name")
            .HasMaxLength(300)
            .IsRequired();

        // [EF6] ENUM под точные имена членов UserRole; конвертеров имён нет.
        builder.Property(e => e.Role)
            .HasColumnName("role")
            .HasConversion<string>()
            .HasColumnType("ENUM('Admin','Manager','Employee')")
            .IsRequired();

        builder.Property(e => e.IsActive)
            .HasColumnName("is_active")
            .IsRequired();

        builder.Property(e => e.FailedLoginAttempts)
            .HasColumnName("failed_login_attempts")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(e => e.LockedUntil)
            .HasColumnName("locked_until")
            .HasColumnType("datetime");

        builder.Property(e => e.Locked)
            .HasColumnName("locked")
            .HasDefaultValue(false)
            .IsRequired();

        // BR35: момент последней неудачной попытки — граница «за сутки» для счётчика попыток.
        builder.Property(e => e.LastFailedLoginAt)
            .HasColumnName("last_failed_at")
            .HasColumnType("datetime");

        // Удаление сотрудника с историей (смены, отсутствия, журнал) контракт запрещает.
        builder.HasOne<Department>()
            .WithMany()
            .HasForeignKey(e => e.DepartmentId)
            .HasConstraintName("fk_users_department")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.DepartmentId).HasDatabaseName("ix_users_department_id");

        builder.HasIndex(e => e.Login)
            .HasDatabaseName("uq_users_login")
            .IsUnique();

        // [EF8] email: свойства User.Email нет ([D38] — колонка NULL, иначе вставка падала).
        // Несколько NULL в UNIQUE MySQL допускает, поэтому uq_users_email сохраняем.
        builder.Property<string>("email")
            .HasColumnName("email")
            .HasMaxLength(150);

        builder.HasIndex("email")
            .HasDatabaseName("uq_users_email")
            .IsUnique();

        // [EF8] first_name/last_name/middle_name — легаси v1 ([D11]), EF Core их не заполняет.
        builder.Property<string>("first_name")
            .HasColumnName("first_name")
            .HasMaxLength(100);

        builder.Property<string>("last_name")
            .HasColumnName("last_name")
            .HasMaxLength(100);

        builder.Property<string>("middle_name")
            .HasColumnName("middle_name")
            .HasMaxLength(100);

        // [EF8] created_at/updated_at — свойств User.CreatedAt/UpdatedAt нет, EF Core ими не управляет.
        // MySQL-специфичный ON UPDATE CURRENT_TIMESTAMP в EF Core не выражается (см. отчёт).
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
