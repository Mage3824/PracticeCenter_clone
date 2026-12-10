namespace WorkTime.Domain.Entities;

/// <summary>
/// Состояние закрытия одного расчётного периода одного подразделения (BR23.1, BR23.2).
/// </summary>
public class PeriodClosure
{
    /// <summary>Идентификатор записи закрытия.</summary>
    /// <returns>Уникальный идентификатор записи закрытия периода.</returns>
    public Guid Id { get; set; }

    // BR23.1: расчётный период принадлежит одному отделу, поэтому закрытие адресно по отделу,
    // а не только по собственному Id (GetActiveForDepartmentAsync теперь отвечает честно).
    /// <summary>Подразделение, чей расчётный период закрыт этой записью (BR23.1).</summary>
    /// <returns>Идентификатор подразделения, к которому привязано закрытие.</returns>
    public Guid DepartmentId { get; set; }

    /// <summary>Календарный год месяца закрытия (BR16, BR18 — окно отчёта).</summary>
    /// <returns>Календарный год месяца закрытия из окна отчёта (BR16, BR18).</returns>
    public int Year { get; set; }

    /// <summary>Календарный месяц (1-12) закрытия.</summary>
    /// <returns>Календарный месяц закрытия от 1 до 12.</returns>
    public int Month { get; set; }

    /// <summary>Истина, пока правка данных внутри периода запрещена (BR23.1).</summary>
    /// <returns>Признак закрытия периода: true — правка данных внутри периода запрещена.</returns>
    public bool IsClosed { get; set; }

    /// <summary>Момент закрытия периода; null, пока период открыт.</summary>
    /// <returns>Момент закрытия периода или null, пока период открыт.</returns>
    public DateTime? ClosedAt { get; set; }

    /// <summary>Администратор, закрывший период.</summary>
    /// <returns>Идентификатор администратора, закрывшего период.</returns>
    public Guid? ClosedBy { get; set; }

    /// <summary>Обязательная причина или номер акта вскрытия (BR23.2); null, пока период ни разу не вскрывали.</summary>
    /// <returns>Причина или номер акта вскрытия или null, пока период ни разу не вскрывали.</returns>
    public string? ReopenReason { get; set; }

    /// <summary>Администратор, вскрыший период; действие логируется как «Экстренная корректировка» (BR23.2).</summary>
    /// <returns>Идентификатор администратора, вскрышего период (BR23.2).</returns>
    public Guid? ReopenedByUserId { get; set; }
}
