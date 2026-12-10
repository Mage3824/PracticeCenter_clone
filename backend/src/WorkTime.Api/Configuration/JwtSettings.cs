// JwtSettings читаются из конфигурации: секция "JwtSettings" в appsettings.json.
// Четыре значения совпадают с проводным контрактом.
namespace WorkTime.Api.Configuration;

/// <summary>Настройки подписания JWT: ключ, Issuer, Audience и срок жизни токена (BR32).</summary>
public class JwtSettings
{
    /// <summary>Срок токена по умолчанию: восемь часов — он же окно неактивности сессии (BR32).</summary>
    private const int DefaultExpiryMinutes = 480;

    /// <summary>Ключ подписи: берётся только из конфигурации, дефолтный ключ из кода удалён (аудит 2.1).</summary>
    public string SecretKey { get; set; } = "";
    /// <summary>Issuer токенов.</summary>
    public string Issuer { get; set; } = "";
    /// <summary>Audience токенов.</summary>
    public string Audience { get; set; } = "";
    /// <summary>Срок жизни токена в минутах.</summary>
    public int ExpiryMinutes { get; set; } = DefaultExpiryMinutes;
}
