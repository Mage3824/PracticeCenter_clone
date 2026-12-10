using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Тело правки учётной записи; поля меняются только когда присланы.</summary>
/// <returns></returns>
public class UpdateUserRequest
{
    /// <summary>Новое отображаемое имя.</summary>
    /// <returns>Текст нового отображаемого имени; null означает, что имя не меняется.</returns>
    [JsonPropertyName("fullName")] public string? FullName { get; set; }

    /// <summary>Новый токен роли.</summary>
    /// <returns>Текст нового токена роли; null означает, что роль не меняется.</returns>
    [JsonPropertyName("role")] public string? Role { get; set; }

    /// <summary>Новое подразделение.</summary>
    /// <returns>GUID нового подразделения; null означает, что подразделение не меняется.</returns>
    [JsonPropertyName("departmentId")] public Guid? DepartmentId { get; set; }

    /// <summary>Снятие или возврат доступа без удаления учётной записи (BR24).</summary>
    /// <returns>Истина — доступ открыт, ложь — доступ снят; null означает, что доступ не меняется.</returns>
    [JsonPropertyName("isActive")] public bool? IsActive { get; set; }
}
