using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Тело правки подразделения; поля меняются только когда присланы.</summary>
/// <returns></returns>
public class UpdateDepartmentRequest
{
    /// <summary>Новое имя подразделения.</summary>
    /// <returns>Текст нового имени подразделения; null означает, что имя не меняется.</returns>
    [JsonPropertyName("name")] public string? Name { get; set; }

    /// <summary>Новый родитель дерева; null делает узлом верхнего уровня.</summary>
    /// <returns>GUID родительского подразделения; null для узла верхнего уровня.</returns>
    [JsonPropertyName("parentId")] public Guid? ParentId { get; set; }
}
