using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Текст отчёта дня на проводе.</summary>
/// <returns></returns>
public class ReportWire
{
    /// <summary>Идентификатор отчёта.</summary>
    /// <returns>GUID отчёта.</returns>
    [JsonPropertyName("id")] public Guid Id { get; set; }

    /// <summary>День, о котором написан отчёт.</summary>
    /// <returns>GUID рабочего дня, о котором написан отчёт.</returns>
    [JsonPropertyName("workDayId")] public Guid WorkDayId { get; set; }

    /// <summary>Текст отчёта.</summary>
    /// <returns>Текст отчёта; по умолчанию пустая строка.</returns>
    [JsonPropertyName("text")] public string Text { get; set; } = string.Empty;

    /// <summary>Момент создания отчёта — серверное время без суффикса часовой зоны.</summary>
    /// <returns>Текст момента создания без суффикса часовой зоны; по умолчанию пустая строка.</returns>
    [JsonPropertyName("createdAt")] public string CreatedAt { get; set; } = string.Empty;

    /// <summary>Момент последней правки; null пока отчёт не менялся.</summary>
    /// <returns>Текст момента последней правки; null пока отчёт не менялся.</returns>
    [JsonPropertyName("updatedAt")] public string? UpdatedAt { get; set; }
}
