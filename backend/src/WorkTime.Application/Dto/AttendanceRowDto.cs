namespace WorkTime.Application.Dto;
/// <summary>
/// Строка сводки посещаемости в формате, совместимом с ответами API; без чувствительных данных пользователя.
/// </summary>
/// <returns></returns>
public sealed class AttendanceRowDto
{
    /// <summary>
    /// Идентификатор сотрудника.
    /// </summary>
    /// <returns>GUID сотрудника.</returns>
    public Guid EmployeeId { get; set; }
    /// <summary>
    /// Отображаемое имя сотрудника.
    /// </summary>
    /// <returns>Отображаемое имя сотрудника.</returns>
    public string EmployeeName { get; set; } = "";
    /// <summary>
    /// Идентификатор подразделения сотрудника.
    /// </summary>
    /// <returns>GUID подразделения сотрудника.</returns>
    public Guid DepartmentId { get; set; }
    /// <summary>
    /// Роль сотрудника как токен UserRole.
    /// </summary>
    /// <returns>Токен роли сотрудника из UserRole.</returns>
    public string Role { get; set; } = "";
    /// <summary>
    /// Календарная дата строки в форме «ГГГГ-ММ-ДД».
    /// </summary>
    /// <returns>Календарная дата строки в форме «ГГГГ-ММ-ДД».</returns>
    public string Date { get; set; } = "";
    /// <summary>
    /// Идентификатор рабочего дня; null, когда смены нет.
    /// </summary>
    /// <returns>GUID рабочего дня или null, когда смены нет.</returns>
    public Guid? WorkDayId { get; set; }
    /// <summary>
    /// Начало смены «ЧЧ:ММ»; null, когда смены нет.
    /// </summary>
    /// <returns>Время начала смены «ЧЧ:ММ» или null, когда смены нет.</returns>
    public string? StartTime { get; set; }
    /// <summary>
    /// Конец смены «ЧЧ:ММ»; null для открытой смены.
    /// </summary>
    /// <returns>Время конца смены «ЧЧ:ММ» или null для открытой смены.</returns>
    public string? EndTime { get; set; }
    /// <summary>
    /// Статус дня: смена, отсутствие или невыход.
    /// </summary>
    /// <returns>Токен статуса дня.</returns>
    public string Status { get; set; } = "notStarted";
    /// <summary>
    /// Токен причины отсутствия; null, когда статуса нет.
    /// </summary>
    /// <returns>Токен причины отсутствия или null, когда статуса нет.</returns>
    public string? AbsenceReason { get; set; }
    /// <summary>
    /// Число перерывов смены.
    /// </summary>
    /// <returns>Число перерывов смены.</returns>
    public int BreakCount { get; set; }
    /// <summary>
    /// Суммарные минуты перерывов смены.
    /// </summary>
    /// <returns>Суммарные минуты перерывов смены.</returns>
    public int BreakMinutes { get; set; }
    /// <summary>
    /// Отработанные минуты смены.
    /// </summary>
    /// <returns>Отработанные минуты смены.</returns>
    public int WorkedMinutes { get; set; }
    /// <summary>
    /// Признак превышения лимита перерывов (BR19).
    /// </summary>
    /// <returns>true, когда лимит перерывов превышен (BR19).</returns>
    public bool BreakLimitExceeded { get; set; }
}
