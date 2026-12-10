// Проверка ключа подписи выполняется на этапе композиции (до builder.Build()), а не при
// первом выпуске токена.
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Middleware;
using WorkTime.Api.Security;

namespace WorkTime.Api.Extensions;

/// <summary>Схемы аутентификации, именованные политики авторизации и ограничение частоты входа.</summary>
public static class AuthConfigurationExtensions
{

    /// <summary>Имя политики ограничения частоты входа — применена к эндпоинту входа.</summary>
    internal const string LoginRateLimitPolicy = "login-rate-limit";
    // 5 попыток входа на 60 секунд для одного IP-адреса клиента; очередь пуста (QueueLimit = 0).
    private const int LoginRateLimitPermits = 5;

    private static readonly TimeSpan LoginRateLimitWindow = TimeSpan.FromSeconds(60);

    /// <summary>Регистрирует Bearer JWT с валидацией из настроек и повторно проверяет ключ подписи на старте (аудит 2.1).</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <param name="jwtSettings">Настройки, полученные из конфигурации на этапе композиции.</param>
    /// <returns>Коллекция служб с Bearer JWT и валидацией настроек подписи.</returns>
    public static IServiceCollection AddWorkTimeAuthentication(this WebApplicationBuilder builder, JwtSettings jwtSettings)
    {
        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => JwtBearerSetup.Configure(options, jwtSettings));

        // Приложение падает здесь, если ключ пуст, состоит только из пробелов или равен прежнему
        // дефолтному значению из репозитория.
        JwtSettingsFactory.ValidateSigningKey(jwtSettings);

        return builder.Services;
    }

    /// <summary>Регистрирует ограничитель частоты: 5 разрешений на 60 секунд на IP-адрес клиента, отказ — 429 в ProblemDetails.</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Коллекция служб с ограничителем частоты входа.</returns>
    public static IServiceCollection AddWorkTimeRateLimiting(this WebApplicationBuilder builder)
    {
        // Очередь пуста (QueueLimit = 0): превышение лимита отказывается немедленно, запрос
        // не ожидает освобождения окна.
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy<string>(
                LoginRateLimitPolicy,
                httpContext => RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: PartitionKeyOf(httpContext),
                    factory: static _ => new FixedWindowRateLimiterOptions
                    {
                        AutoReplenishment = true,
                        PermitLimit = LoginRateLimitPermits,
                        // Для FixedWindowRateLimiter период восполнения задаётся свойством Window —
                        // это те самые 60 секунд.
                        Window = LoginRateLimitWindow,
                        QueueLimit = 0,
                    }));

            // Глобальный обработчик (IExceptionHandler) отказ ограничителя не видит: запрос не
            // бросает исключение, поэтому ProblemDetails формируется здесь, в том же конверте.
            options.OnRejected = async (context, cancellationToken) =>
            {
                var detail = "Слишком много попыток входа. Повторите позже.";

                var problem = new ProblemDetails
                {
                    Type = "https://errors.worktime/rate-limit",
                    Title = "Слишком много запросов",
                    Status = StatusCodes.Status429TooManyRequests,
                    Detail = detail,
                };
                problem.Extensions["code"] = "RATE_LIMITED";
                problem.Extensions["message"] = detail;
                problem.Extensions["httpStatus"] = StatusCodes.Status429TooManyRequests;
                problem.Extensions["error"] = ErrorEnvelope.BuildEnvelope(
                    "RATE_LIMITED", detail, StatusCodes.Status429TooManyRequests);

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.ContentType = "application/problem+json";

                await context.HttpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            };
        });

        return builder.Services;
    }

    /// <summary>Регистрирует именованные политики авторизации (AdminOnly / ManagerOrAdmin / EmployeeOnly).</summary>
    /// <param name="builder">Строящееся приложение.</param>
    /// <returns>Коллекция служб с именованными политиками авторизации.</returns>
    public static IServiceCollection AddWorkTimeAuthorization(this WebApplicationBuilder builder)
    {
        return builder.Services.AddAuthorization(options => WorkTimeAuthorizationPolicies.Configure(options));
    }

    // Ключ ограничителя — IP-адрес клиента; запрос без удалённого адреса (тестовый хост,
    // доменный сокет) попадает в единую группу "unknown".
    private static string PartitionKeyOf(HttpContext httpContext)
    {
        return httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
