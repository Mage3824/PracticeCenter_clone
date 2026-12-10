using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

// Ответ эндпоинта GET /api/work-days/{employeeId}/can-start.
/// <summary>Ответ состояния кнопки «Начать работу»: BR27 как флаг, а не как ошибка.</summary>
/// <returns></returns>
public class CanStartWorkDayWire
{
    /// <summary>Смену открыть можно; false — день помечен отсутствием (BR27).</summary>
    /// <returns>true когда смену открыть можно; false когда день помечен отсутствием; по умолчанию false.</returns>
    [JsonPropertyName("canStart")] public bool CanStart { get; set; }
}
