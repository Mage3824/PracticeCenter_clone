// BR32: UserActivityTracker — синглтон (одна запись активности на процесс), промежуточные компоненты — в скоупе запроса.
// Постановка в конвейере — в UseWorkTimePipeline; трекеру нужен скоуп вызывающего запроса.
using WorkTime.Api.Configuration;
using WorkTime.Api.Middleware;

namespace WorkTime.Api.Extensions;

/// <summary>Регистрация трекера активности (BR32) и промежуточных компонентов конвейера.</summary>
public static class ActivityTrackingExtensions
{
    /// <summary>Регистрирует синглтон UserActivityTracker и промежуточные компоненты проверки простоя и логирования запроса.</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Коллекция служб с трекером активности и его промежуточными компонентами.</returns>
    public static IServiceCollection AddWorkTimeActivityTracking(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<UserActivityTracker>(provider =>
            new UserActivityTracker(provider.GetRequiredService<JwtSettings>()));
        builder.Services.AddScoped<UserActivityTimeoutMiddleware>();
        builder.Services.AddScoped<RequestLoggingMiddleware>();

        // Разрешение вызывающего запроса (ActorContext) — тот же способ регистрации IMiddleware.
        builder.Services.AddScoped<ActorResolutionMiddleware>();

        return builder.Services;
    }
}
