// Строка учётной записи читается ровно один раз на запрос в ActorResolutionMiddleware и
// передаётся сервисам как контекст; тип живёт в Application-слое.
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;

namespace WorkTime.Application.Common;

/// <summary>
/// Разрешённый вызывающий текущего запроса: только данные, нужные для проверок (BR21, BR25, область видимости).
/// </summary>
/// <returns></returns>
public sealed class ActorContext
{
    /// <summary>Идентификатор вызывающего из проверенного токена.</summary>
    /// <returns></returns>
    public Guid Id { get; init; }

    /// <summary>Роль вызывающего из строки БД, а не из токена: правка роли (PUT /users/{id}) действует сразу.</summary>
    /// <returns></returns>
    public UserRole Role { get; init; }

    /// <summary>Подразделение вызывающего; Guid.Empty означает «без подразделения».</summary>
    /// <returns></returns>
    public Guid DepartmentId { get; init; }

    /// <summary>Отображаемое имя вызывающего.</summary>
    /// <returns></returns>
    public string FullName { get; init; } = string.Empty;

    /// <summary>Активна ли учётная запись вызывающего (BR24: деактивированная запись остаётся в системе).</summary>
    /// <returns></returns>
    public bool IsActive { get; init; } = true;

    /// <summary>
    /// Контекст вызывающего из уже загруженной сущности: нужен сервисам, у которых учётная запись
    /// прочитана ранее (цель, владелец дня), чтобы не перечитывать строку users.
    /// </summary>
    /// <param name="user">Учётная запись вызывающего.</param>
    /// <returns>Контекст с id, ролью, подразделением, именем и активностью этой учётной записи.</returns>
    public static ActorContext FromUser(User user)
    {
        return new ActorContext
        {
            Id = user.Id,
            Role = user.Role,
            DepartmentId = user.DepartmentId,
            FullName = user.FullName,
            IsActive = user.IsActive,
        };
    }
}
