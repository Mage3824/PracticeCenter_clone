// xUnit-тесты AuthService (src/WorkTime.Application/Services/AuthService.cs): BR35 — блокировка на 15 мин.
// после пяти неверных паролей и BR36 — CAPTCHA со второй попытки; оба правила только для админов и менеджеров.

using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class AuthServiceTests
{
    [Fact]
    public async Task Login_CaptchaRequiredFromSecondWrongPasswordOn()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var users = new InMemoryUserRepository();
        var captchas = new TestCaptchaStore();
        var service = new AuthService(users, new FixedTimeProvider(DateTimeOffset.UtcNow), captchas);

        var managerId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = managerId,
                Login = "manager",
                // BR34: хеш вместо открытого пароля; "secret" — сам пароль при сверке входа.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Maria Manager",
                Role = UserRole.Manager,
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        // Действие: BR36 — два неверных пароля подряд; вторая попытка CAPTCHA не несёт.
        var firstAttempt = await service.LoginAsync("manager", "wrong password", null, null, ct);
        var secondAttempt = await service.LoginAsync("manager", "wrong password", null, null, ct);

        // Проверка: отсчёт начинается со второго неверного входа, блокировки ещё нет.
        Assert.False(firstAttempt.IsSuccess);
        Assert.False(firstAttempt.RequiresCaptcha);
        Assert.False(firstAttempt.IsLocked);

        Assert.False(secondAttempt.IsSuccess);
        Assert.True(secondAttempt.RequiresCaptcha);
        Assert.False(secondAttempt.IsLocked);
        Assert.NotEqual(Guid.Empty, secondAttempt.CaptchaId);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.Equal(2, stored.FailedLoginAttempts);
    }

    [Fact]
    public async Task Login_FifthWrongPasswordLocksAccountForFifteenMinutes()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var users = new InMemoryUserRepository();
        var captchas = new TestCaptchaStore();
        var clock = new FixedTimeProvider(DateTimeOffset.UtcNow);
        var service = new AuthService(users, clock, captchas);

        var adminId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = adminId,
                Login = "admin",
                // BR34: хеш вместо открытого пароля; "secret" — сам пароль при сверке входа.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Ada Administrator",
                Role = UserRole.Admin,
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        // Действие: BR35 — пять неверных паролей подряд. Со 2-й попытки BR36 требует CAPTCHA,
        // поэтому каждая следующая попытка несёт ответ на challenge из предыдущего ответа.
        AuthResult fifthAttempt = null!;
        Guid? captchaId = null;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            fifthAttempt = await service.LoginAsync("admin", "wrong password", captchaId, captchas.Text, ct);
            captchaId = fifthAttempt.CaptchaId == Guid.Empty ? captchaId : fifthAttempt.CaptchaId;
        }

        // Проверка: аккаунт заблокирован и окно блокировки возвращается наружу.
        Assert.False(fifthAttempt.IsSuccess);
        Assert.True(fifthAttempt.IsLocked);
        Assert.True(fifthAttempt.LockedUntil != null);
        Assert.False(fifthAttempt.RequiresCaptcha);
        Assert.Contains("Осталось 15 мин.", fifthAttempt.Message);

        var storedAfterLock = await users.GetByLoginAsync("admin", ct);
        Assert.NotNull(storedAfterLock);
        Assert.Equal(5, storedAfterLock.FailedLoginAttempts);
        Assert.True(storedAfterLock.LockedUntil != null);

        // Пока блокировка действует, даже верный пароль не входит и
        // счётчик неудачных попыток не увеличивается; текст несёт остаток окна.
        var attemptInsideLock = await service.LoginAsync("admin", "secret", null, null, ct);

        Assert.False(attemptInsideLock.IsSuccess);
        Assert.True(attemptInsideLock.IsLocked);
        Assert.Contains("Повторите через 15 мин.", attemptInsideLock.Message);

        var storedAfterBlockedAttempt = await users.GetByLoginAsync("admin", ct);
        Assert.NotNull(storedAfterBlockedAttempt);
        Assert.Equal(5, storedAfterBlockedAttempt.FailedLoginAttempts);
    }

    [Fact]
    public async Task Login_EmployeeIsNeverLockedOrAskedForCaptcha()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var users = new InMemoryUserRepository();
        var captchas = new TestCaptchaStore();
        var service = new AuthService(users, new FixedTimeProvider(DateTimeOffset.UtcNow), captchas);

        var employeeId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = employeeId,
                Login = "ivan",
                // BR34: хеш вместо открытого пароля; "secret" — сам пароль при сверке входа.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Ivan Petrov",
                Role = UserRole.Employee,
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        // Действие: BR35/BR36 действуют только для менеджеров и администраторов, поэтому пять неверных
        // паролей для employee не должны дать ни блокировки, ни CAPTCHA.
        AuthResult fifthAttempt = null!;
        for (var attempt = 0; attempt < 5; attempt++)
        {
            fifthAttempt = await service.LoginAsync("ivan", "wrong password", null, null, ct);
        }

        // Проверка
        Assert.False(fifthAttempt.IsSuccess);
        Assert.False(fifthAttempt.IsLocked);
        Assert.False(fifthAttempt.RequiresCaptcha);
        Assert.True(fifthAttempt.LockedUntil == null);

        var stored = await users.GetByLoginAsync("ivan", ct);
        Assert.NotNull(stored);
        Assert.Equal(5, stored.FailedLoginAttempts);
        Assert.False(stored.Locked);
        Assert.True(stored.LockedUntil == null);
        Assert.True(fifthAttempt.CaptchaId == Guid.Empty);
        Assert.Equal(0, captchas.IssuedCount);
    }

    [Fact]
    public async Task Login_SuccessfulLoginResetsFailuresAndLockState()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var users = new InMemoryUserRepository();
        var captchas = new TestCaptchaStore();
        var service = new AuthService(users, new FixedTimeProvider(DateTimeOffset.UtcNow), captchas);

        var managerId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = managerId,
                Login = "manager",
                // BR34: хеш вместо открытого пароля; "secret" — сам пароль при сверке входа.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Maria Manager",
                Role = UserRole.Manager,
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        // Сначала два неверных пароля (отсчёт CAPTCHA), затем верный — уже с CAPTCHA (BR36).
        AuthResult secondAttempt = null!;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            secondAttempt = await service.LoginAsync("manager", "wrong password", null, null, ct);
        }

        // Действие
        var successful = await service.LoginAsync(
            "manager", "secret", secondAttempt!.CaptchaId, captchas.Text, ct);

        // Проверка: счётчик неудач, состояние блокировки и отметка последней неудачи сброшены.
        Assert.True(successful.IsSuccess);
        Assert.False(successful.IsLocked);
        Assert.False(successful.RequiresCaptcha);

        var stored = await users.GetByLoginAsync("manager", ct);
        Assert.NotNull(stored);
        Assert.Equal(0, stored.FailedLoginAttempts);
        Assert.False(stored.Locked);
        Assert.True(stored.LockedUntil == null);
        Assert.True(stored.LastFailedLoginAt == null);
    }
}
