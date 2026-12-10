using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using WorkTime.Api.Contracts.Validators;

namespace WorkTime.Api.Contracts;

/// <summary>Тело начала перерыва.</summary>
/// <returns></returns>
public class StartBreakRequest
{
    /// <summary>Время начала перерыва.</summary>
    /// <returns>Текст времени суток «HH:mm» в 24-часовой форме.</returns>
    [Required(ErrorMessage = "Время начала обязательно.")]
    [RegularExpression(RequestPatterns.TimeOfDayPattern, ErrorMessage = RequestPatterns.TimeOfDayErrorMessage)]
    [JsonPropertyName("startTime")] public string? StartTime { get; set; }
}
