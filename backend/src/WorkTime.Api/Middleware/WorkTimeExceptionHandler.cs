using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkTime.Domain.Exceptions;

namespace WorkTime.Api.Middleware;

/// <summary>Централизованный обработчик исключений: бизнес-правило становится 409 с кодом BR, отсутствующая сущность — 404, отказ доступа — 401 или 403, нечитаемый запрос — 400, неожиданный сбой — 500 со стабильным кодом. Конверт ошибки несёт code, message и httpStatus.</summary>
public class WorkTimeExceptionHandler : IExceptionHandler
{
    private readonly ILogger<WorkTimeExceptionHandler> _logger;

    /// <summary>Обработчик исключений: пишет необработанные сбои в встроенный журнал и отвечает конвертом ошибки.</summary>
    /// <param name="logger">Логгер компонента.</param>
    /// <returns>Новый экземпляр обработчика исключений.</returns>
    public WorkTimeExceptionHandler(ILogger<WorkTimeExceptionHandler> logger)
    {
        this._logger = logger;
    }

    /// <summary>Разбирает исключение запроса и пишет ответ; false означает, что исключение не распознано и уходит дальше.</summary>
    /// <param name="httpContext">Контекст запроса, в который пишется ответ.</param>
    /// <param name="exception">Исключение, которое нужно разобрать.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Истина, когда ответ записан и конвейер можно останавливать.</returns>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ProblemDetails problem;
        bool isUnauthorized = false;

        if (exception is BusinessRuleException businessRule)
        {
            problem = BuildProblem(
                409,
                "https://errors.worktime/business-rule",
                "Нарушено бизнес-правило",
                businessRule.Code,
                exception.Message);
        }
        else if (exception is EntityNotFoundException missingEntity)
        {
            problem = BuildProblem(
                404,
                "https://errors.worktime/entity-not-found",
                "Запись не найдена",
                "ENTITY_NOT_FOUND",
                exception.Message);
            problem.Extensions["entityType"] = missingEntity.EntityType;
            problem.Extensions["entityId"] = missingEntity.EntityId.ToString();
        }
        else if (exception is ArgumentException invalidRequest)
        {
            // ParamName несёт машиночитаемый код отвергнутого запроса (DATE_INVALID,
            // ROLE_INVALID, ...), поэтому тело сохраняет те же ключи-расширения, что и раньше.
            problem = BuildProblem(
                400,
                "https://errors.worktime/invalid-request",
                "Запрос отклонён",
                invalidRequest.ParamName ?? "INVALID_REQUEST",
                exception.Message);
        }
        else if (exception is UnauthorizedAccessException unauthorized)
        {
            isUnauthorized = true;
            problem = BuildProblem(
                401,
                "https://errors.worktime/unauthorized",
                "Требуется аутентификация",
                GetCodeFromMessage(unauthorized.Message),
                unauthorized.Message);
        }
        else if (exception is DbUpdateConcurrencyException)
        {
            // Оптимистичная блокировка по row_version: решение о HTTP-коде принимает только этот слой,
            // иначе один и тот же сбой получил бы разные коды в разных репозиториях.
            problem = BuildProblem(
                409,
                "https://errors.worktime/concurrency-conflict",
                "Конфликт параллельного изменения",
                "CONCURRENCY_CONFLICT",
                "Запись была изменена другим пользователем. Обновите данные и повторите попытку.");
        }
        else
        {
            _logger.LogError(exception, "Необработанное исключение при обработке {Method} {Path}",
                httpContext.Request.Method, httpContext.Request.Path);

            problem = BuildProblem(
                500,
                "https://errors.worktime/internal-error",
                "Запрос не удалось выполнить",
                "INTERNAL_ERROR",
                "Запрос не удалось выполнить.");
        }

        httpContext.Response.StatusCode = problem.Status ?? 500;

        if (isUnauthorized)
        {
            httpContext.Response.Headers["WWW-Authenticate"] = "Bearer";
        }

        httpContext.Response.ContentType = "application/problem+json";
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);

        return true;
    }

    private static ProblemDetails BuildProblem(
        int status,
        string type,
        string title,
        string code,
        string detail)
    {
        var problem = new ProblemDetails
        {
            Type = type,
            Title = title,
            Status = status,
            Detail = detail,
        };

        problem.Extensions["code"] = code;
        problem.Extensions["message"] = detail;
        problem.Extensions["httpStatus"] = status;

        // Конверт из api-contracts.md едет в том же теле, поэтому фронтенд, читающий error.code,
        // продолжает работать рядом с членами RFC 7807.
        problem.Extensions["error"] = ErrorEnvelope.BuildEnvelope(code, detail, status);

        return problem;
    }

    // Код отказа в доступе: сообщение вида "[КОД]" даёт этот код, остальное сводится к UNAUTHORIZED.
    // Сообщения этого проекта полностью русские, поэтому префикс языка перед поиском кода не снимается.
    private static string GetCodeFromMessage(string? message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return "UNAUTHORIZED";
        }

        var text = message;

        if (text.Length < 2 || text[0] != '[')
        {
            return "UNAUTHORIZED";
        }

        var closing = text.IndexOf(']');
        if (closing <= 1)
        {
            return "UNAUTHORIZED";
        }

        var candidate = text.Substring(1, closing - 1);

        foreach (var ch in candidate)
        {
            if (!char.IsUpper(ch) && !char.IsDigit(ch) && ch != '_' && ch != '.' && ch != '-')
            {
                return "UNAUTHORIZED";
            }
        }

        return candidate;
    }
}
