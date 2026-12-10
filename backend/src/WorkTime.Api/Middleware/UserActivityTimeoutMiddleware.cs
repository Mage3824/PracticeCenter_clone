using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace WorkTime.Api.Middleware;

/// <summary>
/// Компонент конвейера BR32: токен неактивного дольше восьми часов пользователя отвергается 401
/// с требованием войти заново — после аутентификации и до авторизации, поэтому это просрочка сессии.
/// </summary>
/// <returns></returns>
public class UserActivityTimeoutMiddleware : IMiddleware
{
    private readonly UserActivityTracker _tracker;
    private readonly ILogger<UserActivityTimeoutMiddleware> _logger;

    /// <summary>Создаёт компонент просрочки сессии BR32: трекер активности и логгер.</summary>
    /// <param name="tracker">Трекер активности сотрудников.</param>
    /// <param name="logger">Логгер компонента.</param>
    /// <returns></returns>
    public UserActivityTimeoutMiddleware(
        UserActivityTracker tracker,
        ILogger<UserActivityTimeoutMiddleware> logger)
    {
        this._tracker = tracker;
        this._logger = logger;
    }

    /// <summary>Проверяет окно BR32, отвергает 401 при просрочке и продлевает активность на любом аутентифицированном запросе.</summary>
    /// <param name="context">Контекст HTTP-запроса.</param>
    /// <param name="next">Следующий элемент конвейера.</param>
    /// <returns></returns>
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var subject = context.User?.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(subject))
        {
            await next(context);
            return;
        }

        var now = DateTime.UtcNow;

        if (_tracker.IsExpired(subject, now))
        {
            _logger.LogWarning("Сеанс пользователя {UserId} завершён после {Limit} бездействия (BR32)",
                subject, _tracker.InactivityLimit);

            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.Headers["WWW-Authenticate"] = "Bearer";
            context.Response.ContentType = "application/problem+json";

            var problem = new ProblemDetails
            {
                Type = "https://errors.worktime/session-expired",
                Title = "Сеанс завершён",
                Status = StatusCodes.Status401Unauthorized,
                Detail = "Не было активности 8 часов — войдите снова (BR32).",
            };
            problem.Extensions["code"] = "SESSION_EXPIRED";
            problem.Extensions["message"] = problem.Detail;
            problem.Extensions["httpStatus"] = StatusCodes.Status401Unauthorized;
            problem.Extensions["error"] = ErrorEnvelope.BuildEnvelope(
                "SESSION_EXPIRED", problem.Detail!, StatusCodes.Status401Unauthorized);

            await context.Response.WriteAsJsonAsync(problem, context.RequestAborted);
            return;
        }

        // Даже 400/409/404 через исключение доказывает, что пользователь работал (BR32):
        // поэтому активность продлевается в finally, а не только при успешном ответе.
        try
        {
            await next(context);
        }
        finally
        {
            _tracker.RecordActivity(subject, DateTime.UtcNow);
        }
    }
}
