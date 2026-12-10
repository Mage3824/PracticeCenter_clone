namespace WorkTime.Application.Dto;
/// <summary>
/// Одна строка перерыва дневного отчёта (BR14).
/// </summary>
/// <returns></returns>
public class ReportBreak
{
    /// <summary>
    /// Время начала перерыва.
    /// </summary>
    /// <returns>Начало перерыва внутри рабочих суток.</returns>
    public TimeSpan StartTime { get; set; }

    /// <summary>
    /// Время окончания перерыва; null, пока он остался открытым.
    /// </summary>
    /// <returns>Окончание перерыва или null для незакрытого перерыва.</returns>
    public TimeSpan? EndTime { get; set; }
}
