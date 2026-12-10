using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Расчётный период на проводе (BR23.1, BR23.2).</summary>
/// <returns></returns>
public class PeriodClosureWire
{
    /// <summary>Идентификатор периода.</summary>
    /// <returns>GUID периода.</returns>
    [JsonPropertyName("id")] public Guid Id { get; set; }
    /// <summary>Подразделение, для которого настроен период.</summary>
    /// <returns>GUID подразделения.</returns>
    [JsonPropertyName("departmentId")] public Guid DepartmentId { get; set; }
    /// <summary>Год расчётного периода.</summary>
    /// <returns>Год расчётного периода как целое число.</returns>
    [JsonPropertyName("year")] public int Year { get; set; }
    /// <summary>Месяц расчётного периода.</summary>
    /// <returns>Месяц расчётного периода как целое число.</returns>
    [JsonPropertyName("month")] public int Month { get; set; }
    /// <summary>Период закрыт: правки данных внутри него блокируются (BR12).</summary>
    /// <returns>true когда период закрыт; false когда он открыт.</returns>
    [JsonPropertyName("isClosed")] public bool IsClosed { get; set; }
    /// <summary>Момент закрытия; null пока период открыт.</summary>
    /// <returns>Текст момента закрытия периода; null пока период открыт.</returns>
    [JsonPropertyName("closedAt")] public string? ClosedAt { get; set; }
    /// <summary>Текст Guid администратора, закрывшего период; null пока период открыт.</summary>
    /// <returns>Текст GUID администратора, закрывшего период; null пока период открыт.</returns>
    [JsonPropertyName("closedBy")] public string? ClosedBy { get; set; }
    /// <summary>Причина вскрытия, сохранённая после экстренной корректировки (BR23.2).</summary>
    /// <returns>Текст причины вскрытия; null когда вскрытия не было.</returns>
    [JsonPropertyName("reopenReason")] public string? ReopenReason { get; set; }
    /// <summary>Текст Guid администратора, вскрышего период; null когда вскрытия не было.</summary>
    /// <returns>Текст GUID администратора, вскрышего период; null когда вскрытия не было.</returns>
    [JsonPropertyName("reopenedByUserId")] public string? ReopenedByUserId { get; set; }
}
