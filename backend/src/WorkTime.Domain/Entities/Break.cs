namespace WorkTime.Domain.Entities;

/// <summary>
/// Перерыв внутри рабочего дня, открыт до фиксации времени окончания
/// (BR6, BR8, BR9, BR10, BR11).
/// </summary>
public class Break
{
    /// <summary>Идентификатор перерыва.</summary>
    /// <returns>Уникальный идентификатор перерыва.</returns>
    public Guid Id { get; set; }

    /// <summary>День, к которому относится перерыв; перерыв существует только внутри открытого дня (BR6).</summary>
    /// <returns>Идентификатор открытого рабочего дня.</returns>
    public Guid WorkDayId { get; set; }

    /// <summary>Время суток начала перерыва.</summary>
    /// <returns>Время начала перерыва внутри суток.</returns>
    public TimeSpan StartTime { get; set; }

    /// <summary>Время суток окончания перерыва; null, пока он ещё открыт (BR10).</summary>
    /// <returns>Время окончания перерыва внутри суток или null, пока он открыт (BR10).</returns>
    public TimeSpan? EndTime { get; set; }

    /// <summary>Длительность закрытого перерыва; null, пока он ещё открыт.</summary>
    /// <returns>Длительность закрытого перерыва или null, пока он открыт.</returns>
    public TimeSpan? Duration { get; set; }

    /// <summary>Ложь для перерыва короче 5 минут: он не вычитается из отработанного времени и не попадает в отчёты (BR8).</summary>
    /// <returns>Признак учёта перерыва в отчётах: true — учитывается.</returns>
    public bool CountedInReports { get; set; } = true;
}
