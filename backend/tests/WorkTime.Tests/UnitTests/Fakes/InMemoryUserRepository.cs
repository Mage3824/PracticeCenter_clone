// Только для тестов: не входит в поставку. Реализация IUserRepository на словарях в памяти.
// Хранилище — обычный словарь по Guid Id; каждый метод завершается синхронно.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryUserRepository : IUserRepository
{
    private readonly Dictionary<Guid, User> _users = new();

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _users.TryGetValue(id, out var user);
        return Task.FromResult(user);
    }

    // Id для загрузки берутся из ключей "ids" (значения Guid в этой карте не используются).
    // Запрошенный Id, которого нет в хранилище, просто отсутствует в результате.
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

    // Активные пользователи, у которых Login или FullName содержит "name" (без учёта регистра), словарь по Login.
    public Task<Dictionary<string, User>> GetActiveByNameAsync(string name, CancellationToken cancellationToken)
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

    // Точное совпадение login (без учёта регистра), не поиск подстроки. Возвращает и деактивированные
    // (BR24), и заблокированные (BR35) аккаунты — AuthService сообщает о них вместо «нет такого login».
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

    // Строки BR16: активные пользователи одного отдела. Guid.Empty означает «все активные
    // в системе», поэтому сервису никогда не передают список Id пользователей.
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

    // Все учётные записи, включая деактивированные (совпадает с производственным репозиторием).
    public Task<IEnumerable<User>> GetAllAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IEnumerable<User>>(new List<User>(_users.Values));
    }

    public Task SaveAsync(User user, CancellationToken cancellationToken)
    {
        _users[user.Id] = user;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _users.Remove(id);
        return Task.CompletedTask;
    }
}
