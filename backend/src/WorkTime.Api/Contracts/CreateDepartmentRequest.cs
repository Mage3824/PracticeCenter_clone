using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Тело создания подразделения.</summary>
/// <returns></returns>
public class CreateDepartmentRequest
{
    /// <summary>Имя подразделения.</summary>
    /// <returns>Текст имени подразделения; пустой текст недопустим.</returns>
    [Required(ErrorMessage = "Название подразделения обязательно.")]
    [JsonPropertyName("name")] public string? Name { get; set; }

    /// <summary>Родитель дерева; null для узла верхнего уровня.</summary>
    /// <returns>GUID родительского подразделения; null для узла верхнего уровня.</returns>
    [JsonPropertyName("parentId")] public Guid? ParentId { get; set; }
}
