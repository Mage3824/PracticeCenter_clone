// Сервис входа пользователя: BR35 блокирует учётную запись после 5 неверных паролей подряд на
// 15 минут и до конца дня после дневного порога, BR36 требует CAPTCHA начиная со 2-го пароля.
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Rules;
namespace WorkTime.Application.Services;

/// <summary>
/// Обработчик входа: проверяет учётные данные, считает неверные пароли и применяет правила
/// блокировки для руководителей и администраторов (BR35, BR36). Неудачный вход — данные, не исключение.
/// </summary>
/// <returns></returns>
public class AuthService
{
    // BR35: число неверных паролей подряд, запускающее временную блокировку на 15 минут.
    private const int MaxWrongPasswordsForManagersAndAdmins = 5;

    private readonly IUserRepository _users;

    private readonly TimeProvider _time;

    private readonly ICaptchaStore _captchas;

    private static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Строит сервис поверх хранилища аккаунтов, часов «сейчас» и хранилища одноразовых CAPTCHA-заданий.
    /// </summary>
    /// <param name="users">Хранилище аккаунтов.</param>
    /// <param name="timeProvider">Источник «сейчас»: окно блокировки считается по UTC, суточная граница счётчика — по локальной дате сервера.</param>
    /// <param name="captchas">Хранилище одноразовых CAPTCHA-заданий (BR36).</param>
    /// <returns></returns>
    public AuthService(IUserRepository users, TimeProvider timeProvider, ICaptchaStore captchas)
    {
        _users = users;
        _time = timeProvider;
        _captchas = captchas;
    }

    /// <summary>
    /// Проверяет логин и пароль и — когда её требует BR36 — CAPTCHA, затем возвращает состояние для интерфейса.
    /// </summary>
    /// <param name="login">Логин для точного совпадения.</param>
    /// <param name="password">Открытый пароль, проверяемый против сохранённого хеша (BR34).</param>
    /// <param name="captchaId">Идентификатор CAPTCHA-задания из предыдущего ответа; null — CAPTCHA не пришла.</param>
    /// <param name="captchaAnswer">Ответ на CAPTCHA-задание; null — CAPTCHA не пришла.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <returns>Флаг успеха, флаги CAPTCHA и блокировки, текст уведомления, личность и выданное CAPTCHA-задание (его текст наружу не идёт).</returns>
    /// <remarks>
    /// Порядок проверок: окно блокировки (BR35), затем CAPTCHA (BR36) и только потом пароль (BR34).
    /// Отказ или отсутствие CAPTCHA не увеличивает счётчик и не сверяет пароль: иначе бот
    /// заблокировал бы менеджера чужими CAPTCHA-заданиями.
    /// </remarks>
    public async Task<AuthResult> LoginAsync(
        string login,
        string password,
        Guid? captchaId,
        string? captchaAnswer,
        CancellationToken cancellationToken)
    {
        var user = await _users.GetByLoginAsync(login, cancellationToken);
        if (user == null)
        {
            return new AuthResult
            {
                IsSuccess = false,
                RequiresCaptcha = false,
                IsLocked = false,
                Message = "Аккаунта с таким логином нет.",
                LockedUntil = null,
            };
        }

        // BR24: деактивированная учётная запись сохраняет данные, но доступ блокируется.
        if (!user.IsActive)
        {
            return new AuthResult
            {
                IsSuccess = false,
                RequiresCaptcha = false,
                IsLocked = true,
                Message = "Доступ к системе для этого аккаунта заблокирован.",
                LockedUntil = null,
            };
        }

        // Единый источник «сейчас» — TimeProvider: метки LastFailedLoginAt и LockedUntil пишутся в БД как
        // UTC и сравниваются с теми же часами, суточная граница счётчика — по локальной дате сервера.
        var now = _time.GetUtcNow().UtcDateTime;
        var today = LocalDateOf(now);

        // Учётная запись всё ещё внутри окна блокировки (BR35: 15 минут либо до конца дня
        // после WorkTimeRules.MaxFailedAttempts неверных паролей). Счётчик внутри окна не растёт.
        if (user.LockedUntil != null && now < user.LockedUntil)
        {
            return new AuthResult
            {
                IsSuccess = false,
                RequiresCaptcha = false,
                IsLocked = true,
                Message = "Аккаунт заблокирован. Повторите через " + MinutesUntil(user.LockedUntil.Value, now) + " мин.",
                LockedUntil = user.LockedUntil,
            };
        }

        var lockRulesApply = user.Role == UserRole.Admin || user.Role == UserRole.Manager;

        // BR36: начиная с WorkTimeRules.CaptchaThreshold каждая попытка обязана нести CAPTCHA; проверка идёт
        // ДО сверки пароля, отвергнутая CAPTCHA даёт новое задание в том же ответе и не трогает счётчик.
        var issuedCaptchaId = Guid.Empty;
        var issuedCaptchaText = string.Empty;

        if (lockRulesApply && user.FailedLoginAttempts >= WorkTimeRules.CaptchaThreshold)
        {
            var captchaOk = await _captchas.ValidateAsync(captchaId ?? Guid.Empty, captchaAnswer, cancellationToken);

            if (!captchaOk)
            {
                var challenge = await _captchas.IssueAsync(cancellationToken);

                return new AuthResult
                {
                    IsSuccess = false,
                    RequiresCaptcha = true,
                    IsLocked = false,
                    Message = CaptchaPrompt(user.FailedLoginAttempts),
                    LockedUntil = null,
                    CaptchaId = challenge.Id,
                    CaptchaText = challenge.ChallengeText,
                };
            }
        }

        if (MatchesPassword(user, password))
        {
            // Аудит 3.2/3.3: мьютекс и блокирующий вызов асинхронной операции убраны, счётчик сбрасывается асинхронно.
            user.FailedLoginAttempts = 0;
            user.Locked = false;
            user.LockedUntil = null;
            user.LastFailedLoginAt = null;
            await _users.SaveAsync(user, cancellationToken);

            return new AuthResult
            {
                IsSuccess = true,
                RequiresCaptcha = false,
                IsLocked = false,
                Message = string.Empty,
                LockedUntil = null,
                UserId = user.Id,
                Role = user.Role,
            };
        }

        // Неверный пароль: засчитать попытку и применить BR35/BR36 только для руководителей
        // и администраторов.
        var requiresCaptcha = false;
        var isLocked = false;
        DateTime? lockedUntil = null;
        string message;

        // BR35 «за сутки»: последняя неудача в других сутках обнуляет счётчик перед новой попыткой.
        // Отметка хранится в UTC, поэтому её дата берётся в локальном времени (LocalDateOf).
        if (user.LastFailedLoginAt.HasValue && LocalDateOf(user.LastFailedLoginAt.Value) != today)
        {
            user.FailedLoginAttempts = 0;
        }

        // Аудит 3.2/3.3: мьютекс и блокирующий вызов асинхронной операции убраны; счётчик и блокировка
        // правятся тем же асинхронным путём вызова, бизнес-правила BR35/BR36 не меняются.
        user.FailedLoginAttempts = user.FailedLoginAttempts + 1;
        user.LastFailedLoginAt = now;

        if (lockRulesApply && user.FailedLoginAttempts >= WorkTimeRules.MaxFailedAttempts)
        {
            // BR35: блокировка до конца дня; досрочно разблокирует только администратор
            // (user.Locked остаётся true).
            user.Locked = true;
            lockedUntil = EndOfLocalDayAsUtc(now);
            user.LockedUntil = lockedUntil;
            isLocked = true;
            message = "Аккаунт заблокирован до конца дня. Разблокировать может только администратор.";
        }
        else if (lockRulesApply && user.FailedLoginAttempts >= MaxWrongPasswordsForManagersAndAdmins)
        {
            // BR35: блокировка на 15 минут.
            lockedUntil = now + LockDuration;
            user.LockedUntil = lockedUntil;
            isLocked = true;
            message = "Аккаунт заблокирован на 15 минут. Осталось " + MinutesUntil(lockedUntil.Value, now) + " мин.";
        }
        else if (lockRulesApply && user.FailedLoginAttempts >= WorkTimeRules.CaptchaThreshold)
        {
            // BR36 плюс уведомление BR35 с отсчётом, начиная со 2-го неверного пароля:
            // следующая попытка обязана нести новое CAPTCHA-задание.
            requiresCaptcha = true;
            var challenge = await _captchas.IssueAsync(cancellationToken);
            issuedCaptchaId = challenge.Id;
            issuedCaptchaText = challenge.ChallengeText;
            message = "Неверный пароль. " + CaptchaPrompt(user.FailedLoginAttempts);
        }
        else
        {
            message = "Неверный пароль.";
        }

        await _users.SaveAsync(user, cancellationToken);

        return new AuthResult
        {
            IsSuccess = false,
            RequiresCaptcha = requiresCaptcha,
            IsLocked = isLocked,
            Message = message,
            LockedUntil = lockedUntil,
            CaptchaId = issuedCaptchaId,
            CaptchaText = issuedCaptchaText,
        };
    }

    // BR34: пароли хранятся хешем, поэтому сравнение идёт с сохранённым хешем
    // (PasswordHasher) и выполняется за постоянное время.
    private static bool MatchesPassword(User user, string password)
    {
        return PasswordHasher.Verify(password, user.PasswordHash);
    }

    // Обратный отсчёт до момента блокировки в минутах (округление вверх, минимум 1).
    private static int MinutesUntil(DateTime until, DateTime now)
    {
        var minutes = (int)Math.Ceiling((until - now).TotalMinutes);
        return minutes < 1 ? 1 : minutes;
    }

    // BR36: текст запроса CAPTCHA с отсчётом попыток до блокировки (BR35, порог 5).
    private static string CaptchaPrompt(int failedAttempts)
    {
        var remaining = MaxWrongPasswordsForManagersAndAdmins - failedAttempts;

        return remaining > 0
            ? "Требуется CAPTCHA. Осталось попыток до блокировки: " + remaining + "."
            : "Требуется CAPTCHA. Следующий неверный пароль заблокирует аккаунт.";
    }

    // Смещение локального времени сервера относительно UTC, которое даёт TimeProvider. У DateTimeOffset
    // дата и время хранятся как локальные, поэтому смещение берётся из Offset.
    private TimeSpan LocalOffset() => _time.GetUtcNow().Offset;

    // Дата момента в локальном времени сервера: отметки (LastFailedLoginAt, LockedUntil) хранятся в UTC,
    // а суточная граница BR35 — локальная дата сервера: UTC-момент сдвигается смещением TimeProvider.
    private DateTime LocalDateOf(DateTime utcMoment) => (utcMoment + LocalOffset()).Date;

    // Конец ЛОКАЛЬНОГО календарного дня (локальная полночь следующего дня) как UTC-момент для
    // колонки LockedUntil: хранение остаётся UTC, граница — локальная.
    private DateTime EndOfLocalDayAsUtc(DateTime utcMoment)
    {
        var offset = LocalOffset();

        return (utcMoment + offset).Date.AddDays(1) - offset;
    }
}
