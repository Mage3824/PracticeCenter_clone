using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Перерыв рабочего дня на проводе.</summary>
/// <returns></returns>
public class BreakWire
{
    /// <summary>Идентификатор перерыва.</summary>
    /// <returns>GUID перерыва.</returns>
    [JsonPropertyName("id")] public Guid Id { get; set; }

    /// <summary>День, которому принадлежит перерыв.</summary>
    /// <returns>GUID рабочего дня, которому принадлежит перерыв.</returns>
    [JsonPropertyName("workDayId")] public Guid WorkDayId { get; set; }

    /// <summary>Время начала перерыва.</summary>
    /// <returns>Текст времени суток «HH:mm» в 24-часовой форме.</returns>
    [JsonPropertyName("startTime")] public string StartTime { get; set; } = string.Empty;

    /// <summary>Время закрытия перерыва; null когда перерыв ещё открыт (BR10).</summary>
    /// <returns>Текст времени суток «HH:mm»; null означает «ещё открыто».</returns>
    [JsonPropertyName("endTime")] public string? EndTime { get; set; }

    /// <summary>Длительность перерыва в целых минутах; null когда перерыв ещё открыт.</summary>
    /// <returns>Целое число минут; null когда перерыв ещё открыт.</returns>
    [JsonPropertyName("durationMinutes")] public long? DurationMinutes { get; set; }

    /// <summary>Перерыв учитывается в отчётах; false для перерыва короче пяти минут (BR8).</summary>
    /// <returns>true когда перерыв учитывается в отчётах; по умолчанию true.</returns>
    [JsonPropertyName("countedInReports")] public bool CountedInReports { get; set; } = true;
}
