using WorkTime.Domain.Enums;

namespace WorkTime.Domain.Entities;

/// <summary>
/// Нерабочий статус сотрудника на один календарный день (BR25, BR27, BR28).
/// </summary>
public class Absence
{
    /// <summary>Идентификатор записи статуса; одна запись на сотрудника на дату.</summary>
    public Guid Id { get; set; }

    /// <summary>Сотрудник, к которому относится статус.</summary>
    public Guid UserId { get; set; }

    /// <summary>Календарная дата статуса; временная часть не несёт смысла.</summary>
    public DateTime Date { get; set; }

    /// <summary>Причина нерабочего дня.</summary>
    public AbsenceReason Reason { get; set; }

    // BR25/BR30: право ставить статус — у администратора или руководителя.
    /// <summary>Автор текущего статуса, показанный во всплывающей подсказке BR27; null для старых записей.</summary>
    public Guid? CreatedByUserId { get; set; }
}
