// Тестовые репозитории «в памяти» — эталонное поведение контракта для модульных тестов, не производственная связка WorkTime.Api.
// Живут в WorkTime.Tests.Infrastructure, чтобы не спорить с одноимёнными InMemory*Repository из WorkTime.Tests.UnitTests.Fakes.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.Infrastructure;

/// <summary>
/// Реализация <see cref="IUserRepository"/> «в памяти»: учётные записи лежат в обычном
/// словаре по Id, поэтому весь API работает без базы данных.
/// </summary>
public class InMemoryUserRepository : IUserRepository
{
    private readonly Dictionary<Guid, User> _users = new();

    /// <summary>Учётная запись по Id; null, если пользователя нет.</summary>
    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _users.TryGetValue(id, out var user);
        return Task.FromResult(user);
    }

    /// <summary>Пользователи по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
    public Task<Dictionary<Guid, User>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, User>();

        foreach (var id in ids.Keys)
        {
            _users.TryGetValue(id, out var user);
            if (user != null)
            {
                result[user.Id] = user;
            }
        }

        return Task.FromResult(result);
    }

    /// <summary>Активные пользователи, у которых Login или FullName содержит "name" (без учёта регистра), словарь по Login.</summary>
    public Task<Dictionary<String, User>> GetActiveByNameAsync(String name, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, User>();
        var needle = name.ToLower();

        foreach (var entry in _users)
        {
            var user = entry.Value;
            if (!user.IsActive)
            {
                continue;
            }

            if (user.Login.ToLower().Contains(needle) || user.FullName.ToLower().Contains(needle))
            {
                result[user.Login] = user;
            }
        }

        return Task.FromResult(result);
    }

    /// <summary>Точное совпадение с Login (без учёта регистра). Деактивированные возвращаются тоже, чтобы AuthService сообщил о блокировке или заблокированной учётной записи вместо «нет такого Login» (BR24, BR35).</summary>
    public Task<User?> GetByLoginAsync(string login, CancellationToken cancellationToken)
    {
        var needle = login.ToLower();

        foreach (var entry in _users)
        {
            if (entry.Value.Login.ToLower() == needle)
            {
                return Task.FromResult<User?>(entry.Value);
            }
        }

        return Task.FromResult((User?)null);
    }

    /// <summary>Строки BR16: активные пользователи одного отдела. Guid.Empty — все активные в системе.</summary>
    public async Task<IEnumerable<User>> GetActiveEmployeesInDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var result = new List<User>();

        foreach (var entry in _users)
        {
            var user = entry.Value;
            if (!user.IsActive)
            {
                continue;
            }

            if (departmentId != Guid.Empty && user.DepartmentId != departmentId)
            {
                continue;
            }

            result.Add(user);
        }

        return result;
    }

    /// <summary>Все учётные записи, включая деактивированные (BR24, защита BR20 для последнего активного администратора).</summary>
    public Task<IEnumerable<User>> GetAllAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IEnumerable<User>>(new List<User>(_users.Values));
    }

    /// <summary>Добавляет пользователя или заменяет сохранённого по его Id.</summary>
    public Task SaveAsync(User user, CancellationToken cancellationToken)
    {
        _users[user.Id] = user;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет пользователя по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _users.Remove(id);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Реализация <see cref="IDepartmentRepository"/> «в памяти»: отделы лежат в обычном словаре
/// по Id; связь с родителем несёт сама сущность.
/// </summary>
public class InMemoryDepartmentRepository : IDepartmentRepository
{
    private readonly Dictionary<Guid, Department> _departments = new();

    /// <summary>Отдел по Id; null, если отдела нет.</summary>
    public Task<Department?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _departments.TryGetValue(id, out var department);
        return Task.FromResult(department);
    }

    /// <summary>Отделы по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
    public Task<Dictionary<Guid, Department>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Department>();

        foreach (var id in ids.Keys)
        {
            _departments.TryGetValue(id, out var department);
            if (department != null)
            {
                result[department.Id] = department;
            }
        }

        return Task.FromResult(result);
    }

    /// <summary>Отделы, непосредственно вложенные в указанный родительский (обход иерархии для группировки BR16/BR19).</summary>
    public async Task<IEnumerable<Department>> GetChildrenOfAsync(Guid parentId, CancellationToken cancellationToken)
    {
        var result = new List<Department>();

        foreach (var entry in _departments)
        {
            var department = entry.Value;
            if (department.ParentId != null && department.ParentId == parentId)
            {
                result.Add(department);
            }
        }

        return result;
    }

    /// <summary>Все отделы, включая верхний уровень.</summary>
    public Task<IEnumerable<Department>> GetAllAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IEnumerable<Department>>(new List<Department>(_departments.Values));
    }

    /// <summary>Добавляет отдел или заменяет сохранённый по его Id.</summary>
    public Task SaveAsync(Department department, CancellationToken cancellationToken)
    {
        _departments[department.Id] = department;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет отдел по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _departments.Remove(id);
        return Task.CompletedTask;
    }
}
