// Проверки JWT выполняются при композиции, до builder.Build(): FromConfiguration
// вызывается сразу, а не при первом запросе.
using WorkTime.Api.Configuration;

namespace WorkTime.Api.Extensions;

/// <summary>Настройки builder вне контейнера сервисов: конфигурация приложения и логирование.</summary>
public static class BuilderExtensions
{
    /// <summary>
    /// Читает параметры JWT из конфигурации и регистрирует их синглтоном вместе с
    /// <see cref="TimeProvider"/>; возвращает настройки, чтобы не резолвить синглтон из контейнера.
    /// </summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Настройки JWT, прочитанные из конфигурации и зарегистрированные в службах.</returns>
    public static JwtSettings AddWorkTimeConfiguration(this WebApplicationBuilder builder)
    {
        // Ключ подписи JWT — только из конфигурации (не из кода): пустой, короче 32 байт или равный
        // прежнему ключу из репозитория — приложение падает на старте в любом окружении (аудит 2.1).
        var jwtSettings = JwtSettingsFactory.FromConfiguration(builder.Configuration, builder.Environment);
        builder.Services.AddSingleton<JwtSettings>(jwtSettings);

        // TimeProvider — единственная абстракция «сейчас» для нового кода (BR29: метки журнала
        // и граница ретенции). Синглтон без состояния; тесты подменяют его своим экземпляром.
        builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);

        return jwtSettings;
    }

    /// <summary>Снимает провайдеры логирования по умолчанию и оставляет консоль с уровнями из секции Logging.</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Тот же builder с настроенным логированием вместо стандартных провайдеров.</returns>
    public static WebApplicationBuilder AddWorkTimeLogging(this WebApplicationBuilder builder)
    {
        // На Windows WebHost добавляет EventLog-провайдер: он пишет журнал Application и требует
        // прав администратора, поэтому без возвышения запуск падает с AggregateException.
        builder.Logging.ClearProviders();
        builder.Logging.AddConfiguration(builder.Configuration.GetSection("Logging"));
        builder.Logging.AddConsole();

        return builder;
    }
}
