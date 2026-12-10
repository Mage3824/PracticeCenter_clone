using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Дневный свод закрытого дня: границы смены, перерывы и итог.</summary>
/// <returns></returns>
public class DailyReportWire
{
    /// <summary>Время открытия смены.</summary>
    /// <returns>Текст времени суток «HH:mm» в 24-часовой форме.</returns>
    [JsonPropertyName("startTime")] public string StartTime { get; set; } = string.Empty;

    /// <summary>Время закрытия смены; null когда день ещё открыт.</summary>
    /// <returns>Текст времени суток «HH:mm»; null означает «день ещё открыт».</returns>
    [JsonPropertyName("endTime")] public string? EndTime { get; set; }

    /// <summary>Перерывы внутри дня; пустой список когда перерывов нет.</summary>
    /// <returns>Список перерывов дневного свода; пустой список когда перерывов нет.</returns>
    [JsonPropertyName("breaks")] public List<ReportBreakWire> Breaks { get; set; } = new();

    /// <summary>Итог дня в целых минутах.</summary>
    /// <returns>Целое число минут работы за день.</returns>
    [JsonPropertyName("totalMinutes")] public long TotalMinutes { get; set; } = 0;
}
