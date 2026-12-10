using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Рабочий день на проводе: дата «YYYY-MM-DD», время «HH:mm».</summary>
/// <returns></returns>
public class WorkDayWire
{
    /// <summary>Идентификатор дня.</summary>
    /// <returns></returns>
    [JsonPropertyName("id")] public Guid Id { get; set; }

    /// <summary>Сотрудник, которому принадлежит день.</summary>
    /// <returns></returns>
    [JsonPropertyName("userId")] public Guid UserId { get; set; }

    /// <summary>Календарная дата дня; границы рабочего дня определяет сервер.</summary>
    /// <returns></returns>
    [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;

    /// <summary>Время открытия смены.</summary>
    /// <returns></returns>
    [JsonPropertyName("startTime")] public string StartTime { get; set; } = string.Empty;

    /// <summary>Время закрытия смены; null когда день ещё открыт (BR2).</summary>
    /// <returns></returns>
    [JsonPropertyName("endTime")] public string? EndTime { get; set; }

    /// <summary>Токен статуса из WorkDayStatus: Active, Finished, AutoFinished.</summary>
    /// <returns></returns>
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;

    /// <summary>День учитывается в отчётах (BR5).</summary>
    /// <returns></returns>
    [JsonPropertyName("countedInReports")] public bool CountedInReports { get; set; } = true;

    /// <summary>Лимит перерывов превышен (BR9) — это флаг, а не ошибка.</summary>
    /// <returns></returns>
    [JsonPropertyName("isBreakLimitExceeded")] public bool IsBreakLimitExceeded { get; set; } = false;
}
