
namespace WorkTime.Application.Dto;
/// <summary>
/// Состояние закрытия одного расчётного периода одного подразделения в форме для фронтенда
/// (BR23.1, BR23.2).
/// </summary>
public class PeriodClosureDto
{
    /// <summary>Идентификатор записи закрытия.</summary>
    public Guid Id { get; set; }

    /// <summary>Подразделение, для которого стоит это закрытие (BR23.1).</summary>
    public Guid DepartmentId { get; set; }

    /// <summary>Календарный год месяца закрытия (окно отчёта BR16/BR18).</summary>
    public int Year { get; set; }

    /// <summary>Календарный месяц (1-12), для которого стоит закрытие.</summary>
    public int Month { get; set; }

    /// <summary>Признак закрытия: пока он установлен, правки данных внутри периода заблокированы (BR23.1).</summary>
    public bool IsClosed { get; set; }

    /// <summary>Момент закрытия периода; не заполнен, пока период открыт.</summary>
    public DateTime? ClosedAt { get; set; }

    /// <summary>Администратор, закрывший период.</summary>
    public Guid? ClosedBy { get; set; }

    /// <summary>Причина / номер акта, записанные при повторном открытии (BR23.2); не заполнен, пока период не открывали заново.</summary>
    public string? ReopenReason { get; set; }

    /// <summary>Администратор, заново открывший период; вскрытие фиксируется как «экстренная корректировка» (BR23.2).</summary>
    public Guid? ReopenedByUserId { get; set; }
}
