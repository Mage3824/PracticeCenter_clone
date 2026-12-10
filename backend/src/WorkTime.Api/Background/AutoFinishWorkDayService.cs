using Microsoft.Extensions.Options;
using WorkTime.Api.Configuration;
using WorkTime.Application.Services;

namespace WorkTime.Api.Background;

/// <summary>
/// Фоновая служба BR3: каждые <c>WorkTime:AutoFinish:IntervalMinutes</c> закрывает открытые смены
/// всех сотрудников, чья дата раньше текущего календарного дня серверного времени.
/// </summary>
/// <remarks>
/// Служба живёт в корневой области хоста, поэтому на каждый тик создаёт собственную область:
/// <see cref="WorkTimeService"/> и его DbContext — сервисы с областью жизни. Ошибка тика не останавливает цикл:
/// смена в закрытом расчётном периоде пропускается сервисом (BR23.1), а любая другая ошибка
/// тика только пишется в журнал — автозавершение не должно ломать приложение.
/// </remarks>
public sealed class AutoFinishWorkDayService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AutoFinishWorkDayService> _logger;
    private readonly TimeProvider _time;
    private readonly AutoFinishSettings _settings;
    private readonly TimeSpan _interval;

    /// <summary>
    /// Создаёт службу автозавершения: флаги и интервал читаются из секции WorkTime:AutoFinish.
    /// </summary>
    /// <param name="scopeFactory">Фабрика областей: на каждый тик создаёт отдельную область сервисов.</param>
    /// <param name="options">Настройки секции WorkTime:AutoFinish.</param>
    /// <param name="time">Серверное время: из него берётся текущий календарный день (BR3).</param>
    /// <param name="logger">Журнал служб приложения: итоги тика и его ошибки.</param>
    /// <returns></returns>
    public AutoFinishWorkDayService(
        IServiceScopeFactory scopeFactory,
        IOptions<AutoFinishSettings> options,
        TimeProvider time,
        ILogger<AutoFinishWorkDayService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _time = time;
        _settings = options.Value;
        _interval = TimeSpan.FromMinutes(_settings.IntervalMinutes);
    }

    /// <summary>
    /// Один тик автозавершения: закрывает открытые смены старше текущего календарного дня (BR3).
    /// </summary>
    /// <param name="cancellationToken">Отменяет тик.</param>
    /// <returns>Число закрытых смен; null, если тик не состоялся (ошибка уже записана в лог).</returns>
    /// <remarks>
    /// Публичный метод: один тик вызывается тестами без таймера хоста. Ошибка выборки или
    /// сохранения не роняет вызывающего — она пишется в лог и тик отдаёт null, чтобы вызывающий
    /// не считал провалившийся тик успешным; отмена хоста
    /// (<see cref="OperationCanceledException"/>) остаётся ошибкой вызова и передаётся выше.
    /// </remarks>
    public async Task<int?> RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var workTime = scope.ServiceProvider.GetRequiredService<WorkTimeService>();

            return await workTime.AutoFinishOpenDaysAsync(_time.GetUtcNow().UtcDateTime, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Автозавершение смен (BR3): тик не выполнен.");
            return null;
        }
    }

    /// <summary>
    /// Крутит тики автозавершения до остановки хоста.
    /// </summary>
    /// <param name="stoppingToken">Останавливает службу вместе с хостом.</param>
    /// <returns></returns>
    /// <remarks>Выключенная конфигурацией служба (<c>WorkTime:AutoFinish:Enabled = false</c>) не крутит тики.</remarks>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled)
        {
            _logger.LogInformation("Автозавершение смен (BR3): служба выключена конфигурацией WorkTime:AutoFinish:Enabled.");
            return;
        }

        // Таймер крутится на том же TimeProvider, что и граница дня: подмена времени в тестах
        // действует и на интервал, и на дату.
        using var timer = new PeriodicTimer(_interval, _time);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var closed = await RunOnceAsync(stoppingToken);

                if (closed.HasValue)
                {
                    _logger.LogInformation(
                        "Автозавершение смен (BR3): закрыто {Closed} открытых смен старше текущего календарного дня.",
                        closed.Value);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Автозавершение смен (BR3): тик не выполнен, цикл продолжается.");
            }
        }
    }
}
