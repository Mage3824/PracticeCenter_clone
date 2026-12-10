namespace WorkTime.Domain.Entities;

/// <summary>
/// Текстовый отчёт завершённого рабочего дня (BR12, BR14).
/// </summary>
public class Report
{
    /// <summary>Идентификатор отчёта; комментарии ссылаются на него.</summary>
    /// <returns>Уникальный идентификатор отчёта.</returns>
    public Guid Id { get; set; }

    /// <summary>Завершённый день, который описывает отчёт — не больше одного отчёта на день.</summary>
    /// <returns>Идентификатор завершённого рабочего дня, описанного в этом отчёте.</returns>
    public Guid WorkDayId { get; set; }

    /// <summary>Текст отчёта, написанный сотрудником.</summary>
    /// <returns>Текст завершённого дня, написанный сотрудником.</returns>
    public string Text { get; set; } = string.Empty;

    /// <summary>Момент первой записи отчёта.</summary>
    /// <returns>Дата и время первой записи отчёта.</returns>
    public DateTime CreatedAt { get; set; }

    /// <summary>Момент последней правки; заполняется только после правки (BR12, BR30).</summary>
    /// <returns>Дата и время последней правки или null до первой правки.</returns>
    public DateTime? UpdatedAt { get; set; }
}
