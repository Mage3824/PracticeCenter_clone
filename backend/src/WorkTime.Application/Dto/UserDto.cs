// DTO учётной записи для фронтенда (экран входа, административный список).

using WorkTime.Domain.Enums;
namespace WorkTime.Application.Dto;
/// <summary>
/// Запись аккаунта в форме для фронтенда. Хеш пароля намеренно отсутствует (BR34).
/// </summary>
public class UserDto
{
    /// <summary>Идентификатор аккаунта.</summary>
    /// <returns>Идентификатор аккаунта в виде GUID.</returns>
    public Guid Id { get; set; }

    /// <summary>Логин, используемый на экране входа.</summary>
    /// <returns>Строка логина; пустая строка вместо null.</returns>
    public string Login { get; set; } = string.Empty;

    /// <summary>Отображаемое имя в строках отчётов и списках.</summary>
    /// <returns>Строка полного имени; пустая строка вместо null.</returns>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Уровень доступа аккаунта (BR19).</summary>
    /// <returns>Значение UserRole для аккаунта.</returns>
    public UserRole Role { get; set; }

    /// <summary>Подразделение, к которому относится аккаунт.</summary>
    /// <returns>GUID идентификатора подразделения.</returns>
    public Guid DepartmentId { get; set; }

    /// <summary>false означает блокировку доступа, запись остаётся в системе (BR24).</summary>
    /// <returns>true — доступ разрешён, false — доступ блокируется.</returns>
    public bool IsActive { get; set; }

    /// <summary>Неудачные входы за текущий день — для обратного отсчёта и запроса капчи (BR35, BR36).</summary>
    /// <returns>Количество неудачных попыток входа за день.</returns>
    public int FailedLoginAttempts { get; set; }

    /// <summary>Момент, до которого входы отказаны; null, когда аккаунт не заблокирован.</summary>
    /// <returns>Момент блокировки или null, если аккаунт не заблокирован.</returns>
    public DateTime? LockedUntil { get; set; }

    /// <summary>true, если аккаунт заблокирован до конца дня (10 неудачных попыток, BR35).</summary>
    /// <returns>true — вход заблокирован до конца дня, false — не заблокирован.</returns>
    public bool Locked { get; set; }
}
