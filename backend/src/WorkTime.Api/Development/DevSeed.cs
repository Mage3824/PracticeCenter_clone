// Сид заполняет базу однократно при старте хоста: только в режиме разработки и только если она пуста.
// Порядок записи диктуется контрактом внешних ключей schema.sql, идемпотентность держат детерминированные идентификаторы.
using WorkTime.Application.Common;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;

namespace WorkTime.Api.Development;

/// <summary>Заполнение данных для локального запуска и быстрой проверки сценариев: подразделение и три роли.</summary>
public static class DevDataSeeder
{

    /// <summary>Логин администратора для локального запуска.</summary>
    public const string AdminLogin = "admin";
    /// <summary>Логин руководителя для локального запуска.</summary>
    public const string ManagerLogin = "manager";
    /// <summary>Логин сотрудника для локального запуска.</summary>
    public const string EmployeeLogin = "employee";

    /// <summary>Пароль администратора — только для локального запуска, не для боевого окружения.</summary>
    public const string AdminPassword = "admin-password-1";
    /// <summary>Пароль руководителя — только для локального запуска, не для боевого окружения.</summary>
    public const string ManagerPassword = "manager-password-1";
    /// <summary>Пароль сотрудника — только для локального запуска, не для боевого окружения.</summary>
    public const string EmployeePassword = "employee-password-1";

    /// <summary>Фиксированный идентификатор подразделения: на него ссылается быстрая проверка сценариев, а не случайные Guid.</summary>
    public static readonly Guid DepartmentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    /// <summary>Фиксированный идентификатор администратора.</summary>
    public static readonly Guid AdminId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    /// <summary>Фиксированный идентификатор руководителя.</summary>
    public static readonly Guid ManagerId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    /// <summary>Фиксированный идентификатор сотрудника.</summary>
    public static readonly Guid EmployeeId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    /// <summary>Заполняет подразделение и три роли; идемпотентно: если в хранилище уже есть пользователи, ничего не добавляется.</summary>
    /// <param name="users">Репозиторий учётных записей.</param>
    /// <param name="departments">Репозиторий подразделений.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Подразделение и три роли, записанные один раз: повторный вызов ничего не добавляет.</returns>
    public static async Task SeedAsync(
        IUserRepository users,
        IDepartmentRepository departments,
        CancellationToken cancellationToken)
    {
        if (users == null || departments == null)
        {
            return;
        }

        if ((await users.GetAllAsync(cancellationToken)).Any())
        {
            return;
        }

        await departments.SaveAsync(
            new Department { Id = DepartmentId, Name = "Плановый отдел", ParentId = null },
            cancellationToken);

        await users.SaveAsync(
            NewUser(AdminId, AdminLogin, AdminPassword, "Администратор системы", UserRole.Admin),
            cancellationToken);

        await users.SaveAsync(
            NewUser(ManagerId, ManagerLogin, ManagerPassword, "Руководитель отдела", UserRole.Manager),
            cancellationToken);

        await users.SaveAsync(
            NewUser(EmployeeId, EmployeeLogin, EmployeePassword, "Иван Петров", UserRole.Employee),
            cancellationToken);
    }

    private static User NewUser(Guid id, string login, string password, string fullName, UserRole role)
    {
        return new User
        {
            Id = id,
            Login = login,
            PasswordHash = PasswordHasher.Hash(password),
            FullName = fullName,
            Role = role,
            DepartmentId = DepartmentId,
            IsActive = true,
            FailedLoginAttempts = 0,
            Locked = false,
            LockedUntil = null,
        };
    }
}
