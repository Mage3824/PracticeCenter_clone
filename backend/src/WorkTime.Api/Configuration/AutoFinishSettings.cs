// Читаются из секции "WorkTime:AutoFinish" в appsettings.json; требования службы — в BR3.
namespace WorkTime.Api.Configuration;

/// <summary>Настройки фонового автозавершения смен (BR3): включение службы и интервал её тика.</summary>
/// <returns></returns>
public class AutoFinishSettings
{
    /// <summary>Точное имя секции конфигурации.</summary>
    /// <returns></returns>
    public const string SectionName = "WorkTime:AutoFinish";

    /// <summary>Интервал тика по умолчанию: пять минут.</summary>
    private const int DefaultIntervalMinutes = 5;

    private int _intervalMinutes = DefaultIntervalMinutes;

    /// <summary>Флаг службы: false выключает автозавершение, служба не крутит тики.</summary>
    /// <returns>Значение флага из конфигурации; по умолчанию true.</returns>
    public bool Enabled { get; set; } = true;

    /// <summary>Интервал тика в минутах; должен быть положительным.</summary>
    /// <returns>Текущий положительный интервал тика.</returns>
    /// <exception cref="ArgumentException">Значение &lt;= 0: интервал автозавершения смен должен быть положительным.</exception>
    /// <remarks>Проверка сразу на границе конфигурации: ноль или минус — ошибка конфигурации, а не дефолт.
    /// Нулевой интервал <c>PeriodicTimer</c> бросает <c>ArgumentOutOfRangeException</c> уже в своём
    /// конструкторе, поэтому контроль держится здесь.</remarks>
    public int IntervalMinutes
    {
        get => _intervalMinutes;
        set
        {
            if (value <= 0)
            {
                throw new ArgumentException("Интервал автозавершения смен должен быть положительным.", nameof(IntervalMinutes));
            }

            _intervalMinutes = value;
        }
    }
}
