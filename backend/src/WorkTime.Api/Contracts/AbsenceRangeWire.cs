// Проводная форма GET /api/absences?from=&to= (аудит 3.4): отдельная от AbsenceWire; имя сотрудника
// берётся из учётной записи (User.FullName, BR16), поэтому запрос к учётным записям остаётся пакетным.
using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Строка отсутствий сотрудника в диапазоне дат на проводе — без идентификатора записи и без автора статуса (аудит 3.4).</summary>
/// <returns></returns>
public class AbsenceRangeWire
{
    /// <summary>Идентификатор сотрудника, которому поставлен статус отсутствия.</summary>
    /// <returns>GUID сотрудника из строки диапазона.</returns>
    [JsonPropertyName("employeeId")] public Guid EmployeeId { get; set; }

    /// <summary>Отображаемое имя сотрудника (BR16).</summary>
    /// <returns>Текст имени из учётной записи; по умолчанию пустая строка.</returns>
    [JsonPropertyName("employeeName")] public string EmployeeName { get; set; } = string.Empty;

    /// <summary>Календарная дата статуса в форме «YYYY-MM-DD».</summary>
    /// <returns>Текст даты из строки диапазона; по умолчанию пустая строка.</returns>
    [JsonPropertyName("date")] public string Date { get; set; } = string.Empty;

    /// <summary>Токен причины ровно как в перечислении AbsenceReason: Sick, Leave, DayOff, Absence.</summary>
    /// <returns>Текст токена причины; по умолчанию пустая строка.</returns>
    [JsonPropertyName("reason")] public string Reason { get; set; } = string.Empty;
}
