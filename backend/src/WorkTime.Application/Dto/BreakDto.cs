
namespace WorkTime.Application.Dto;
/// <summary>
/// Перерыв внутри рабочего дня в форме для фронтенда (BR14).
/// </summary>
public class BreakDto
{
    /// <summary>Идентификатор перерыва.</summary>
    public Guid Id { get; set; }

    /// <summary>День, к которому относится этот перерыв (BR6).</summary>
    public Guid WorkDayId { get; set; }

    /// <summary>Время начала перерыва.</summary>
    public TimeSpan StartTime { get; set; }

    /// <summary>Время окончания перерыва; null пока он открыт (BR10).</summary>
    public TimeSpan? EndTime { get; set; }

    /// <summary>Длина завершённого перерыва; null пока он открыт.</summary>
    public TimeSpan? Duration { get; set; }

    /// <summary>false для перерыва короче 5 минут: исключён из отработанного времени и отчётов (BR8).</summary>
    public bool CountedInReports { get; set; } = true;
}
