using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="AuditLog"/> на таблицу audit_logs (schema.sql v2, строки 236-247).
/// Журнал только дополняется; user_id — автор записи без связи с users, чтобы журнал
/// переживал удаление учётной записи (BR29, BR30).
/// </summary>
public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    /// <summary>
    /// Настраивает маппинг сущности <see cref="AuditLog"/> на таблицу audit_logs.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("audit_logs");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.UserId)
            .HasColumnName("user_id")
            .IsRequired();

        builder.Property(e => e.EntityType)
            .HasColumnName("entity_type")
            .HasMaxLength(100)
            .IsRequired();

        // [D02] entity_id CHAR(36) — история одной сущности читается по полному Guid.
        builder.Property(e => e.EntityId)
            .HasColumnName("entity_id")
            .IsRequired();

        // [EF1]/[EF6]: Action -> action_type ENUM. Значение EmergencyAdjustment требует
        // члена AuditAction.EmergencyAdjustment (BR23.2), добавленного в Enums.cs.
        builder.Property(e => e.Action)
            .HasColumnName("action_type")
            .HasConversion<string>()
            .HasColumnType("ENUM('Create','Update','Delete','EmergencyAdjustment')")
            .IsRequired();

        // [EF5] [D29] домен пишет текстовые сводки, не JSON → TEXT NULL.
        builder.Property(e => e.OldValue)
            .HasColumnName("old_value")
            .HasColumnType("text");

        builder.Property(e => e.NewValue)
            .HasColumnName("new_value")
            .HasColumnType("text");

        // [D30] [EF10] [4b] EF пишет Timestamp сам, явно в UTC; DEFAULT CURRENT_TIMESTAMP в модели
        // не объявлен и остаётся метаданными схемы для ручных вставок вне приложения.
        builder.Property(e => e.Timestamp)
            .HasColumnName("timestamp")
            .HasColumnType("datetime")
            .IsRequired();

        // Индекс ix_audit_logs_user_id читает историю журнала по автору записи.
        builder.HasIndex(e => e.UserId).HasDatabaseName("ix_audit_logs_user_id");
    }
}
