using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using WorkTime.Api.Contracts.Validators;

namespace WorkTime.Api.Contracts;

/// <summary>Тело закрытия рабочего дня.</summary>
/// <returns></returns>
public class FinishWorkDayRequest
{
    /// <summary>Время закрытия смены.</summary>
    /// <returns>Текст времени суток «HH:mm» в 24-часовой форме.</returns>
    [Required(ErrorMessage = "Время окончания обязательно.")]
    [RegularExpression(RequestPatterns.TimeOfDayPattern, ErrorMessage = RequestPatterns.TimeOfDayErrorMessage)]
    [JsonPropertyName("endTime")] public string? EndTime { get; set; }
}
