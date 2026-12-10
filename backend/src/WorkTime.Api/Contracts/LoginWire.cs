using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Ответ эндпоинта входа: флаги результата (BR35 блокировка, BR36 капча) и только при успехе — выданный токен.</summary>
/// <returns></returns>
public class LoginWire
{
    /// <summary>Логин прошёл успешно.</summary>
    /// <returns>true когда логин прошёл успешно; по умолчанию false.</returns>
    [JsonPropertyName("isSuccess")] public bool IsSuccess { get; set; } = false;

    /// <summary>Нужна капча (BR36).</summary>
    /// <returns>true когда вход требует капчу (BR36); по умолчанию false.</returns>
    [JsonPropertyName("requiresCaptcha")] public bool RequiresCaptcha { get; set; } = false;

    /// <summary>Вход блокирован (BR35).</summary>
    /// <returns>true когда вход блокирован (BR35); по умолчанию false.</returns>
    [JsonPropertyName("isLocked")] public bool IsLocked { get; set; } = false;

    /// <summary>Текст подсказки для экрана входа.</summary>
    /// <returns>Текст подсказки для экрана входа; по умолчанию пустая строка.</returns>
    [JsonPropertyName("message")] public string Message { get; set; } = string.Empty;

    /// <summary>Момент, до которого вход закрыт; null когда блокировки нет.</summary>
    /// <returns>Текст момента блокировки; null когда блокировки нет.</returns>
    [JsonPropertyName("lockedUntil")] public string? LockedUntil { get; set; }

    // Ключи токена не входят в тело отказа (api-contracts.md §7.3), поэтому null наружу не пишется.
    /// <summary>Выданный JWT; ключ отсутствует в ответе при неуспешном входе.</summary>
    /// <returns>Текст выданного JWT; null при неуспешном входе.</returns>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonPropertyName("accessToken")] public string? AccessToken { get; set; }

    /// <summary>Срок жизни токена в секундах; отсутствует при неуспешном входе.</summary>
    /// <returns>Число секунд жизни токена; null при неуспешном входе.</returns>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonPropertyName("expiresIn")] public long? ExpiresIn { get; set; }

    // BR36: капча выдаётся и при отказе по неверному ответу, и при её требовании; текст ответа
    // наружу не идёт — только идентификатор и картинка.
    /// <summary>Идентификатор выданной капчи (BR36); отсутствует, когда капча не выдана.</summary>
    /// <returns>Текст идентификатора выданной капчи; null когда капча не выдана.</returns>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonPropertyName("captchaId")] public string? CaptchaId { get; set; }

    /// <summary>Картинка капчи: векторное изображение, переданное строкой с закодированным содержимым; отсутствует, когда капча не выдана.</summary>
    /// <returns>Текст строки с закодированным содержимым картинки капчи; null когда капча не выдана.</returns>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    [JsonPropertyName("captchaImage")] public string? CaptchaImage { get; set; }
}
