using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Месячная строка сводки по сотруднику.</summary>
/// <returns></returns>
public class MonthlyReportWire
{
    /// <summary>Отображаемое имя сотрудника.</summary>
    /// <returns>Текст отображаемого имени сотрудника.</returns>
    [JsonPropertyName("employeeName")] public string EmployeeName { get; set; } = string.Empty;

    /// <summary>Часы по дням: ключ «YYYY-MM-DD», значение в целых минутах.</summary>
    /// <returns>Словарь «дата → минуты»; дни, которые BR15, BR26 и BR5 пропускают, в нём отсутствуют.</returns>
    [JsonPropertyName("hoursByDay")] public Dictionary<string, long> HoursByDay { get; set; } = new();

    /// <summary>Итог месяца в целых минутах.</summary>
    /// <returns>Сумма целых минут за месяц.</returns>
    [JsonPropertyName("totalMinutes")] public long TotalMinutes { get; set; } = 0;

    /// <summary>Дни, помеченные отсутствием.</summary>
    /// <returns>Список дат в форме «YYYY-MM-DD»; пустой, когда таких дней нет.</returns>
    [JsonPropertyName("absenceDays")] public List<string> AbsenceDays { get; set; } = new();
}
