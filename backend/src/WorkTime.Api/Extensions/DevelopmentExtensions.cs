// Оба шага выполняются до первого запроса и из запросной области сервисов: репозитории
// с такой областью из корневого провайдера разрешаются с ошибкой.
using WorkTime.Api.Development;
using WorkTime.Application.Interfaces;
using WorkTime.Infrastructure.Persistence;

namespace WorkTime.Api.Extensions;

/// <summary>Локальная инициализация базы: схема и демо-данные, только в Development.</summary>
public static class DevelopmentExtensions
{
    /// <summary>Создаёт схему EnsureCreatedAsync — только в Development; в Testing её создаёт ApiHarness, в Production EnsureCreated запрещён.</summary>
    /// <param name="app">Собранное приложение.</param>
    /// <returns></returns>
    public static async Task InitializeDevelopmentSchemaAsync(this WebApplication app)
    {
        // Миграций на этом этапе нет, но EF Core-модель сверена с database/schema.sql v2,
        // поэтому локальный запуск получает ровно ту же схему, что боевая.
        if (app.Environment.IsDevelopment())
        {
            using var schemaScope = app.Services.CreateScope();

            await schemaScope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>()
                .Database
                .EnsureCreatedAsync(CancellationToken.None);
        }
    }

    /// <summary>Пишет демо-сид — только в Development и только при ручном запуске, до первого запроса.</summary>
    /// <param name="app">Собранное приложение.</param>
    /// <returns></returns>
    public static async Task SeedDevelopmentDataAsync(this WebApplication app)
    {
        // Без сида первый ручной запрос не находит ни одной учётной записи; интеграционные
        // тесты сеют свои данные сами — лишний администратор ломает отказ деактивации последнего.
        if (app.Environment.IsDevelopment() && IsManualRun())
        {
            using var seedScope = app.Services.CreateScope();

            await DevDataSeeder.SeedAsync(
                seedScope.ServiceProvider.GetRequiredService<IUserRepository>(),
                seedScope.ServiceProvider.GetRequiredService<IDepartmentRepository>(),
                CancellationToken.None);
        }
    }

    // Ручной запуск приложения: главный сборник процесса — сам WorkTime.Api. Тестовый хост
    // (WebApplicationFactory) запускается из сборника тестов, поэтому dev-сид там не пишется.
    private static bool IsManualRun()
    {
        var entry = System.Reflection.Assembly.GetEntryAssembly();
        return entry != null && entry.GetName().Name == typeof(Program).Assembly.GetName().Name;
    }
}
