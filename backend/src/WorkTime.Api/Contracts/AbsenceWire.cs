using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Статус отсутствия за день на проводе.</summary>
/// <returns></returns>
public class AbsenceWire
{
    /// <summary>Идентификатор записи статуса.</summary>
    /// <returns>GUID записи статуса.</returns>
    [JsonPropertyName("id")] public Guid Id { get; set; }

    /// <summary>Сотрудник, которому поставлен статус.</summary>
    /// <returns>GUID сотрудника из записи статуса.</returns>
    [JsonPropertyName("userId")] public Guid UserId { get; set; }

    /// <summary>Календарная дата статуса.</summary>
    /// <returns>Текст даты в форме «YYYY-MM-DD».</returns>
    [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;

    /// <summary>Токен причины из AbsenceReason: Sick, Leave, DayOff, Absence.</summary>
    /// <returns>Текст токена причины; по умолчанию пустая строка.</returns>
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;

    /// <summary>Текст GUID того, кто поставил статус (подсказка BR27); null когда автор неизвестен.</summary>
    /// <returns>Текст GUID автора статуса; null когда автор неизвестен.</returns>
    [JsonPropertyName("createdByUserId")] public string? CreatedByUserId { get; set; }
}
