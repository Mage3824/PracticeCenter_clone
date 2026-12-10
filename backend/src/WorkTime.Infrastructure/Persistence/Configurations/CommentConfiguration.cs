using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Configurations;

/// <summary>
/// Маппинг <see cref="Comment"/> на таблицу comments (schema.sql v2, строки 218-229).
/// </summary>
public class CommentConfiguration : IEntityTypeConfiguration<Comment>
{
    /// <summary>
    /// Настраивает маппинг сущности <see cref="Comment"/> на таблицу comments.
    /// </summary>
    /// <param name="builder">Построитель схемы сущности.</param>
    /// <returns></returns>
    public void Configure(EntityTypeBuilder<Comment> builder)
    {
        builder.ToTable("comments");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id");

        builder.Property(e => e.ReportId)
            .HasColumnName("report_id")
            .IsRequired();

        builder.Property(e => e.ManagerId)
            .HasColumnName("manager_id")
            .IsRequired();

        // [EF5] TEXT явно, иначе Pomelo обрезал бы текст до VARCHAR(255).
        builder.Property(e => e.Text)
            .HasColumnName("text")
            .HasColumnType("text")
            .IsRequired();

        // CreatedAt пишет EF Core (DateTime.UtcNow); значение по умолчанию в контракте — только в метаданных ([EF10]).
        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("datetime")
            .IsRequired();

        // [4b] Комментарии — дети отчёта: контракт (schema.sql:228) дал ON DELETE CASCADE (решение Lead).
        // Цепочка work_shifts<-reports<-comments даёт два уровня каскада; MySQL и SQLite её допускают, циклов нет.
        builder.HasOne<Report>()
            .WithMany()
            .HasForeignKey(e => e.ReportId)
            .HasConstraintName("fk_comments_report")
            .OnDelete(DeleteBehavior.Cascade);

        // Удаление менеджера с историей комментариев контракт запрещает.
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(e => e.ManagerId)
            .HasConstraintName("fk_comments_manager")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => e.ReportId).HasDatabaseName("ix_comments_report_id");
        builder.HasIndex(e => e.ManagerId).HasDatabaseName("ix_comments_manager_id");
    }
}
