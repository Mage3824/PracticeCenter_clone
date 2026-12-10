using WorkTime.Domain.Enums;

namespace WorkTime.Domain.Entities;

/// <summary>
/// Учётная запись системы: реквизиты доступа, отображаемое имя, роль, подразделение и
/// состояние блокировки, накопленное неудачными попытками входа (BR24, BR34, BR35).
/// </summary>
public class User
{
    /// <summary>Идентификатор, на который ссылаются остальные записи (токены, отчёты, журнал событий).</summary>
    public Guid Id { get; set; }

    /// <summary>Логин учётной записи; на экране входа сверяется точно, а не по подстроке.</summary>
    public string Login { get; set; } = string.Empty;

    /// <summary>Строка хеша пароля в формате Argon2id (BR34) — открытый пароль здесь не хранится.</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Отображаемое имя в строках отчётов и административных списках (BR16).</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Уровень доступа, на который опираются политики авторизации слоя Api (BR19).</summary>
    public UserRole Role { get; set; }

    /// <summary>Подразделение учётной записи; ограничивает таблицы отчётов и расчётные периоды (BR23.1).</summary>
    public Guid DepartmentId { get; set; }

    /// <summary>Ложь блокирует доступ, пока запись и её история остаются в системе (BR24).</summary>
    public bool IsActive { get; set; }

    /// <summary>Неудачные попытки входа текущего дня; сбрасываются успешным входом (BR35, BR36).</summary>
    public int FailedLoginAttempts { get; set; }

    /// <summary>Момент, до которого входы отвергаются (блокировка на 15 минут или до конца дня); null, когда вход свободен.</summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>Истина при блокировке до конца дня: разблокирует только администратор (BR35).</summary>
    public bool Locked { get; set; }

    /// <summary>BR35 — момент последней неудачной попытки входа: нужен счётчику «за сутки», чтобы обнулить его на новых суток.</summary>
    public DateTime? LastFailedLoginAt { get; set; }
}
