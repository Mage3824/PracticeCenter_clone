// BR13: комментарий видят только руководитель и администратор,
// в строку сотрудника он не попадает.

namespace WorkTime.Application.Dto;
/// <summary>
/// DTO комментария руководителя к отчёту для клиентского интерфейса (BR13).
/// </summary>
public class CommentDto
{
    /// <summary>Идентификатор комментария.</summary>
    public Guid Id { get; set; }

    /// <summary>Отчёт, который дополняет этот комментарий.</summary>
    public Guid ReportId { get; set; }

    /// <summary>Автор комментария.</summary>
    public Guid ManagerId { get; set; }

    /// <summary>Текст комментария.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Момент написания комментария.</summary>
    public DateTime CreatedAt { get; set; }
}
