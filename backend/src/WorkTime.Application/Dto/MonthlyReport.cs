namespace WorkTime.Application.Dto;
/// <summary>
/// Одна строка месячной таблицы: сотрудник и его часы по календарным дням (BR16).
/// </summary>
/// <returns></returns>
public class MonthlyReport
{
    /// <summary>
    /// Отображаемое имя сотрудника, к которому относится строка.
    /// </summary>
    /// <returns>Отображаемое имя сотрудника.</returns>
    public string EmployeeName { get; set; } = string.Empty;

    /// <summary>
    /// Отработанные часы по календарным дням; ключи — даты с нулевой временной частью (BR16).
    /// </summary>
    /// <returns>Словарь «дата — отработанные часы» по дням месяца.</returns>
    public Dictionary<DateTime, TimeSpan> HoursByDay { get; set; } = new();

    /// <summary>
    /// Суммарные отработанные часы месяца по засчитанным дням.
    /// </summary>
    /// <returns>Итог отработанного времени месяца.</returns>
    public TimeSpan TotalHours { get; set; }

    // Только календарные даты с нулевой временной частью (BR26).
    /// <summary>
    /// Дни со статусом отсутствия, отдельной колонкой вместо часов (BR26).
    /// </summary>
    /// <returns>Список календарных дат со статусом отсутствия.</returns>
    public List<DateTime> AbsenceDays { get; set; } = new();
}
