using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace WorkTime.Api.Contracts;

/// <summary>Тело запроса входа.</summary>
/// <returns></returns>
public class LoginRequest
{
    /// <summary>Логин учётной записи.</summary>
    /// <returns>Текст логина; null когда логин не передан.</returns>
    [Required(ErrorMessage = "Логин обязателен.")]
    [JsonPropertyName("login")] public string? Login { get; set; }

    /// <summary>Пароль: приходит только в запросе и никогда не возвращается в ответах (BR34).</summary>
    /// <returns>Текст пароля; null когда пароль не передан.</returns>
    [Required(ErrorMessage = "Пароль обязателен.")]
    [JsonPropertyName("password")] public string? Password { get; set; }

    // BR36: пары captchaId/captchaAnswer обязательны только начиная со 2-го неверного пароля,
    // поэтому модель их не требует — обязательность решает AuthService.
    /// <summary>Идентификатор выданной капчи из предыдущего ответа (BR36); null — капча не пришла.</summary>
    /// <returns>Текст идентификатора капчи; null когда капча не пришла.</returns>
    [JsonPropertyName("captchaId")] public string? CaptchaId { get; set; }

    /// <summary>Ответ на капчу с картинки (BR36); приходит только в запросе и никогда не возвращается.</summary>
    /// <returns>Текст ответа на капчу; null когда капча не пришла.</returns>
    [JsonPropertyName("captchaAnswer")] public string? CaptchaAnswer { get; set; }
}
