// Компонент стоит в конвейере после авторизации и до MapControllers: роль и существование
// проверяются по проверенному субъекту токена, контроллер получает уже разрешённый ActorContext.
using System.Security.Claims;
using WorkTime.Application.Common;
using WorkTime.Application.Services;

namespace WorkTime.Api.Middleware;

/// <summary>
/// Компонент конвейера, разрешающий вызывающего: читает строку users ровно один раз на запрос по
/// субъекту проверенного токена и кладёт ActorContext в Items запроса; анонимные запросы идут без чтения.
/// </summary>
public class ActorResolutionMiddleware : IMiddleware
{
    /// <summary>Ключ контекста запроса, под которым разрешённый вызывающий передаётся контроллеру.</summary>
    public const string ContextKey = "WorkTime.ActorContext";

    private readonly UserService _userService;

    /// <summary>Создаёт компонент конвейера разрешения вызывающего.</summary>
    /// <param name="userService">Сервис учётных записей: существование субъекта проверяет он.</param>
    /// <returns></returns>
    public ActorResolutionMiddleware(UserService userService)
    {
        this._userService = userService;
    }

    /// <summary>Разрешает вызывающего запроса и передаёт управление следующему компоненту.</summary>
    /// <param name="context">Контекст HTTP-запроса с проверенным субъектом токена.</param>
    /// <param name="next">Остальная часть конвейера.</param>
    /// <returns></returns>
    /// <exception cref="System.ArgumentException">Субъект токена — не идентификатор пользователя.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Субъект токена — неизвестная учётная запись (404).</exception>
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var subject = context.User?.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(subject))
        {
            await next(context);
            return;
        }

        if (!Guid.TryParse(subject, out var userId))
        {
            throw new ArgumentException(
                "Субъект токена доступа — не идентификатор пользователя.",
                paramName: "IDENTITY_INVALID");
        }

        // Роль берётся из строки БД, а не из утверждений токена: правка роли вызывающего действует сразу.
        var user = await _userService.GetKnownUserAsync(userId, context.RequestAborted);

        context.Items[ContextKey] = ActorContext.FromUser(user);

        await next(context);
    }
}
