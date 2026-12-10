namespace WorkTime.Api.Middleware;

/// <summary>Журналирование запросов через встроенный ILogger: Serilog на этом этапе не используется.</summary>
public class RequestLoggingMiddleware : IMiddleware
{
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    /// <summary>Конструктор компонента журналирования запросов.</summary>
    /// <param name="logger">Логгер компонента.</param>
    /// <returns></returns>
    public RequestLoggingMiddleware(ILogger<RequestLoggingMiddleware> logger)
    {
        this._logger = logger;
    }

    /// <summary>Пишет строку журнала о запросе и передаёт запрос дальше.</summary>
    /// <param name="context">Контекст HTTP-запроса.</param>
    /// <param name="next">Следующий элемент конвейера.</param>
    /// <returns></returns>
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var startedAt = DateTime.UtcNow;

        await next(context);

        _logger.LogInformation(
            "{Method} {Path} -> {Status} за {ElapsedMs} мс",
            context.Request.Method,
            context.Request.Path,
            context.Response.StatusCode,
            (DateTime.UtcNow - startedAt).TotalMilliseconds);
    }
}
