using WorkTime.Application.Services;

namespace WorkTime.Api.Background;

/// <summary>
/// Фоновая служба ретенции журнала событий (BR29): каждые <c>WorkTime:Retention:IntervalMinutes</c>
/// удаляет записи журнала старше <c>WorkTime:Retention:AuditDays</c>.
/// </summary>
/// <remarks>
/// Служба живёт в корневой области хоста, поэтому на каждый тик создаёт собственную область:
/// <see cref="AuditLogService"/> и его DbContext привязаны к этой области. Ошибка тика не
/// останавливает цикл: ретенция чистит журнал по возрасту и не должна ломать приложение.
/// </remarks>
public sealed class AuditRetentionService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AuditRetentionService> _logger;
    private readonly int _retentionDays;
    private readonly TimeSpan _interval;

    /// <summary>
    /// Создаёт службу ретенции: срок хранения и интервал читаются из секции WorkTime:Retention.
    /// </summary>
    /// <param name="scopeFactory">Фабрика областей: на каждый тик создаёт отдельную область сервисов.</param>
    /// <param name="configuration">Конфигурация приложения (секция WorkTime:Retention).</param>
    /// <param name="logger">Журнал служб приложения: итоги тика и его ошибки.</param>
    /// <returns></returns>
    public AuditRetentionService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<AuditRetentionService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _retentionDays = configuration.GetValue("WorkTime:Retention:AuditDays", 365);

        var intervalMinutes = configuration.GetValue("WorkTime:Retention:IntervalMinutes", 60);
        _interval = TimeSpan.FromMinutes(intervalMinutes <= 0 ? 60 : intervalMinutes);
    }

    /// <summary>
    /// Крутит тики ретенции до остановки хоста.
    /// </summary>
    /// <param name="stoppingToken">Останавливает службу вместе с хостом.</param>
    /// <returns></returns>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_interval);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var auditLogs = scope.ServiceProvider.GetRequiredService<AuditLogService>();
                var removed = await auditLogs.PurgeExpiredAsync(_retentionDays, stoppingToken);

                _logger.LogInformation(
                    "Ретенция журнала (BR29): удалено {Removed} записей старше {RetentionDays} дней.",
                    removed,
                    _retentionDays);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Ретенция журнала (BR29): тик не выполнен, цикл продолжается.");
            }
        }
    }
}
