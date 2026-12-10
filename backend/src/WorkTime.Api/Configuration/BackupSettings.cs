// BackupSettings читаются из конфигурации (секция "WorkTime:Backup" в appsettings.json).
namespace WorkTime.Api.Configuration;

/// <summary>Настройки фонового резервного копирования базы (BR33).</summary>
public class BackupSettings
{
    /// <summary>Точное имя секции конфигурации.</summary>
    public const string SectionName = "WorkTime:Backup";

    private const int DefaultRetentionDays = 30;
    private const int DefaultCheckIntervalMinutes = 5;

    private int _retentionDays = DefaultRetentionDays;
    private int _checkIntervalMinutes = DefaultCheckIntervalMinutes;
    private string _path = "backups";
    private TimeSpan _scheduleTime = new TimeSpan(3, 0, 0);

    /// <summary>Флаг службы: false выключает бэкап, служба не регистрируется.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Каталог копий: относительный путь резолвится от корневого каталога приложения,
    /// абсолютный принимается как есть.
    /// </summary>
    /// <remarks>Пустое значение — ошибка конфигурации сразу, а не дефолт.</remarks>
    /// <exception cref="ArgumentException">Пустое или состоящее из пробелов: каталог резервных копий не задан.</exception>
    public string Path
    {
        get => _path;
        set
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Каталог резервных копий не может быть пустым.", nameof(Path));
            }

            _path = value;
        }
    }

    /// <summary>Время запуска дампа в серверных локальных часах (HH:mm); данные в базе остаются UTC.</summary>
    /// <remarks>Нечитаемое значение — ошибка конфигурации сразу, а не дефолт.</remarks>
    /// <exception cref="ArgumentException">Не читается как время или отрицательное: время расписания бэкапа некорректно.</exception>
    public string ScheduleTime
    {
        get => _scheduleTime.ToString(@"hh\:mm");
        set
        {
            if (!TimeSpan.TryParse(value, out var parsed) || parsed < TimeSpan.Zero)
            {
                throw new ArgumentException("Время расписания резервного копирования некорректно.", nameof(ScheduleTime));
            }

            _scheduleTime = parsed;
        }
    }

    /// <summary>Расписание в виде <see cref="TimeSpan"/> — «время суток» для сверки тика.</summary>
    public TimeSpan ScheduleTimeOfDay => _scheduleTime;

    /// <summary>
    /// Каталог копий как абсолютный путь: относительный <see cref="Path"/> резолвится от
    /// корневого каталога приложения (<c>ContentRootPath</c>, при пустом — <c>AppContext.BaseDirectory</c>),
    /// абсолютный принимается как есть.
    /// </summary>
    /// <param name="environment">Окружение приложения: источник корневого каталога.</param>
    /// <returns>Каталог копий (может ещё не существовать — его создаёт реализация дампа).</returns>
    /// <remarks>
    /// Страховка от выхода за корень приложения: относительный путь не должен уходить выше корня
    /// (<c>..</c> в секции конфигурации — ошибка конфигурации). Каталоги в Git не лежат, поэтому
    /// копии вне корня — только явный абсолютный путь администратора.
    /// </remarks>
    /// <exception cref="ArgumentException">Относительный путь выходит за корень приложения.</exception>
    public DirectoryInfo ResolveBackupDirectory(IHostEnvironment environment)
    {
        var contentRoot = System.IO.Path.GetFullPath(
            string.IsNullOrWhiteSpace(environment.ContentRootPath) ? AppContext.BaseDirectory : environment.ContentRootPath);
        var rootWithSeparator = contentRoot.EndsWith('/') || contentRoot.EndsWith('\\')
            ? contentRoot
            : contentRoot + System.IO.Path.DirectorySeparatorChar;

        var resolved = System.IO.Path.GetFullPath(
            System.IO.Path.IsPathRooted(_path) ? _path : System.IO.Path.Combine(contentRoot, _path));

        if (!System.IO.Path.IsPathRooted(_path) && resolved != contentRoot && !resolved.StartsWith(rootWithSeparator, StringComparison.Ordinal))
        {
            throw new ArgumentException("Каталог резервных копий не должен выходить за корень приложения.", nameof(Path));
        }

        return new DirectoryInfo(resolved);
    }

    /// <summary>Срок хранения копий в днях; должен быть положительным.</summary>
    /// <exception cref="ArgumentException">Значение &lt;= 0: срок хранения резервных копий должен быть положительным.</exception>
    public int RetentionDays
    {
        get => _retentionDays;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentException("Срок хранения резервных копий должен быть положительным.", nameof(RetentionDays));
            }

            _retentionDays = value;
        }
    }

    /// <summary>Интервал проверки расписания в минутах; должен быть положительным.</summary>
    /// <exception cref="ArgumentException">Значение &lt;= 0: интервал проверки расписания бэкапа должен быть положительным.</exception>
    public int CheckIntervalMinutes
    {
        get => _checkIntervalMinutes;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentException("Интервал проверки расписания резервного копирования должен быть положительным.", nameof(CheckIntervalMinutes));
            }

            _checkIntervalMinutes = value;
        }
    }
}
