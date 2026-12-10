using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace WorkTime.Infrastructure.Persistence.DesignTime;

/// <summary>
/// Фабрика контекста для времени проектирования: <c>dotnet ef</c> генерирует миграции
/// и SQL-скрипты без Program.cs и без реального подключения к серверу.
/// </summary>
/// <remarks>
/// Провайдер по умолчанию — MySQL 8.0.36 (физический контракт database/schema.sql).
/// Переменная <see cref="ProviderVariable"/> = <c>Sqlite</c> переключает на SQLite:
/// это только инструментальная проверка портативности маппинга, продакшен так не настраивается.
/// </remarks>
public sealed class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    /// <summary>Имя переменной окружения со строкой соединения (по умолчанию — локальный MySQL без подключения).</summary>
    private const string ConnectionStringVariable = "WORKTIME_DESIGN_TIME_CONNECTION";

    /// <summary>Имя переменной окружения, переключающей провайдер на SQLite (только для инструментов).</summary>
    private const string ProviderVariable = "WORKTIME_DESIGN_TIME_PROVIDER";

    /// <summary>Заглушка строки соединения: сервер в этой среде не запущен, генерации SQL-скриптов он не нужен.</summary>
    private const string DefaultConnectionString =
    "server=127.0.0.1;port=3306;user=root;password=root;database=worktime";
    /// <summary>Создаёт контекст БД для генерации миграций и SQL-скриптов.</summary>
    /// <param name="args">Аргументы командной строки процесса или инструментов.</param>
    /// <returns>Контекст с параметрами: MySQL по умолчанию, SQLite — по переменной окружения.</returns>
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionStringVariable)
            ?? DefaultConnectionString;

        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();

        if (string.Equals(Environment.GetEnvironmentVariable(ProviderVariable), "Sqlite", StringComparison.OrdinalIgnoreCase))
        {
            optionsBuilder.UseSqlite(connectionString);
        }
        else
        {
            optionsBuilder.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 36)));
        }

        return new ApplicationDbContext(optionsBuilder.Options);
    }
}
