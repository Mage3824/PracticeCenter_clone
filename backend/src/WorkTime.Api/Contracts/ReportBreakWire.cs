using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Перерыв внутри дневного свода.</summary>
public class ReportBreakWire
{
    /// <summary>Время начала перерыва.</summary>
    /// <returns>Строка времени начала перерыва.</returns>
    [JsonPropertyName("startTime")] public string StartTime { get; set; } = string.Empty;

    /// <summary>Время закрытия перерыва; null когда перерыв ещё открыт.</summary>
    /// <returns>Строка времени закрытия перерыва либо null для ещё открытого перерыва.</returns>
    [JsonPropertyName("endTime")] public string? EndTime { get; set; }
}
