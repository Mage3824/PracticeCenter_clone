namespace WorkTime.Domain.Enums;
/// <summary>
/// Состояние жизненного цикла рабочего дня (BR1, BR2, BR3).
/// </summary>
public enum WorkDayStatus
{
    /// <summary>Смена открыта: время окончания ещё не зафиксировано.</summary>
    Active,

    /// <summary>Закрыто сотрудником через «Закончить работу».</summary>
    Finished,

    /// <summary>Закрыто системой в 23:59:59 с записью «Автозавершение» в журнале событий (BR3).</summary>
    AutoFinished,
}
