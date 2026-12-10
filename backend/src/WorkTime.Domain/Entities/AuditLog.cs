using WorkTime.Domain.Enums;

namespace WorkTime.Domain.Entities;

/// <summary>
/// Одна запись журнала событий (BR29, BR30); видна администратору.
/// </summary>
public class AuditLog
{
    /// <summary>Идентификатор записи журнала.</summary>
    public Guid Id { get; set; }

    /// <summary>Автор действия.</summary>
    public Guid UserId { get; set; }

    /// <summary>Вид изменения.</summary>
    public AuditAction Action { get; set; }

    /// <summary>Название типа изменённой сущности.</summary>
    public string EntityType { get; set; } = string.Empty;

    /// <summary>Сущность изменения; её история читается по этому идентификатору.</summary>
    public Guid EntityId { get; set; }

    /// <summary>Состояние до изменения; null для создания.</summary>
    public string? OldValue { get; set; }

    /// <summary>Состояние после изменения; null для удаления.</summary>
    public string? NewValue { get; set; }

    /// <summary>Момент изменения по UTC.</summary>
    public DateTime Timestamp { get; set; }
}
