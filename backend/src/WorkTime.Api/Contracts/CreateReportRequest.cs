using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Тело запроса создания текстового отчёта (BR12, BR14).</summary>
/// <returns></returns>
public class CreateReportRequest
{
    /// <summary>Текст отчёта: BR12 требует наличия поля, длину ни одно BR не задаёт.</summary>
    /// <returns>Текст отчёта; пустой текст недопустим.</returns>
    [Required(ErrorMessage = "Текст отчёта обязателен.")]
    [JsonPropertyName("text")] public string? Text { get; set; }
}
