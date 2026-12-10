// Контроллеры отдают отказ до вызова сервиса: бросок BusinessRuleException в обработчике
// исключений дал бы 409 вместо 403.
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Middleware;

namespace WorkTime.Api.Security;

/// <summary>Тело отказа области видимости для 403: тот же конверт ошибки, что у обработчика исключений, с кодом SCOPE_FORBIDDEN.</summary>
public static class ScopeForbidden
{
    /// <summary>Собирает ProblemDetails отказа области видимости с русским текстом и кодом SCOPE_FORBIDDEN.</summary>
    /// <param name="message">Человекочитаемое сообщение на русском.</param>
    /// <returns>ProblemDetails для 403 с расширениями конверта error{code,message,httpStatus}.</returns>
    public static ProblemDetails Build(string message)
    {
        var problem = new ProblemDetails
        {
            Type = "https://errors.worktime/forbidden",
            Title = "Доступ запрещён",
            Status = StatusCodes.Status403Forbidden,
            Detail = message,
        };

        problem.Extensions["error"] = ErrorEnvelope.BuildEnvelope(
            "SCOPE_FORBIDDEN",
            message,
            StatusCodes.Status403Forbidden);

        return problem;
    }
}
