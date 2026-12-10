// Имя метода намеренно не совпадает с AddWorkTimePersistence
// (src/WorkTime.Infrastructure/Persistence/WorkTimeDbContextRegistration.cs:42), иначе расширение и исходный метод конкурируют при разрешении.
using WorkTime.Infrastructure.Persistence;

namespace WorkTime.Api.Extensions;

/// <summary>Регистрация персистентности: провайдер по окружению, проверка строки подключения, EF Core DbContext.</summary>
public static class PersistenceExtensions
{
    // Имя секции ConnectionStrings: одна строка подключения на окружение — MySQL в Production,
    // SQLite в Development и Testing; секретов в репозитории нет.
    private const string DefaultConnectionName = "DefaultConnection";

    // Явный переключатель провайдера (WorkTime:DatabaseProvider = "MySql" | "Sqlite"): позволяет
    // Development работать на реальном MySQL без правки кода; Testing не переключается.
    private const string ProviderSettingName = "WorkTime:DatabaseProvider";

    /// <summary>Проверяет строку подключения под провайдер, выбранный по окружению, и регистрирует EF Core персистентность.</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Коллекция служб с EF Core персистентностью под провайдер, выбранный по окружению.</returns>
    /// <exception cref="System.InvalidOperationException">Строка подключения к базе не настроена.</exception>
    public static IServiceCollection AddWorkTimeDatabase(this WebApplicationBuilder builder)
    {
        // Репозиторий и DbContext привязаны к области запроса: один запрос — одна единица работы с базой.
        // EnableRetryOnFailure намеренно не включён — комментарий в WorkTimeDbContextRegistration.
        var connectionString = builder.Configuration.GetConnectionString(DefaultConnectionName);

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"ConnectionStrings:{DefaultConnectionName} не настроен. "
                + "Production: укажите MySQL 8.0 (database/schema.sql). "
                + "Development: путь SQLite вида \"Data Source=worktime.dev.db\".");
        }

        // Testing всегда остаётся SQLite: ApiHarness подменяет DbContextOptions на профиль в памяти,
        // и переключатель здесь только запутал бы прогон тестов.
        var useMySqlServer = builder.Environment.IsEnvironment("Testing")
            ? false
            : ResolveMySqlServer(builder.Configuration[ProviderSettingName], builder.Environment);

        // Провайдер выбран по окружению, значит строка подключения обязана ему соответствовать:
        // иначе Development молча получит MySQL-плейсхолдер как путь SQLite, а Production — тихий переход на SQLite.
        if (!builder.Environment.IsEnvironment("Testing"))
        {
            var looksLikeSqlite =
                connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase);

            if (useMySqlServer && looksLikeSqlite)
            {
                throw new InvalidOperationException(
                    $"ConnectionStrings:{DefaultConnectionName} — строка SQLite (\"Data Source=\"), "
                    + "но это окружение требует MySQL 8.0 по database/schema.sql.");
            }

            if (!useMySqlServer && !looksLikeSqlite)
            {
                throw new InvalidOperationException(
                    $"ConnectionStrings:{DefaultConnectionName} — не строка SQLite, а это окружение "
                    + "работает на SQLite. Development ожидает appsettings.Development.json с "
                    + "\"ConnectionStrings:DefaultConnection\": \"Data Source=worktime.dev.db\".");
            }
        }

        return builder.Services.AddWorkTimePersistence(connectionString, useMySqlServer);
    }

    /// <summary>
    /// Определяет провайдер: по умолчанию по окружению (MySQL везде, кроме Development), а
    /// значение <c>WorkTime:DatabaseProvider</c> задаёт его явно.
    /// </summary>
    /// <param name="providerSetting">Значение <c>WorkTime:DatabaseProvider</c> из конфигурации.</param>
    /// <param name="environment">Окружение хоста.</param>
    /// <returns>Истина — Pomelo/MySQL, ложь — SQLite.</returns>
    /// <exception cref="System.InvalidOperationException">
    /// Переключатель задан, но равен ни «MySql», ни «Sqlite».
    /// </exception>
    private static bool ResolveMySqlServer(string? providerSetting, IWebHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(providerSetting))
        {
            return !environment.IsDevelopment();
        }

        return providerSetting.Trim().ToLowerInvariant() switch
        {
            "mysql" => true,
            "sqlite" => false,
            _ => throw new InvalidOperationException(
                $"WorkTime:DatabaseProvider = \"{providerSetting}\": "
                + "допустимы только \"MySql\" или \"Sqlite\"."),
        };
    }
}
