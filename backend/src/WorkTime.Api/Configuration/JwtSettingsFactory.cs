namespace WorkTime.Api.Configuration;

/// <summary>Читает секцию настроек из конфигурации и проверяет её (аудит 2.1).</summary>
public class JwtSettingsFactory
{
    /// <summary>Минимальная длина ключа HS256 в байтах (256 бит).</summary>
    private const int MinSecretKeyBytes = 32;

    /// <summary>Точное имя секции конфигурации.</summary>
    private const string SettingsSectionName = "JwtSettings";
    /// <summary>Точное имя ключа конфигурации для подписывающего ключа.</summary>
    private const string SecretKeyConfigKey = "SecretKey";

    /// <summary>Прежний dev-дефолт из репозитория: хранится как запрет — этот список только отвергает ключ и ничего не подставляет (аудит 2.1).</summary>
    private const string RejectedDevelopmentSecretKey =
        "work-time-development-signing-key-change-me-please-32+-bytes";

    /// <summary>Читает настройки из конфигурации; отсутствие секции — ошибка конфигурации при любом окружении (аудит 2.1).</summary>
    /// <param name="configuration">Корень конфигурации приложения с секцией настроек JWT.</param>
    /// <param name="environment">Имя окружения, определяющее допустимость упрощённых настроек.</param>
    /// <returns>Заполненные настройки JWT; отсутствие секции — ошибка конфигурации.</returns>
    /// <exception cref="System.ArgumentException">Обязательный параметр JWT отсутствует в конфигурации или разбор значения не удался.</exception>
    public static JwtSettings FromConfiguration(
        Microsoft.Extensions.Configuration.IConfiguration configuration,
        Microsoft.Extensions.Hosting.IHostEnvironment environment)
    {
        var settings = configuration.GetSection(SettingsSectionName).Get<JwtSettings>();

        if (settings == null)
        {
            // Тихая подмена ключа недопустима и в Development, и вне его (аудит 2.1).
            throw new ArgumentException(
                MissingSigningKeyMessage(),
                paramName: "CONFIGURATION");
        }

        // Молча не чиним ExpiryMinutes: невалидное значение отдаёт ValidateSettings как
        // явную ошибку конфигурации (правка аудита).
        ValidateSigningKey(settings);
        ValidateSettings(settings);

        return settings;
    }

    /// <summary>Жёсткая проверка подписывающего ключа на старте приложения: пустой или прежний дефолтный ключ роняет процесс, а не проявляется при первом выпуске токена (аудит 2.1).</summary>
    /// <param name="settings">Настройки JWT с проверяемым подписывающим ключом.</param>
    /// <returns></returns>
    public static void ValidateSigningKey(JwtSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.SecretKey)
            || settings.SecretKey == RejectedDevelopmentSecretKey)
        {
            throw new ArgumentException(
                MissingSigningKeyMessage(),
                paramName: "CONFIGURATION");
        }

        if (System.Text.Encoding.UTF8.GetByteCount(settings.SecretKey) < MinSecretKeyBytes)
        {
            throw new ArgumentException(
                "Ключ подписи JWT должен быть не короче " + MinSecretKeyBytes +
                " байт (256 бит для HS256). Задайте его в конфигурации: секция \"" +
                SettingsSectionName + "\", ключ \"" + SecretKeyConfigKey + "\" " +
                "(или переменная окружения " + SettingsSectionName + "__" + SecretKeyConfigKey + "). " +
                "Для локального запуска: dotnet user-secrets set \"" + SettingsSectionName + ":" +
                SecretKeyConfigKey + "\" \"<ключ>\".",
                paramName: "CONFIGURATION");
        }
    }

    private static string MissingSigningKeyMessage()
    {
        return "Ключ подписи JWT не задан: секция \"" + SettingsSectionName + "\" отсутствует, "
            + "ключ \"" + SecretKeyConfigKey + "\" пуст или состоит из пробелов, либо равен прежнему "
            + "дефолтному значению из репозитория. Задайте ключ через конфигурацию или переменную "
            + "окружения " + SettingsSectionName + "__" + SecretKeyConfigKey + ". "
            + "Для локального запуска: dotnet user-secrets set \"" + SettingsSectionName + ":" +
            SecretKeyConfigKey + "\" \"<ключ>\".";
    }

    private static void ValidateSettings(JwtSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Issuer) || string.IsNullOrWhiteSpace(settings.Audience))
        {
            throw new ArgumentException(
                "В JwtSettings должны быть заданы Issuer и Audience.",
                paramName: "CONFIGURATION");
        }

        if (settings.ExpiryMinutes <= 0)
        {
            throw new ArgumentException(
                "JwtSettings.ExpiryMinutes должно быть положительным числом минут.",
                paramName: "CONFIGURATION");
        }
    }
}
