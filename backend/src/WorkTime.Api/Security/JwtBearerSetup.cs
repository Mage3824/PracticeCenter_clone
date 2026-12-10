using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using WorkTime.Api.Configuration;

namespace WorkTime.Api.Security;

/// <summary>Настройка JwtBearer на тех же настройках: проверяются издатель, аудитория, срок жизни и ключ HS256; имена клеймов совпадают с выдаваемым токеном.</summary>
public class JwtBearerSetup
{
    /// <summary>Небольшая поправка на расхождение часов: сервер и клиент — одни часы, допуск только на дрейф.</summary>
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(1);

    /// <summary>Настраивает JwtBearer: проверяются подписывающий ключ, издатель, аудитория, срок жизни и имена клеймов.</summary>
    /// <param name="options">Построитель параметров JwtBearer.</param>
    /// <param name="settings">Настройки JWT: ключ подписи, издатель и аудитория токена.</param>
    /// <returns></returns>
    public static void Configure(
        Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions options,
        JwtSettings settings)
    {
        var signingKey = new SymmetricSecurityKey(SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(settings.SecretKey)));

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = settings.Issuer,
            ValidateAudience = true,
            ValidAudience = settings.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ClockSkew = ClockSkew,
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role,
        };
    }
}
