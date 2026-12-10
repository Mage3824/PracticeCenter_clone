namespace WorkTime.Api.Configuration;

/// <summary>Доступ к текущему HTTP-контексту и сигналу остановки: личность несёт токен, контекст зарегистрирован как служба с областью действия запроса.</summary>
/// <returns></returns>
public class RequestContextProvider
{
    private readonly Microsoft.AspNetCore.Http.IHttpContextAccessor _accessor;

    /// <summary>Поставщик контекста поверх доступа к HTTP-контексту.</summary>
    /// <param name="accessor">Доступ к HttpContext текущего запроса.</param>
    /// <returns></returns>
    public RequestContextProvider(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    /// <summary>Контекст текущего запроса; 500 когда контекста нет — вне HTTP-конвейера.</summary>
    /// <returns>Контекст текущего HTTP-запроса; вне конвейера — исключение, сводимое промежуточным обработчиком к 500.</returns>
    /// <exception cref="System.ArgumentException">У запроса нет HttpContext — контекст запроса не записан.</exception>
    public Microsoft.AspNetCore.Http.HttpContext RequireContext()
    {
        var context = _accessor.HttpContext;

        if (context == null)
        {
            throw new ArgumentException(
                "Контекст запроса недоступен для этого вызова.",
                paramName: "NO_REQUEST_CONTEXT");
        }

        return context;
    }

    /// <summary>Сигнал остановки текущего запроса — передаётся в вызовы сервисов.</summary>
    /// <returns>Токен отмены текущего запроса для вызовов сервисов.</returns>
    public CancellationToken GetStopSignal()
    {
        return RequireContext().RequestAborted;
    }
}
