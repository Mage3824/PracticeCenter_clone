using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Middleware;

namespace WorkTime.Api.Extensions;

/// <summary>Конвертация ошибок в ProblemDetails (RFC 7807) и настройки MVC.</summary>
public static class MvcExtensions
{
    /// <summary>Регистрирует ProblemDetails и глобальный WorkTimeExceptionHandler; страница исключений разработчика намеренно не используется.</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Коллекция служб с ProblemDetails и глобальным обработчиком ошибок.</returns>
    public static IServiceCollection AddWorkTimeProblemDetails(this WebApplicationBuilder builder)
    {
        // Проводной контракт — тело ProblemDetails, а не HTML-страница.
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<WorkTimeExceptionHandler>();

        return builder.Services;
    }

    /// <summary>Регистрирует контроллеры и заменяет отклик проверки модели на конверт code/message/httpStatus + error{...}.</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Коллекция служб MVC с контроллерами и заменённым откликом модели.</returns>
    public static IServiceCollection AddWorkTimeControllers(this WebApplicationBuilder builder)
    {
        builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(allowIntegerValues: false)))
    .ConfigureApiBehaviorOptions(options =>
        {
            // api-contracts.md §1: отклонение проверки модели ([Required]/[RegularExpression]) тоже
            // отдаёт конверт code/message/httpStatus + error{...}, а не ProblemDetails по умолчанию.
            options.InvalidModelStateResponseFactory = context =>
            {
                var reasons = new List<string>();
                foreach (var entry in context.ModelState)
                {
                    var entryErrors = entry.Value?.Errors;
                    if (entryErrors == null)
                    {
                        continue;
                    }

                    foreach (var error in entryErrors)
                    {
                        reasons.Add(entry.Key + ": " + error.ErrorMessage);
                    }
                }

                var detail = reasons.Count == 0
                    ? "Проверка запроса не пройдена."
                    : "Проверка запроса не пройдена. " + string.Join("; ", reasons);

                var problem = new ProblemDetails
                {
                    Type = "https://errors.worktime/validation",
                    Title = "Ошибка проверки запроса",
                    Status = StatusCodes.Status400BadRequest,
                    Detail = detail,
                };
                problem.Extensions["code"] = "VALIDATION";
                problem.Extensions["message"] = detail;
                problem.Extensions["httpStatus"] = StatusCodes.Status400BadRequest;
                problem.Extensions["error"] = ErrorEnvelope.BuildEnvelope(
                    "VALIDATION", detail, StatusCodes.Status400BadRequest);

                return new ObjectResult(problem) { StatusCode = StatusCodes.Status400BadRequest };
            };
        });

        return builder.Services;
    }
}
