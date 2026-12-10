// Личность берётся из клейма NameIdentifier и никогда из тела запроса; ClaimTypes.Name — только для отображения и логирования.
// Срок жизни — BR32: 8 часов; подпись HS256 на том же синглтоне JwtSettings, который использует валидация JwtBearer.
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using WorkTime.Api.Configuration;
using WorkTime.Domain.Enums;

namespace WorkTime.Api.Security;

/// <summary>Выпуск JWT доступа: субъект токена — Guid пользователя, роль идёт claim, из которого политики берут уровень доступа.</summary>
/// <returns></returns>
public class TokenService
{
    private readonly JwtSettings _settings;

    /// <summary>Сервис токенов: подписывает токены по настройкам JwtSettings.</summary>
    /// <param name="settings">Настройки JWT для подписи и срока жизни.</param>
    /// <returns></returns>
    public TokenService(JwtSettings settings)
    {
        _settings = settings;
    }

    /// <summary>Подписывает токен доступа для пользователя с его ролью и логином.</summary>
    /// <param name="userId">Идентификатор пользователя в claim субъекта.</param>
    /// <param name="role">Роль в claim роли.</param>
    /// <param name="login">Логин в claim имени.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Подписанный токен доступа.</returns>
    public Task<string> IssueAccessToken(Guid userId, UserRole role, string login, CancellationToken cancellationToken)
    {
        var issuedAt = DateTime.UtcNow;
        var expiresAt = issuedAt.AddMinutes(_settings.ExpiryMinutes);

        var signingKey = new SymmetricSecurityKey(SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(_settings.SecretKey)));
        var signingCredentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var claims = new Claim[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Role, role.ToString()),
            new Claim(ClaimTypes.Name, login),
        };

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            IssuedAt = issuedAt,
            Expires = expiresAt,
            SigningCredentials = signingCredentials,
        };

        var token = new JwtSecurityTokenHandler().CreateToken(descriptor);

        return Task.FromResult(new JwtSecurityTokenHandler().WriteToken(token));
    }

    /// <summary>Срок жизни только что выданного токена в секундах — поле expiresIn ответа входа.</summary>
    /// <returns>Срок жизни только что выданного токена в секундах.</returns>
    public long GetExpiresInSeconds()
    {
        return _settings.ExpiryMinutes * 60L;
    }
}
