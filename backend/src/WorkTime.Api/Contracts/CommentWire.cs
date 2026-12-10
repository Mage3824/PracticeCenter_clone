using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Комментарий руководителя к отчёту на проводе (BR13).</summary>
/// <returns></returns>
public class CommentWire
{
    /// <summary>Идентификатор комментария.</summary>
    /// <returns>GUID комментария.</returns>
    [JsonPropertyName("id")] public Guid Id { get; set; }
    /// <summary>Отчёт, к которому относится комментарий.</summary>
    /// <returns>GUID связанного отчёта.</returns>
    [JsonPropertyName("reportId")] public Guid ReportId { get; set; }
    /// <summary>Автор комментария — руководитель или администратор.</summary>
    /// <returns>GUID автора комментария.</returns>
    [JsonPropertyName("managerId")] public Guid ManagerId { get; set; }
    /// <summary>Текст комментария.</summary>
    /// <returns>Текст комментария; по умолчанию пустая строка.</returns>
    [JsonPropertyName("text")] public string Text { get; set; } = string.Empty;
    /// <summary>Момент создания — серверное время без суффикса часовой зоны.</summary>
    /// <returns>Текст момента создания; по умолчанию пустая строка.</returns>
    [JsonPropertyName("createdAt")] public string CreatedAt { get; set; } = string.Empty;
}
