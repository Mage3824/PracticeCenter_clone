using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

using WorkTime.Api.Contracts.Validators;

namespace WorkTime.Api.Contracts;

/// <summary>Тело открытия рабочего дня.</summary>
/// <returns></returns>
public class StartWorkDayRequest
{
    /// <summary>Календарная дата дня.</summary>
    /// <returns>Текст даты в форме «YYYY-MM-DD».</returns>
    [Required(ErrorMessage = "Дата обязательна.")]
    [RegularExpression(RequestPatterns.DatePattern, ErrorMessage = RequestPatterns.DateErrorMessage)]
    [JsonPropertyName("date")] public string? Date { get; set; }

    /// <summary>Время открытия смены.</summary>
    /// <returns>Текст времени суток «HH:mm» в 24-часовой форме.</returns>
    [Required(ErrorMessage = "Время начала обязательно.")]
    [RegularExpression(RequestPatterns.TimeOfDayPattern, ErrorMessage = RequestPatterns.TimeOfDayErrorMessage)]
    [JsonPropertyName("startTime")] public string? StartTime { get; set; }
}
