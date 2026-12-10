using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Тело вскрытия закрытого расчётного периода (BR23.2).</summary>
/// <returns></returns>
public class ReopenPeriodRequest
{
    /// <summary>Причина или номер акта экстренной корректировки.</summary>
    /// <returns>Текст причины вскрытия периода; null когда причина не передана.</returns>
    [Required(ErrorMessage = "Причина вскрытия периода обязательна.")]
    [JsonPropertyName("reason")] public string? Reason { get; set; }
}
