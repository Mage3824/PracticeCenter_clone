using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Тело комментария руководителя к отчёту (BR13).</summary>
/// <returns></returns>
public class CreateCommentRequest
{
    /// <summary>Отчёт, к которому относится комментарий.</summary>
    /// <returns>GUID связанного отчёта; null — значение не заполнено.</returns>
    [Required(ErrorMessage = "Идентификатор отчёта обязателен.")]
    [JsonPropertyName("reportId")] public Guid? ReportId { get; set; }

    /// <summary>Текст комментария.</summary>
    /// <returns>Текст комментария; пустой текст недопустим.</returns>
    [Required(ErrorMessage = "Текст комментария обязателен.")]
    [JsonPropertyName("text")] public string? Text { get; set; }
}
