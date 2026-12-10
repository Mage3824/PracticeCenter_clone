// Тесты xUnit: BR36 (капча) и суточный сброс счётчика BR35 в AuthService.
// Порядок проверок — окно блокировки, затем капча, затем пароль: отказ или отсутствие капчи не засчитывает попытку и не сверяет пароль; Challenge одноразовый.

using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Services;
using WorkTime.Domain.Rules;
namespace WorkTime.Tests.UnitTests.Services;

public class CaptchaLoginTests
{
    // Сервис с фиксированными часами: середина дня UTC, смещение 0 — суточные границы предсказуемы и не зависят от часовой зоны машины.
    // Необязательные localOffset/utcNow задают московское смещение (+3) и момент после локальной полуночи (BR35: граница дня — локальная дата).
    private static (AuthService Service, InMemoryUserRepository Users, TestCaptchaStore Captchas, FixedTimeProvider Clock)
        CreateManager(TimeSpan? localOffset = null, DateTimeOffset? utcNow = null)
    {
        var users = new InMemoryUserRepository();
        var captchas = new TestCaptchaStore();
        var instant = utcNow ?? new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = localOffset.HasValue
            ? new FixedTimeProvider(instant, localOffset.Value)
            : new FixedTimeProvider(instant);
        var service = new AuthService(users, clock, captchas);

        return (service, users, captchas, clock);
    }

    private static async Task SeedManagerAsync(InMemoryUserRepository users, string password, int failedAttempts, DateTime? lastFailedAt)
    {
        await users.SaveAsync(
            new User
            {
                Id = Guid.NewGuid(),
                Login = "manager",
                PasswordHash = PasswordHasher.Hash(password),
                FullName = "Maria Manager",
                Role = UserRole.Manager,
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
                FailedLoginAttempts = failedAttempts,
                LastFailedLoginAt = lastFailedAt,
            },
            CancellationToken.None);
    }

    [Fact]
    public async Task Login_CaptchaRequiredButMissing_CountsNothingAndSkipsPasswordCheck()
    {
        var ct = CancellationToken.None;
        var (service, users, captchas, _) = CreateManager();
        await SeedManagerAsync(users, "secret", 0, null);

        // Два неверных пароля: со второй попытки BR36 требует капчу.
        await service.LoginAsync("manager", "wrong password", null, null, ct);
        var second = await service.LoginAsync("manager", "wrong password", null, null, ct);
        Assert.True(second.RequiresCaptcha);
        var challengeId = second.CaptchaId;

        var before = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(before);
        Assert.Equal(2, before.FailedLoginAttempts);
        var markedAt = before.LastFailedLoginAt;

        // Верный пароль без капчи всё равно отвергается: она проверяется до пароля.
        var withoutCaptcha = await service.LoginAsync("manager", "secret", null, null, ct);

        Assert.False(withoutCaptcha.IsSuccess);
        Assert.True(withoutCaptcha.RequiresCaptcha);
        Assert.NotEqual(Guid.Empty, withoutCaptcha.CaptchaId);

        var after = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(after);
        Assert.Equal(2, after.FailedLoginAttempts);
        Assert.Equal(markedAt, after.LastFailedLoginAt);

        // Отказ по капче выдал НОВЫЙ Challenge: прежний id уже гашен.
        Assert.NotEqual(challengeId, withoutCaptcha.CaptchaId);
    }

    [Fact]
    public async Task Login_WrongCaptchaAnswer_CountsNothingAndIssuesNewChallenge()
    {
        var ct = CancellationToken.None;
        var (service, users, captchas, _) = CreateManager();
        // Отметка в тех же сутках, что часы сервиса (1 дек. 12:00 UTC): суточный сброс не срабатывает.
        await SeedManagerAsync(users, "secret", 2, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));

        var issued = await service.LoginAsync("manager", "wrong password", null, null, ct);
        Assert.True(issued.RequiresCaptcha);
        var challengeId = issued.CaptchaId;

        var refused = await service.LoginAsync("manager", "secret", challengeId, "ZZZZ", ct);

        Assert.False(refused.IsSuccess);
        Assert.True(refused.RequiresCaptcha);
        Assert.NotEqual(challengeId, refused.CaptchaId);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.Equal(2, stored.FailedLoginAttempts);
    }

    [Fact]
    public async Task Login_ChallengeIsOneTime_ReusedIdIsRejected()
    {
        var ct = CancellationToken.None;
        var (service, users, captchas, _) = CreateManager();
        // Отметка в тех же сутках, что часы сервиса (1 дек. 12:00 UTC): суточный сброс не срабатывает.
        await SeedManagerAsync(users, "secret", 2, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));

        var issued = await service.LoginAsync("manager", "wrong password", null, null, ct);
        var challengeId = issued.CaptchaId;

        // Первая проверка гасит Challenge: попытка засчитывается, выдаётся новый id.
        var first = await service.LoginAsync("manager", "wrong password", challengeId, captchas.Text, ct);
        Assert.False(first.IsSuccess);
        Assert.NotEqual(challengeId, first.CaptchaId);

        var afterFirst = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(afterFirst);
        Assert.Equal(3, afterFirst.FailedLoginAttempts);

        // Повторная проверка того же id отвергается даже с верным ответом и не растит счётчик.
        var reused = await service.LoginAsync("manager", "secret", challengeId, captchas.Text, ct);

        Assert.False(reused.IsSuccess);
        Assert.True(reused.RequiresCaptcha);
        Assert.NotEqual(first.CaptchaId, reused.CaptchaId);

        var afterReuse = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(afterReuse);
        Assert.Equal(3, afterReuse.FailedLoginAttempts);
    }

    [Fact]
    public async Task Login_ValidCaptchaWithWrongPassword_CountsAttemptAndAsksNewChallenge()
    {
        var ct = CancellationToken.None;
        var (service, users, captchas, _) = CreateManager();
        // Отметка в тех же сутках, что часы сервиса (1 дек. 12:00 UTC): суточный сброс не срабатывает.
        await SeedManagerAsync(users, "secret", 2, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));

        var issued = await service.LoginAsync("manager", "wrong password", null, null, ct);

        var attempt = await service.LoginAsync("manager", "wrong password", issued.CaptchaId, captchas.Text, ct);

        Assert.False(attempt.IsSuccess);
        Assert.True(attempt.RequiresCaptcha);
        Assert.Contains("Осталось попыток до блокировки: 2.", attempt.Message);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.Equal(3, stored.FailedLoginAttempts);
        Assert.NotNull(stored.LastFailedLoginAt);
    }

    [Fact]
    public async Task Login_ValidCaptchaWithCorrectPassword_SucceedsAndClearsMarker()
    {
        var ct = CancellationToken.None;
        var (service, users, captchas, _) = CreateManager();
        // Отметка в тех же сутках, что часы сервиса (1 дек. 12:00 UTC): суточный сброс не срабатывает.
        await SeedManagerAsync(users, "secret", 2, new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));

        var issued = await service.LoginAsync("manager", "wrong password", null, null, ct);

        var success = await service.LoginAsync("manager", "secret", issued.CaptchaId, captchas.Text, ct);

        Assert.True(success.IsSuccess);
        Assert.False(success.RequiresCaptcha);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.Equal(0, stored.FailedLoginAttempts);
        Assert.True(stored.LastFailedLoginAt == null);
    }

    [Fact]
    public async Task Login_LastFailureOnPreviousDay_ResetsCounterToSingleAttempt()
    {
        var ct = CancellationToken.None;
        var (service, users, captchas, clock) = CreateManager();

        // Предыдущие сутки (локальная дата сервера уже другая): счётчик 3 должен обнулиться.
        await SeedManagerAsync(users, "secret", 3, clock.GetUtcNow().UtcDateTime.AddDays(-1));

        // BR36: капча требуется, отказ по ней счётчик не трогает.
        var refused = await service.LoginAsync("manager", "wrong password", null, null, ct);
        Assert.True(refused.RequiresCaptcha);

        var attempt = await service.LoginAsync("manager", "wrong password", refused.CaptchaId, captchas.Text, ct);

        Assert.False(attempt.IsSuccess);
        Assert.False(attempt.IsLocked);
        Assert.Equal("Неверный пароль.", attempt.Message);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.Equal(1, stored.FailedLoginAttempts);
        Assert.True(stored.LockedUntil == null);
        Assert.Equal(clock.GetUtcNow().UtcDateTime, stored.LastFailedLoginAt);
    }

    [Fact]
    public async Task Login_TenFailedAttemptsInOneDay_LocksUntilEndOfCalendarDay()
    {
        var ct = CancellationToken.None;
        var (service, users, captchas, clock) = CreateManager();
        await SeedManagerAsync(users, "secret", 0, null);

        AuthResult tenth = null!;
        Guid? captchaId = null;

        // Десять неудач за сутки: окна 15 минут истекают (часы сдвигаются), счётчик накапливается,
        // суточный сброс не срабатывает — локальная дата остаётся той же.
        for (var attempt = 0; attempt < 20; attempt++)
        {
            tenth = await service.LoginAsync("manager", "wrong password", captchaId, captchas.Text, ct);
            captchaId = tenth.CaptchaId == Guid.Empty ? null : tenth.CaptchaId;

            if (tenth.Message.Contains("до конца дня"))
            {
                break;
            }

            if (tenth.IsLocked)
            {
                clock.SetUtcNow(clock.GetUtcNow() + TimeSpan.FromMinutes(16));
            }
        }

        Assert.True(tenth.IsLocked);
        Assert.Contains("до конца дня", tenth.Message);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.True(stored.Locked);
        Assert.Equal(WorkTimeRules.MaxFailedAttempts, stored.FailedLoginAttempts);
        Assert.NotNull(stored.LockedUntil);
        // Граница — конец ЛОКАЛЬНОГО дня: при смещении 0 локальная полночь совпадает с UTC-полуночью.
        Assert.Equal(clock.GetUtcNow().UtcDateTime.Date.AddDays(1), stored.LockedUntil.Value.Date);
        Assert.Equal(TimeSpan.Zero, stored.LockedUntil.Value.TimeOfDay);
    }

    [Fact]
    public async Task Login_LastFailureYesterdayByLocalDate_ResetsCounterWithLocalOffset_BR35()
    {
        // Смещение +3 (Московское время): сейчас по локальным часам — 00:30 1 декабря (21:30 UTC 30 ноября).
        var ct = CancellationToken.None;
        var utcNow = new DateTimeOffset(2026, 11, 30, 21, 30, 0, TimeSpan.Zero);
        var (service, users, captchas, _) = CreateManager(TimeSpan.FromHours(3), utcNow);

        // Вчерашние ЛОКАЛЬНЫЕ сутки: 23:00 30 ноября по локальным часам = 20:00 UTC (хранится в UTC).
        await SeedManagerAsync(users, "secret", 4, new DateTime(2026, 11, 30, 20, 0, 0, DateTimeKind.Utc));

        var issued = await service.LoginAsync("manager", "wrong password", null, null, ct);
        Assert.True(issued.RequiresCaptcha);

        var attempt = await service.LoginAsync("manager", "wrong password", issued.CaptchaId, captchas.Text, ct);

        Assert.False(attempt.IsSuccess);
        Assert.False(attempt.IsLocked);
        Assert.Equal("Неверный пароль.", attempt.Message);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.Equal(1, stored.FailedLoginAttempts);
        Assert.True(stored.LockedUntil == null);
        Assert.Equal(utcNow.UtcDateTime, stored.LastFailedLoginAt);
    }

    [Fact]
    public async Task Login_FailureAfterLocalMidnight_KeepsSameLocalDayCounter_BR35()
    {
        // Тот же локальный день по локальным часам, но UTC-дата — предыдущая (неудача после
        // локальной полуночи): суточный сброс обязан НЕ срабатывать, счётчик растёт до порога 5.
        var ct = CancellationToken.None;
        var utcNow = new DateTimeOffset(2026, 11, 30, 22, 0, 0, TimeSpan.Zero); // локально 01:00 1 декабря
        var (service, users, captchas, _) = CreateManager(TimeSpan.FromHours(3), utcNow);

        await SeedManagerAsync(users, "secret", 4, new DateTime(2026, 11, 30, 21, 30, 0, DateTimeKind.Utc)); // локально 00:30 1 декабря

        var issued = await service.LoginAsync("manager", "wrong password", null, null, ct);
        Assert.True(issued.RequiresCaptcha);

        var attempt = await service.LoginAsync("manager", "wrong password", issued.CaptchaId, captchas.Text, ct);

        Assert.True(attempt.IsLocked);
        Assert.Contains("15 минут", attempt.Message);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.Equal(5, stored.FailedLoginAttempts);
        Assert.Equal(utcNow.UtcDateTime + TimeSpan.FromMinutes(15), stored.LockedUntil);
    }

    [Fact]
    public async Task Login_TenFailedAttemptsInLocalDay_LocksUntilLocalMidnightInUtc_BR35()
    {
        // Десять неудач внутри одного ЛОКАЛЬНОГО дня при смещении +3: блокировка «до конца дня» кончается в локальную полночь 2 декабря (21:00 UTC 1 декабря), а не в 23:59:59 UTC.
        var ct = CancellationToken.None;
        var (service, users, captchas, clock) = CreateManager(TimeSpan.FromHours(3), new DateTimeOffset(2026, 11, 30, 22, 0, 0, TimeSpan.Zero));
        await SeedManagerAsync(users, "secret", 0, null);

        AuthResult tenth = null!;
        Guid? captchaId = null;

        for (var attempt = 0; attempt < 20; attempt++)
        {
            tenth = await service.LoginAsync("manager", "wrong password", captchaId, captchas.Text, ct);
            captchaId = tenth.CaptchaId == Guid.Empty ? null : tenth.CaptchaId;

            if (tenth.Message.Contains("до конца дня"))
            {
                break;
            }

            if (tenth.IsLocked)
            {
                clock.SetUtcNow(clock.GetUtcNow() + TimeSpan.FromMinutes(16));
            }
        }

        Assert.True(tenth.IsLocked);
        Assert.Contains("до конца дня", tenth.Message);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.True(stored.Locked);
        Assert.Equal(WorkTimeRules.MaxFailedAttempts, stored.FailedLoginAttempts);
        Assert.NotNull(stored.LockedUntil);
        Assert.Equal(new DateTime(2026, 12, 1, 21, 0, 0, DateTimeKind.Utc), stored.LockedUntil.Value);
    }
}
