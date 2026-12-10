using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Учётная запись на проводе — административный вид, без пароля (BR34).</summary>
/// <returns></returns>
public class UserWire
{
    /// <summary>Идентификатор учётной записи.</summary>
    /// <returns>GUID учётной записи.</returns>
    [JsonPropertyName("id")] public Guid Id { get; set; }
    /// <summary>Логин учётной записи.</summary>
    /// <returns>Строка логина.</returns>
    [JsonPropertyName("login")] public string Login { get; set; } = string.Empty;
    /// <summary>Отображаемое имя.</summary>
    /// <returns>Строка отображаемого имени.</returns>
    [JsonPropertyName("fullName")] public string FullName { get; set; } = string.Empty;
    /// <summary>Токен роли из перечисления ролей.</summary>
    /// <returns>Строка токена роли.</returns>
    [JsonPropertyName("role")] public string Role { get; set; } = string.Empty;
    /// <summary>Подразделение учётной записи.</summary>
    /// <returns>GUID идентификатора подразделения.</returns>
    [JsonPropertyName("departmentId")] public Guid DepartmentId { get; set; }
    /// <summary>Доступ разрешён. Ложное значение снимает доступ при сохранении записи и всей истории (BR24).</summary>
    /// <returns>Признак разрешённого доступа.</returns>
    [JsonPropertyName("isActive")] public bool IsActive { get; set; }
    /// <summary>Неудачные входы за текущий день (BR35).</summary>
    /// <returns>Число неудачных входов за день.</returns>
    [JsonPropertyName("failedLoginAttempts")] public int FailedLoginAttempts { get; set; }
    /// <summary>Момент, до которого вход закрыт; пусто, когда блокировки нет.</summary>
    /// <returns>Момент окончания блокировки.</returns>
    [JsonPropertyName("lockedUntil")] public string? LockedUntil { get; set; }
    /// <summary>Блокировка до конца дня — снимает только администратор (BR35).</summary>
    /// <returns>Признак блокировки до конца дня.</returns>
    [JsonPropertyName("locked")] public bool Locked { get; set; }
}
