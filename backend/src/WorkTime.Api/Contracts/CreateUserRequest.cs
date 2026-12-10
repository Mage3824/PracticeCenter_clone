using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Тело создания учётной записи.</summary>
/// <returns></returns>
public class CreateUserRequest
{
    /// <summary>Логин новой учётной записи.</summary>
    /// <returns>Текст логина новой учётной записи; пустой текст недопустим.</returns>
    [Required(ErrorMessage = "Логин обязателен.")]
    [JsonPropertyName("login")] public string? Login { get; set; }

    /// <summary>Отображаемое имя.</summary>
    /// <returns>Текст отображаемого имени; пустой текст недопустим.</returns>
    [Required(ErrorMessage = "ФИО обязательно.")]
    [JsonPropertyName("fullName")] public string? FullName { get; set; }

    /// <summary>Пароль: приходит только в запросе и никогда не возвращается (BR34).</summary>
    /// <returns>Текст пароля из тела запроса; пустой текст недопустим.</returns>
    [Required(ErrorMessage = "Пароль обязателен.")]
    [JsonPropertyName("password")] public string? Password { get; set; }

    /// <summary>Токен роли ровно как в перечислении UserRole: Admin, Manager, Employee.</summary>
    /// <returns>Текст токена роли; пустой текст недопустим.</returns>
    [Required(ErrorMessage = "Роль обязательна.")]
    [JsonPropertyName("role")] public string? Role { get; set; }

    /// <summary>Подразделение, которому принадлежит учётная запись.</summary>
    /// <returns>GUID подразделения; null — значение не заполнено.</returns>
    [Required(ErrorMessage = "Подразделение обязательно.")]
    [JsonPropertyName("departmentId")] public Guid? DepartmentId { get; set; }
}
