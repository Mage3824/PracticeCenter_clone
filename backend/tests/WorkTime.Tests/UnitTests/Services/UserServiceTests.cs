// Тесты UserService: логика из UsersController — правила BR34, BR20, BR35, BR29/BR30.
// Плюс синтаксический контроль полей: код ошибки лежит в paramName (400 на уровне контрактов).
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class UserServiceTests
{
    [Fact]
    public async Task CreateUserAsync_ValidDraft_StoresHashedPasswordAndLogsCreate()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var users = new InMemoryUserRepository();
        var departments = new InMemoryDepartmentRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new UserService(users, departments, new AuditLogService(auditLogs, TimeProvider.System));

        var departmentId = Guid.NewGuid();
        await departments.SaveAsync(
            new Department { Id = departmentId, Name = "Support" },
            ct);

        // Действие
        var created = await service.CreateUserAsync(
            new CreateUserDraft
            {
                Login = "ivan",
                FullName = "Ivan Petrov",
                Password = "plain-text-password",
                Role = "Employee",
                DepartmentId = departmentId,
            },
            Guid.NewGuid(),
            ct);

        // Проверка
        Assert.True(created.IsActive);
        Assert.True(created.Role == UserRole.Employee);
        Assert.Equal(departmentId, created.DepartmentId);

        var stored = await users.GetByLoginAsync("ivan", ct);
        Assert.True(stored != null);
        Assert.True(stored.PasswordHash != "plain-text-password");
        Assert.False(string.IsNullOrEmpty(stored.PasswordHash));

        var history = new List<AuditLog>(await auditLogs.GetHistoryForEntityAsync(created.Id, ct));
        Assert.Single(history);
        Assert.True(history[0].Action == AuditAction.Create);
        Assert.Equal("User", history[0].EntityType);
        Assert.Equal(created.Id, history[0].EntityId);
    }

    [Fact]
    public async Task CreateUserAsync_MissingLoginThrowsArgumentExceptionWithFieldMissingCode()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var users = new InMemoryUserRepository();
        var departments = new InMemoryDepartmentRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new UserService(users, departments, new AuditLogService(auditLogs, TimeProvider.System));

        var departmentId = Guid.NewGuid();
        await departments.SaveAsync(
            new Department { Id = departmentId, Name = "Support" },
            ct);

        // Действие
        var ex = await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.CreateUserAsync(
                new CreateUserDraft
                {
                    Login = " ",
                    FullName = "Ivan Petrov",
                    Password = "secret",
                    Role = "Employee",
                    DepartmentId = departmentId,
                },
                Guid.NewGuid(),
                ct));

        // Проверка: код 400 лежит в paramName, сообщение называет то же поле.
        Assert.Equal("FIELD_MISSING", ex.ParamName);
        Assert.Contains("login", ex.Message);
        Assert.Empty(await users.GetAllAsync(ct));
    }

    [Fact]
    public async Task DeleteUserAsync_LastActiveAdminThrowsBusinessRuleException()
    {
        // Подготовка: единственный активный администратор и один сотрудник.
        var ct = CancellationToken.None;

        var users = new InMemoryUserRepository();
        var departments = new InMemoryDepartmentRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new UserService(users, departments, new AuditLogService(auditLogs, TimeProvider.System));

        var departmentId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        await users.SaveAsync(
            new User
            {
                Id = adminId,
                Login = "admin",
                FullName = "Admin",
                Role = UserRole.Admin,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);
        await users.SaveAsync(
            new User
            {
                Id = Guid.NewGuid(),
                Login = "ivan",
                FullName = "Ivan Petrov",
                Role = UserRole.Employee,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        // Действие
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.DeleteUserAsync(adminId, Guid.NewGuid(), ct));

        // Проверка: администратор остался в хранилище, журнал не тронут.
        Assert.Equal("BR20", ex.Code);
        Assert.True(await users.GetByIdAsync(adminId, ct) != null);
        Assert.Empty(await auditLogs.GetHistoryForEntityAsync(adminId, ct));
    }

    [Fact]
    public async Task UnlockUserAsync_LockedAccountClearsLockAndLogsUnlock()
    {
        // Подготовка: учётная запись заблокирована после пяти неверных попыток.
        var ct = CancellationToken.None;

        var users = new InMemoryUserRepository();
        var departments = new InMemoryDepartmentRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new UserService(users, departments, new AuditLogService(auditLogs, TimeProvider.System));

        var userId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = userId,
                Login = "ivan",
                FullName = "Ivan Petrov",
                Role = UserRole.Manager,
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
                FailedLoginAttempts = 5,
                Locked = true,
                LockedUntil = DateTime.UtcNow.AddMinutes(15),
            },
            ct);

        // Действие
        var unlocked = await service.UnlockUserAsync(userId, Guid.NewGuid(), ct);

        // Проверка
        Assert.False(unlocked.Locked);
        Assert.True(unlocked.LockedUntil == null);
        Assert.Equal(0, unlocked.FailedLoginAttempts);

        var history = new List<AuditLog>(await auditLogs.GetHistoryForEntityAsync(userId, ct));
        Assert.Single(history);
        Assert.True(history[0].Action == AuditAction.Update);
        // 4.1: старое/новое значение — JSON-снапшот вместо текстовой сводки (BR35 разблокировка).
        Assert.StartsWith("{", (history[0].OldValue ?? string.Empty));
        Assert.Contains("\"locked\":false", (history[0].NewValue ?? string.Empty));
    }

    [Fact]
    public async Task UserList_ManagerWithoutDepartment_ReturnsEmptyList_Audits33()
    {
        // Аудит 3.3 (BR19): менеджер без отдела получает 200 с пустым списком, а не исключение.
        // Сценарий идёт на фикстурах в памяти, а не на HTTP-стенде: база не хранит аккаунт без отдела.
        var ct = CancellationToken.None;
        var users = new InMemoryUserRepository();
        var service = new UserService(users, new InMemoryDepartmentRepository(), new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System));

        var managerId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = managerId,
                Login = "nodept.list.manager",
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Manager Without Department For List",
                Role = UserRole.Manager,
                DepartmentId = Guid.Empty,
                IsActive = true,
            },
            ct);

        var found = await service.ListUsersAsync(new ActorContext { Id = managerId, Role = UserRole.Manager, DepartmentId = Guid.Empty }, null, false, ct);
        Assert.Empty(found);
    }
}
