// Идентификатор записи и автор статуса не входят в ответ: руководитель и администратор
// читают календарь отсутствий, а не историю правок (BR27 — подсказка на одиночном эндпоинте).

namespace WorkTime.Application.Dto;
/// <summary>
/// Строка отсутствий сотрудника внутри диапазона дат для ответа GET /api/absences с параметрами from и to.
/// Имя сотрудника вместо идентификатора записи и автора статуса (аудит 3.4).
/// </summary>
/// <returns></returns>
public class AbsenceRangeRowDto
{
    /// <summary>Сотрудник, которому поставлен статус отсутствия.</summary>
    /// <returns>GUID сотрудника, которому поставлен статус.</returns>
    public Guid EmployeeId { get; set; }

    /// <summary>Отображаемое имя сотрудника (User.FullName — имя строки отчёта, BR16).</summary>
    /// <returns>Отображаемое имя сотрудника из User.FullName.</returns>
    public string EmployeeName { get; set; } = string.Empty;

    /// <summary>Календарная дата статуса в форме «ГГГГ-ММ-ДД».</summary>
    /// <returns>Календарная дата статуса в форме «ГГГГ-ММ-ДД».</returns>
    public string Date { get; set; } = string.Empty;

    /// <summary>Токен причины ровно как в перечислении AbsenceReason: Sick, Leave, DayOff, Absence.</summary>
    /// <returns>Токен причины из перечисления AbsenceReason.</returns>
    public string Reason { get; set; } = string.Empty;
}
