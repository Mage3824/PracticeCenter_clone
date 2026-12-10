// Эндпоинт 1 из api-contracts.md: POST /api/auth/login.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using WorkTime.Api.Configuration;
using WorkTime.Api.Contracts;
using WorkTime.Api.Contracts.Mapping;
using WorkTime.Api.Contracts.Validators;
using WorkTime.Api.Extensions;
using WorkTime.Api.Middleware;
using WorkTime.Api.Security;
using WorkTime.Application.Services;
using WorkTime.Domain.Exceptions;

namespace WorkTime.Api.Controllers;

/// <summary>Вход в систему — единственный эндпоинт, работающий без токена. Неудачный вход это данные, а не ошибка: блокировка (BR35), обратный отсчёт попыток и требование капчи (BR36) возвращаются флагами в ответе 200.</summary>
/// <returns></returns>
[ApiController]
[Route("api/auth")]
public class AuthController : Microsoft.AspNetCore.Mvc.ControllerBase
{
    private readonly AuthService _authService;

    private readonly TokenService _tokenService;

    private readonly RequestContextProvider _requestContext;

    private readonly UserActivityTracker _activity;

    /// <summary>Контроллер входа: сервис аутентификации и выпуск токена доступа.</summary>
    /// <param name="authService">Сервис аутентификации.</param>
    /// <param name="tokenService">Выпуск токенов доступа.</param>
    /// <param name="requestContext">Контекст текущего запроса с ролью и субъектом.</param>
    /// <param name="activity">Отметка активности сотрудника после входа.</param>
    /// <returns></returns>
    public AuthController(
        AuthService authService,
        TokenService tokenService,
        RequestContextProvider requestContext,
        UserActivityTracker activity)
    {
        _authService = authService;
        _tokenService = tokenService;
        _requestContext = requestContext;
        _activity = activity;
    }

    // Политика «login-rate-limit» из AuthConfigurationExtensions.cs
    /// <summary>Проверяет логин и пароль. Ответ 200 с LoginWire: флаги блокировки и капчи вместо ошибок; 400 на нечитаемое тело; 429 на превышение лимита входов. При успехе ответ несёт идентификатор учётной записи, accessToken и expiresIn — субъект токена это Guid пользователя.</summary>
    /// <param name="payload">Проводный запрос входа: логин, пароль и — начиная со 2-й неудачи — ответ на капчу (BR36).</param>
    /// <returns>200 с LoginWire: токен и срок жизни заполнены только при успешном входе, флаги блокировки и капчи — всегда, пара captchaId и captchaImage — только когда капча выдана.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Учётная запись с таким логином не найдена.</exception>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthConfigurationExtensions.LoginRateLimitPolicy)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(LoginWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(LoginRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();

        RequestParsers.RequireText(payload.Login, "login");
        RequestParsers.RequireText(payload.Password, "password");

        // Невалидный captchaId читается как «капча не пришла».
        Guid? captchaId = Guid.TryParse(payload.CaptchaId, out var parsedCaptchaId) ? parsedCaptchaId : null;
        var result = await _authService.LoginAsync(
            payload.Login!, payload.Password!, captchaId, payload.CaptchaAnswer, cancellationToken);

        // BR36: клиент получает идентификатор капчи и её картинку; текст ответа наружу не идёт.
        var challengeId = result.CaptchaId == Guid.Empty ? null : result.CaptchaId.ToString("D");
        var challengeImage = result.CaptchaText.Length == 0
            ? null
            : CaptchaImage.RenderDataUri(result.CaptchaText);

        if (!result.IsSuccess)
        {
            return Ok(WireConversion.FromAuthResult(result, null, 0, challengeId, challengeImage));
        }

        // Успех без личности — EntityNotFoundException «User» (404).
        if (result.UserId == Guid.Empty)
        {
            throw new EntityNotFoundException(Guid.Empty, "User");
        }

        // BR32 (правка аудита): успешный вход восстанавливает базовый момент активности,
        // иначе просроченная запись блокировала бы сессию навсегда.
        _activity.RecordActivity(result.UserId.ToString(), DateTime.UtcNow);

        var accessToken = await _tokenService.IssueAccessToken(result.UserId, result.Role, payload.Login!, cancellationToken);
        var expiresIn = _tokenService.GetExpiresInSeconds();

        return Ok(WireConversion.FromAuthResult(result, accessToken, expiresIn, challengeId, challengeImage));
    }
}

