using WorkTime.Api.Background;
using WorkTime.Api.Configuration;

namespace WorkTime.Api.Extensions;

/// <summary>Регистрация фоновых служб контейнера (ретенция журнала по BR29, автозавершение смен по BR3, бэкап базы по BR33).</summary>
public static class BackgroundExtensions
{
    /// <summary>
    /// Регистрирует фоновые службы, кроме окружения Testing.
    /// </summary>
    /// <param name="services">Контейнер описаний сервисов.</param>
    /// <param name="environment">Окружение приложения.</param>
    /// <param name="configuration">Конфигурация приложения: флаг <c>WorkTime:Backup:Enabled</c>.</param>
    /// <returns>Коллекция служб: в Testing — без изменений.</returns>
    /// <remarks>
    /// В Testing фоновые службы не регистрируются — так же, как ограничение частоты запросов в
    /// AppExtensions: таймер чистил бы журнал, закрывал смены и писал SQL-дампы вне области
    /// запроса и мешал интеграционным тестам (ApiHarness).
    /// <para>
    /// Настройки автозавершения и бэкапа привязываются через <c>BindConfiguration</c>: секции
    /// <c>WorkTime:AutoFinish</c> и <c>WorkTime:Backup</c> читаются из конфигурации хоста.
    /// Бэкап регистрируется только при <c>WorkTime:Backup:Enabled = true</c> — флаги автозавершения
    /// служба проверяет сама, выключенная служба не крутит тики, но остаётся зарегистрированной.
    /// </para>
    /// </remarks>
    public static IServiceCollection AddWorkTimeBackgroundServices(
        this IServiceCollection services,
        IWebHostEnvironment environment,
        IConfiguration configuration)
    {
        if (environment.IsEnvironment("Testing"))
        {
            return services;
        }

        services.AddOptions<AutoFinishSettings>()
            .BindConfiguration(AutoFinishSettings.SectionName);

        services.AddOptions<BackupSettings>()
            .BindConfiguration(BackupSettings.SectionName);

        services.AddHostedService<AuditRetentionService>();
        services.AddHostedService<AutoFinishWorkDayService>();

        if (configuration.GetValue($"{BackupSettings.SectionName}:Enabled", true))
        {
            services.AddHostedService<DatabaseBackupService>();
        }

        return services;
    }
}
