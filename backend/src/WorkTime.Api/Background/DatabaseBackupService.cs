using Microsoft.Extensions.Options;
using WorkTime.Api.Configuration;
using WorkTime.Application.Common;

namespace WorkTime.Api.Background;

/// <summary>
/// Фоновая служба BR33: в <c>WorkTime:Backup:ScheduleTime</c> дампит базу в каталог копий и
/// удаляет копии старше <c>WorkTime:Backup:RetentionDays</c>; расписание проверяется каждые
/// <c>WorkTime:Backup:CheckIntervalMinutes</c>.
/// </summary>
/// <remarks>
/// Расписание локальное (<see cref="TimeProvider.GetUtcNow"/>.<c>LocalDateTime</c> сервера), а
/// данные в базе пишутся в UTC — это разные оси, и сверка дня идёт по локальному календарю.
/// На каждый тик служба создаёт собственный скоуп: <see cref="IDatabaseBackup"/> держит
/// <c>ApplicationDbContext</c> в скоупе запроса. Ошибка тика логируется и не останавливает
/// цикл; отметка дня ставится до дампа, поэтому провалившийся день не повторяется каждый тик
/// (следующая попытка — на следующем календарном дне). В окружении Testing служба не регистрируется.
/// </remarks>
public sealed class DatabaseBackupService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DatabaseBackupService> _logger;
    private readonly TimeProvider _time;
    private readonly BackupSettings _settings;
    private readonly TimeSpan _interval;
    private readonly DirectoryInfo _directory;
    private DateTime? _lastRunDate;

    /// <summary>Создаёт службу бэкапа: расписание, срок хранения и каталог читаются из WorkTime:Backup.</summary>
    /// <param name="scopeFactory">Фабрика скоупов: сервисы в скоупе запроса на каждый тик.</param>
    /// <param name="options">Настройки секции WorkTime:Backup.</param>
    /// <param name="time">Серверное время: локальный день и время для сверки расписания.</param>
    /// <param name="environment">Окружение приложения: корневой каталог для относительного пути копий.</param>
    /// <param name="logger">Журнал служб приложения: итоги тика и его ошибки.</param>
    /// <returns></returns>
    public DatabaseBackupService(
        IServiceScopeFactory scopeFactory,
        IOptions<BackupSettings> options,
        TimeProvider time,
        IHostEnvironment environment,
        ILogger<DatabaseBackupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _time = time;
        _settings = options.Value;
        _interval = TimeSpan.FromMinutes(_settings.CheckIntervalMinutes);
        _directory = _settings.ResolveBackupDirectory(environment);
    }

    /// <summary>
    /// Один тик бэкапа: дамп базы (если провайдер поддерживает) и чистка старых копий (BR33).
    /// </summary>
    /// <param name="cancellationToken">Отменяет тик.</param>
    /// <returns>
    /// Путь созданной копии; <c>null</c> — тик не состоялся (не настало расписание или день уже
    /// запускался) либо провайдер не поддерживает дамп (SQLite).
    /// </returns>
    /// <remarks>
    /// Публичный метод: один тик вызывается тестами без таймера хоста. Ошибки провайдера
    /// передаются выше — их логирует вызывающий (<see cref="ExecuteAsync"/>), цикл продолжается.
    /// </remarks>
    public async Task<string?> RunOnceAsync(CancellationToken cancellationToken)
    {
        var localNow = _time.GetUtcNow().LocalDateTime;

        if (localNow.TimeOfDay < _settings.ScheduleTimeOfDay)
        {
            return null;
        }

        if (_lastRunDate == localNow.Date)
        {
            return null;
        }

        _lastRunDate = localNow.Date;

        using var scope = _scopeFactory.CreateScope();
        var backup = scope.ServiceProvider.GetRequiredService<IDatabaseBackup>();

        var path = await backup.BackupAsync(cancellationToken);
        var removed = BackupRetention.PurgeOldCopies(_directory, _time.GetUtcNow() - TimeSpan.FromDays(_settings.RetentionDays));

        if (path is null)
        {
            _logger.LogInformation(
                "Бэкап базы (BR33): провайдер не поддерживает дамп (SQLite), копия не создана; удалено {Removed} старых копий.",
                removed);
            return null;
        }

        _logger.LogInformation(
            "Бэкап базы (BR33): копия {Path}, удалено {Removed} копий старше {RetentionDays} дней.",
            path,
            removed,
            _settings.RetentionDays);

        return path;
    }

    /// <summary>Крутит тики проверки расписания до остановки хоста.</summary>
    /// <param name="stoppingToken">Останавливает службу вместе с хостом.</param>
    /// <returns>Задача, завершающаяся после остановки хоста.</returns>
    /// <remarks>Ошибка тика только пишется в журнал: бэкап не должен ломать приложение.</remarks>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Enabled)
        {
            _logger.LogInformation("Бэкап базы (BR33): служба выключена конфигурацией WorkTime:Backup:Enabled.");
            return;
        }

        using var timer = new PeriodicTimer(_interval, _time);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Бэкап базы (BR33): тик не выполнен, цикл продолжается.");
            }
        }
    }
}
