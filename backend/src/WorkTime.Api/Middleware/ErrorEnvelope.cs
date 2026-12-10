namespace WorkTime.Api.Middleware;

/// <summary>Единственное место сборки конверта ошибки с code, message и httpStatus: обработчик исключений, промежуточный обработчик простоя BR32 и проверка модели запроса используют только его.</summary>
public static class ErrorEnvelope
{
    /// <summary>Собирает тело конверта ошибки для ответа.</summary>
    /// <param name="code">Машиночитаемый код отказа.</param>
    /// <param name="message">Человекочитаемое сообщение на русском.</param>
    /// <param name="httpStatus">HTTP-код ответа, который несёт тот же конверт.</param>
    /// <returns>Словарь с ключами code, message и httpStatus для сериализации в тело ответа.</returns>
    public static Dictionary<string, object> BuildEnvelope(string code, string message, int httpStatus)
    {
        return new Dictionary<string, object>
        {
            ["code"] = code,
            ["message"] = message,
            ["httpStatus"] = httpStatus,
        };
    }
}
