// Явная композиция: точка входа только вызывает расширения из Extensions/ в том же порядке,
// что блоки шли в исходном Main; детали — в AppExtensions.cs, ServiceCollectionExtensions.cs и BuilderExtensions.cs.
using WorkTime.Api.Extensions;

namespace WorkTime.Api;

/// <summary>Композиция HTTP-приложения WorkTime: конфигурация, контейнер зависимостей, аутентификация и политики, конвейер, контроллеры и документация API. Класс частичный: вторая часть объявлена ниже ради интеграционных тестов.</summary>
public partial class Program
{

    /// <summary>Точка входа: проверяет конфигурацию JWT, собирает приложение и запускает его; аргументы командной строки этот этап не использует.</summary>
    /// <param name="args">Аргументы командной строки процесса.</param>
    /// <returns></returns>
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var jwtSettings = builder.AddWorkTimeConfiguration();
        builder.AddWorkTimeLogging();

        builder.AddWorkTimeDatabase();
        builder.Services.AddWorkTimeRepositories();
        builder.Services.AddWorkTimeServices();

        // Фоновые службы (BR29: сохранение журнала, BR3: автозавершение, BR33: резервное копирование базы);
        // в окружении Testing не регистрируются.
        builder.Services.AddWorkTimeBackgroundServices(builder.Environment, builder.Configuration);

        builder.AddWorkTimeAuthentication(jwtSettings);
        builder.AddWorkTimeRateLimiting();
        builder.AddWorkTimeAuthorization();

        builder.AddWorkTimeProblemDetails();
        builder.AddWorkTimeActivityTracking();
        builder.AddWorkTimeControllers();
        builder.AddWorkTimeSwagger();

        var app = builder.Build();

        await app.InitializeDevelopmentSchemaAsync();
        await app.SeedDevelopmentDataAsync();

        app.UseWorkTimePipeline();

        await app.RunAsync();
    }
}

/// <summary>Вторая часть частичного класса Program: она нужна интеграционным тестам (WebApplicationFactory).</summary>
public partial class Program { }
