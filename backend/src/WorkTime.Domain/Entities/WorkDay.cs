using WorkTime.Domain.Enums;

namespace WorkTime.Domain.Entities;

/// <summary>
/// Один календарный день работы одного сотрудника: открыт от «Начать работу» до фиксации
/// времени окончания (BR1, BR2, BR3).
/// </summary>
public class WorkDay
{
    /// <summary>Идентификатор дня; перерывы, отчёты и комментарии ссылаются на него.</summary>
    /// <returns>Уникальный идентификатор рабочего дня.</returns>
    public Guid Id { get; set; }

    /// <summary>Владелец дня — сотрудник, начавший смену.</summary>
    /// <returns>Идентификатор сотрудника, начавшего смену.</returns>
    public Guid UserId { get; set; }

    /// <summary>Календарная дата дня; временная часть не несёт смысла.</summary>
    /// <returns>Календарная дата дня без значимой временной части.</returns>
    public DateTime Date { get; set; }

    /// <summary>Время суток, когда было нажато «Начать работу».</summary>
    /// <returns>Время начала смены внутри суток.</returns>
    public TimeSpan StartTime { get; set; }

    /// <summary>Время суток окончания смены; null, пока она ещё открыта (BR2, BR15).</summary>
    /// <returns>Время окончания смены внутри суток или null, пока день ещё открыт (BR2, BR15).</returns>
    public TimeSpan? EndTime { get; set; }

    /// <summary>Состояние дня: открыт, закрыт сотрудником или закрыт системой.</summary>
    /// <returns>Текущее состояние дня.</returns>
    public WorkDayStatus Status { get; set; }

    /// <summary>Ложь, когда отработано меньше 15 минут: день не попадает в месячный отчёт (BR5).</summary>
    /// <returns>Признак учёта дня в отчётах: true — учитывается.</returns>
    public bool CountedInReports { get; set; } = true;

    // BR9: перерыв сверх лимита не отвергается — система фиксирует факт, чтобы
    // уведомить руководителя и дать администратору посмотреть день.
    /// <summary>Истина, когда суммарное время перерывов дня превысило лимит 4 часа (BR9).</summary>
    /// <returns>Признак превышения лимита перерывов: true — лимит превышен.</returns>
    public bool IsBreakLimitExceeded { get; set; }
}
