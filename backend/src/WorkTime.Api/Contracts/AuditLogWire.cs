using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Запись журнала событий на проводе (BR29, BR30).</summary>
/// <returns></returns>
public class AuditLogWire
{
    /// <summary>Идентификатор записи журнала.</summary>
    /// <returns>GUID записи журнала.</returns>
    [JsonPropertyName("id")] public Guid Id { get; set; }

    /// <summary>Автор события.</summary>
    /// <returns>GUID автора события.</returns>
    [JsonPropertyName("userId")] public Guid UserId { get; set; }

    /// <summary>Токен действия из AuditAction: Create, Update, Delete.</summary>
    /// <returns>Текст токена действия; по умолчанию пустая строка.</returns>
    [JsonPropertyName("action")] public string Action { get; set; } = string.Empty;

    /// <summary>Тип изменённой сущности.</summary>
    /// <returns>Текст типа изменённой сущности; по умолчанию пустая строка.</returns>
    [JsonPropertyName("entityType")] public string EntityType { get; set; } = string.Empty;

    /// <summary>Идентификатор изменённой сущности.</summary>
    /// <returns>GUID изменённой сущности.</returns>
    [JsonPropertyName("entityId")] public Guid EntityId { get; set; }

    /// <summary>Значение до изменения (BR30); null для создания.</summary>
    /// <returns>Текст значения до изменения; null для создания.</returns>
    [JsonPropertyName("oldValue")] public string? OldValue { get; set; }

    /// <summary>Значение после изменения (BR30); null для удаления.</summary>
    /// <returns>Текст значения после изменения; null для удаления.</returns>
    [JsonPropertyName("newValue")] public string? NewValue { get; set; }

    /// <summary>Момент события — серверное время без суффикса часовой зоны.</summary>
    /// <returns>Текст момента события без суффикса часовой зоны; по умолчанию пустая строка.</returns>
    [JsonPropertyName("timestamp")] public string Timestamp { get; set; } = string.Empty;
}
