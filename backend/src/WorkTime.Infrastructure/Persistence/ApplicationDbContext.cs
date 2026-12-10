using Microsoft.EntityFrameworkCore;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence;

/// <summary>
/// Контекст EF Core: единственная точка доступа к таблицам физического контракта БД
/// (database/schema.sql, версия v2 — MySQL 8.0, имена в нижнем регистре через подчёркивание, ключи CHAR(36)).
/// </summary>
/// <remarks>
/// Правила маппинга лежат в Configurations\&lt;Entity&gt;Configuration.cs (по одному на сущность),
/// здесь — только DbSet-ы и инкремент row_version. Таблица system_notifications контракта
/// намеренно не маппится: сущности C# для неё нет (этап N), см. [EF12] в конце schema.sql.
/// </remarks>
public class ApplicationDbContext : DbContext
{
    /// <summary>
    /// Имя скрытой колонки оптимистичной версионности строки (row_version BIGINT NOT NULL DEFAULT 0).
    /// Инкремент выполняет приложение ([D33], [EF9]), а не база: триггеры MySQL не портируются, SQLite их не имеет.
    /// </summary>
    internal const string RowVersionColumnName = "row_version";

    /// <summary>Создаёт контекст по переданным опциям; провайдер выбирает вызывающая сторона.</summary>
    /// <param name="options">Опции DbContext с провайдером базы данных.</param>
    /// <returns></returns>
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    /// <summary>Отделы — таблица departments.</summary>
    /// <returns>Строки таблицы departments: запросы и изменения подразделений в этой сессии контекста.</returns>
    public DbSet<Department> Departments => Set<Department>();

    /// <summary>Сотрудники — таблица users.</summary>
    /// <returns>Строки таблицы users: учётные записи сотрудников, руководителей и администраторов.</returns>
    public DbSet<User> Users => Set<User>();

    /// <summary>Расчётные периоды отдела — таблица accounting_periods.</summary>
    /// <returns>Строки таблицы accounting_periods: закрытия расчётных периодов по отделам.</returns>
    public DbSet<PeriodClosure> AccountingPeriods => Set<PeriodClosure>();

    /// <summary>Не рабочие дни сотрудников — таблица absences.</summary>
    /// <returns>Строки таблицы absences: статусы «отсутствует» на календарные дни.</returns>
    public DbSet<Absence> Absences => Set<Absence>();

    /// <summary>Рабочие смены — таблица work_shifts.</summary>
    /// <returns>Строки таблицы work_shifts: открытые и закрытые смены сотрудников.</returns>
    public DbSet<WorkDay> WorkDays => Set<WorkDay>();

    /// <summary>Перерывы внутри смены — таблица shift_breaks.</summary>
    /// <returns>Строки таблицы shift_breaks: перерывы внутри одной смены.</returns>
    public DbSet<Break> Breaks => Set<Break>();

    /// <summary>Текстовые отчёты закрытых дней — таблица reports.</summary>
    /// <returns>Строки таблицы reports: текстовые отчёты закрытых рабочих дней.</returns>
    public DbSet<Report> Reports => Set<Report>();

    /// <summary>Комментарии менеджера к отчётам — таблица comments.</summary>
    /// <returns>Строки таблицы comments: комментарии руководителя к отчётам за дни.</returns>
    public DbSet<Comment> Comments => Set<Comment>();

    /// <summary>Журнал аудита — таблица audit_logs.</summary>
    /// <returns>Строки таблицы audit_logs: история действий над сущностями.</returns>
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    /// <inheritdoc />
    /// <param name="modelBuilder">Построитель модели: конфигурации сущностей применяются из сборки этого слоя.</param>
    /// <returns></returns>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        // ENUM(...) понятен только MySQL: на SQLite он ломает даже имя колонки.
        // Значения пишутся строками через HasConversion<string>(), поэтому на SQLite даём TEXT.
        if (Database.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true)
        {
            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var property in entityType.GetProperties())
                {
                    if (property.GetColumnType()?.StartsWith("ENUM(", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        property.SetColumnType("text");
                    }
                }
            }
        }

        base.OnModelCreating(modelBuilder);
    }

    /// <summary>Сохраняет изменения в базу, предварительно подняв row_version у изменённых сущностей.</summary>
    /// <param name="acceptAllChangesOnSuccess">Применить все изменения до сохранения.</param>
    /// <returns>Число записей, изменённых в базе данных.</returns>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        IncrementRowVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <summary>Асинхронно сохраняет изменения в базу, предварительно подняв row_version у изменённых сущностей.</summary>
    /// <param name="acceptAllChangesOnSuccess">Применить все изменения до сохранения.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Число записей, изменённых в базе данных.</returns>
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        IncrementRowVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    // Поднимает row_version на 1 у каждой изменённой сущности с этой колонкой (оптимистичная блокировка).
    // Идемпотентен: повторный вызов даёт то же значение, двойной обход SaveChanges и SaveChangesAsync безвреден.
    private void IncrementRowVersions()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State != EntityState.Modified
                || entry.Metadata.FindProperty(RowVersionColumnName) is null)
            {
                continue;
            }

            var rowVersion = entry.Property(RowVersionColumnName);
            var original = rowVersion.OriginalValue as long? ?? 0L;
            rowVersion.CurrentValue = original + 1L;
        }
    }
}
