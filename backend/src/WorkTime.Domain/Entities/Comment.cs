namespace WorkTime.Domain.Entities;

/// <summary>
/// Комментарий руководителя к отчёту (BR13); виден только руководителям и администраторам.
/// </summary>
public class Comment
{
    /// <summary>Идентификатор комментария.</summary>
    /// <returns>Уникальный идентификатор комментария.</returns>
    public Guid Id { get; set; }

    /// <summary>Отчёт, к которому написан комментарий.</summary>
    /// <returns>Идентификатор отчёта, к которому написан комментарий.</returns>
    public Guid ReportId { get; set; }

    /// <summary>Руководитель, написавший комментарий.</summary>
    /// <returns>Идентификатор руководителя, написавшего комментарий.</returns>
    public Guid ManagerId { get; set; }

    /// <summary>Текст комментария.</summary>
    /// <returns>Текст комментария, написанный руководителем.</returns>
    public string Text { get; set; } = string.Empty;

    /// <summary>Момент написания комментария.</summary>
    /// <returns>Дата и время написания комментария.</returns>
    public DateTime CreatedAt { get; set; }
}
