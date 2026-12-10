using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using WorkTime.Domain.Enums;

namespace WorkTime.Api.Contracts;

/// <summary>Тело установки статуса отсутствия за день.
/// Дата и причина биндятся нативно, невалидное значение отвергается на 400.</summary>
/// <returns></returns>
public class SetAbsenceRequest
{
    /// <summary>Календарная дата, которую покрывает статус.</summary>
    /// <returns>Дата, покрытая этим статусом отсутствия; null, когда значение не задано.</returns>
    [Required(ErrorMessage = "Дата обязательна.")]
    [JsonPropertyName("date")] public DateOnly? Date { get; set; }

    /// <summary>Причина: токен ровно как в AbsenceReason (Sick, Leave, DayOff, Absence).</summary>
    /// <returns>Причина отсутствия из AbsenceReason; null, когда значение не задано.</returns>
    [Required(ErrorMessage = "Причина обязательна.")]
    [JsonPropertyName("reason")] public AbsenceReason? Reason { get; set; }
}
