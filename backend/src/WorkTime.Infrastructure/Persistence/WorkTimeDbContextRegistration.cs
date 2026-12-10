// Помощник живёт в WorkTime.Infrastructure, а не в Program.cs: EF Core, Pomelo (MySQL) и SQLite
// объявлены PackageReference-ами здесь, поэтому WorkTime.Api и тесты получают их транзитивно.
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace WorkTime.Infrastructure.Persistence;

/// <summary>
/// Точка подключения EF Core к персистентности WorkTime: один <see cref="ApplicationDbContext"/>
/// с провайдером, выбираемым по окружению (MySQL в боевом окружении, SQLite в локальном
/// запуске и тестах).
/// </summary>
public static class WorkTimeDbContextRegistration
{
    /// <summary>
    /// Версия MySQL, на которую настраивается Pomelo. Боевая база — MySQL 8.0; явное указание
    /// версии обязательно: Pomelo не умеет определять её из строки подключения без соединения.
    /// </summary>
    internal static readonly Version MySqlServerVersion = new(8, 0, 29);

    /// <summary>
    /// Регистрирует <see cref="ApplicationDbContext"/> как сервис с временем жизни Scoped и
    /// выбирает провайдер по окружению.
    /// </summary>
    /// <param name="services">Контейнер описаний сервисов.</param>
    /// <param name="connectionString">Строка подключения из конфигурации (<c>ConnectionStrings:DefaultConnection</c>).</param>
    /// <param name="useMySqlServer">
    /// <see langword="true"/> — Pomelo/MySQL для боевого окружения, <see langword="false"/> —
    /// SQLite для локального запуска в Development и интеграционных тестов в Testing.
    /// </param>
    /// <returns>Коллекция служб с ApplicationDbContext и репозиториями поверх него.</returns>
    /// <remarks>
    /// <c>EnableRetryOnFailure</c> намеренно НЕ включён: стратегия повторных попыток EF Core
    /// переписывает выполнение пользовательских транзакций, а <see cref="ApplicationDbContext"/> и
    /// репозитории фазы 4 работают на явных <c>Database.BeginTransactionAsync</c> (декремент
    /// BR-правил и каскад смены). На такой схеме повтор либо падает с ошибкой «вложенные
    /// стратегии повторов не поддерживаются», либо молча теряет идемпотентность повторного
    /// применения, поэтому кратковременные сбои MySQL остаются ошибкой запроса, а не
    /// прозрачным повтором.
    /// </remarks>
    /// <exception cref="System.ArgumentNullException">Не передан сборщик сервисов или конфигурация.</exception>
    /// <exception cref="System.ArgumentException">Строка подключения к базе не задана.</exception>
    public static IServiceCollection AddWorkTimePersistence(
        this IServiceCollection services,
        string connectionString,
        bool useMySqlServer)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException(
                "ConnectionStrings:DefaultConnection пуст.",
                nameof(connectionString));
        }

        services.AddDbContext<ApplicationDbContext>(options =>
            Configure(options, connectionString, useMySqlServer));

        return services;
    }

    /// <summary>
    /// Применяет провайдер БД к <c>DbContextOptionsBuilder</c>: нужен тестовому каркасу, который
    /// подменяет options на SQLite в памяти без переписывания регистрации Program.cs.
    /// </summary>
    /// <param name="options">Объект <c>DbContextOptionsBuilder</c>, к которому применяется провайдер.</param>
    /// <param name="connectionString">Строка подключения к базе данных.</param>
    /// <param name="useMySqlServer">Истина — MySQL, ложь — провайдер для разработки и тестов.</param>
    /// <returns></returns>
    public static void Configure(
        DbContextOptionsBuilder options,
        string connectionString,
        bool useMySqlServer)
    {
        if (options == null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (useMySqlServer)
        {
            options.UseMySql(connectionString, new MySqlServerVersion(MySqlServerVersion));
        }
        else
        {
            options.UseSqlite(connectionString);
        }
    }
}
