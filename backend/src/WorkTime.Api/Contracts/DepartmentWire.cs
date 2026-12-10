using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Узел дерева подразделений на проводе.</summary>
public class DepartmentWire
{
    /// <summary>Идентификатор подразделения.</summary>
    [JsonPropertyName("id")] public Guid Id { get; set; }
    /// <summary>Имя подразделения.</summary>
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    /// <summary>Текст Guid родителя; null для узла верхнего уровня.</summary>
    [JsonPropertyName("parentId")] public string? ParentId { get; set; }
}
