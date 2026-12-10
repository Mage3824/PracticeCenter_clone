// Конвейер обработки запросов WorkTime собран в одном методе: перестановка здесь — единственное
// место, где меняется поведение (перенесён из Program.cs, аудит 7).
using WorkTime.Api.Middleware;

namespace WorkTime.Api.Extensions;

/// <summary>Конвейер обработки запросов собранного приложения и фиксированный порядок его этапов.</summary>
public static class AppExtensions
{
    /// <summary>
    /// Собирает конвейер в фиксированном порядке: ошибки, логирование, Swagger, лимит частоты
    /// запросов (кроме Testing), аутентификация, простоя BR32, авторизация, разрешение вызывающего, контроллеры.
    /// </summary>
    /// <param name="app">Собранное приложение.</param>
    /// <returns>То же приложение с добавленными этапами конвейера.</returns>
    public static WebApplication UseWorkTimePipeline(this WebApplication app)
    {
        // Оборачивает весь конвейер: всё, что бросают контроллер или сервис, становится ProblemDetails.
        app.UseExceptionHandler();
        app.UseMiddleware<RequestLoggingMiddleware>();

        app.UseSwagger();
        app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "WorkTime API V1"));

        // Аудит 2.2: лимит частоты запросов до аутентификации и авторизации — отвергнутый запрос не
        // тратит проверку токена и ролей; в Testing отключён (иначе тесты получают 429 вместо ответа).
        if (!app.Environment.IsEnvironment("Testing"))
        {
            app.UseRateLimiter();
        }

        app.UseAuthentication();

        // Токен ещё валиден, но владелец мог простаивать 8 часов — BR32 его отвергает.
        app.UseMiddleware<UserActivityTimeoutMiddleware>();

        app.UseAuthorization();

        // Разрешение вызывающего: одно чтение строки users на запрос после авторизации и до
        // контроллеров. Роль берётся из строки БД, поэтому правка роли действует сразу.
        app.UseMiddleware<ActorResolutionMiddleware>();

        app.MapControllers();

        return app;
    }
}
