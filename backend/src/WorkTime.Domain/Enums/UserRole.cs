namespace WorkTime.Domain.Enums;
/// <summary>
/// Уровень доступа учётной записи; на него опираются политики авторизации слоя Api (BR19).
/// </summary>
/// <returns></returns>
public enum UserRole
{
    /// <summary>Полное администрирование: пользователи, подразделения, периоды, разблокировка учётных записей.</summary>
    /// <returns></returns>
    Admin,

    /// <summary>Видит отчёты своего подразделения и может выставить статус отсутствия.</summary>
    /// <returns></returns>
    Manager,

    /// <summary>Видит и правит только свой рабочий день и свои отчёты.</summary>
    /// <returns></returns>
    Employee,
}
