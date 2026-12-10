// Личность вызывающего берётся из субъекта токена доступа, никогда из тела запроса:
// клиент присылает критерии, а не список идентификаторов (api-contracts.md §6).
using System.Security.Claims;
using WorkTime.Application.Services;
using WorkTime.Domain.Entities;

namespace WorkTime.Api.Security;

/// <summary>Чтение личности вызывающего из проверенного токена: субъект и роль. Токен без субъекта или субъект не Guid — отвергнутый запрос, а не бизнес-правило.</summary>
public class RequestIdentity
{
    /// <summary>Идентификатор пользователя из утверждения субъекта токена; 400, когда субъекта нет или это не Guid.</summary>
    /// <param name="context">Контекст HTTP-запроса с проверенным токеном и утверждением субъекта.</param>
    /// <returns>Guid пользователя из утверждения субъекта.</returns>
    /// <exception cref="System.ArgumentException">В токене нет утверждения с идентификатором пользователя.</exception>
    public static Guid RequireSubjectUserId(HttpContext context)
    {
        var subject = context.User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (subject == null)
        {
            throw new ArgumentException(
                "В токене доступа нет claim субъекта.",
                paramName: "IDENTITY_MISSING");
        }

        if (!Guid.TryParse(subject, out var userId))
        {
            throw new ArgumentException(
                "Субъект токена доступа — не идентификатор пользователя.",
                paramName: "IDENTITY_INVALID");
        }

        return userId;
    }

    // Существование субъекта проверяет UserService (Application-слой): хелпер остаётся в Api
    // и не обращается к репозиторию пользователей (api-contracts.md §8).
    /// <summary>Проверяет, что субъект токена — известная учётная запись, иначе 404: сервис, который сам не читает пользователя, не должен создать запись «ни для кого».</summary>
    /// <param name="userService">Сервис учётных записей.</param>
    /// <param name="userId">Идентификатор проверяемой учётной записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Известная учётная запись субъекта; 404, когда учётная запись неизвестна.</returns>
    public static async Task<User> RequireKnownUserAsync(
        UserService userService,
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await userService.GetKnownUserAsync(userId, cancellationToken);
    }
}
