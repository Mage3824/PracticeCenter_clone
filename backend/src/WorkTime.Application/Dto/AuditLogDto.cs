// BR29: журнал виден только администратору; BR30: правка несёт прежнее значение, автора и время.

using WorkTime.Domain.Enums;
namespace WorkTime.Application.Dto;
/// <summary>
/// Одна запись журнала событий в форме для фронтенда (BR29, BR30).
/// </summary>
/// <returns></returns>
public class AuditLogDto
{
    /// <summary>Идентификатор записи журнала.</summary>
    /// <returns>GUID записи журнала.</returns>
    public Guid Id { get; set; }

    /// <summary>Автор, выполнивший действие.</summary>
    /// <returns>GUID автора, выполнившего действие.</returns>
    public Guid UserId { get; set; }

    /// <summary>Вид изменения.</summary>
    /// <returns>Значение вида действия из AuditAction.</returns>
    public AuditAction Action { get; set; }

    /// <summary>Имя типа сущности, которую изменили.</summary>
    /// <returns>Название типа изменённой сущности.</returns>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>Сущность, к которой относится изменение.</summary>
    /// <returns>GUID изменённой сущности.</returns>
    public Guid EntityId { get; set; }

    /// <summary>Состояние до изменения; null для создания.</summary>
    /// <returns>Состояние до изменения или null для создания.</returns>
    public string? OldValue { get; set; }

    /// <summary>Состояние после изменения; null для удаления.</summary>
    /// <returns>Состояние после изменения или null для удаления.</returns>
    public string? NewValue { get; set; }

    /// <summary>UTC-момент изменения.</summary>
    /// <returns>Момент изменения в UTC.</returns>
    public DateTime Timestamp { get; set; }
}
