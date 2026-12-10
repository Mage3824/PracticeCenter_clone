namespace WorkTime.Application.Dto;
/// <summary>
/// Дневная сводка одного завершённого рабочего дня: интервал, список перерывов и итог (BR14).
/// </summary>
/// <returns></returns>
public class DailyReport
{
    /// <summary>
    /// Время начала смены.
    /// </summary>
    /// <returns>Время начала смены в течение календарного дня.</returns>
    public TimeSpan StartTime { get; set; }

    /// <summary>
    /// Время окончания смены; null для неполного дня, который не даёт отчёт (BR15).
    /// </summary>
    /// <returns>Время окончания смены; null для неполного дня (BR15).</returns>
    public TimeSpan? EndTime { get; set; }

    /// <summary>
    /// Перерывы дня в порядке начала, перечислены даже когда не засчитаны (BR8).
    /// </summary>
    /// <returns>Список перерывов дня в порядке их начала.</returns>
    public List<ReportBreak> Breaks { get; set; } = new();

    /// <summary>
    /// Отработанное время: интервал дня минус засчитанные перерывы (BR4, BR11).
    /// </summary>
    /// <returns>Итог отработанного времени дня.</returns>
    public TimeSpan TotalHours { get; set; }
}
