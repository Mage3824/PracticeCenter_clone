// Только для тестов: не входит в поставку. Обёртка InMemoryUserRepository, которая считает обращения GetByIdAsync
// и проверяет бюджет чтений на одну мутацию: цель и вызывающий — по одному обращению, переиспользованный не читается.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class CountingUserRepository : IUserRepository
{
    private readonly InMemoryUserRepository _inner;

    public CountingUserRepository(InMemoryUserRepository inner)
    {
        _inner = inner;
    }

    // Счётчик чтений по id; остальные методы не считаются — проверка BR23.1 читает только по id.
    public int Reads { get; private set; }

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        Reads++;
        return _inner.GetByIdAsync(id, cancellationToken);
    }

    public Task<Dictionary<Guid, User>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
        => _inner.GetAllByIdsAsync(ids, cancellationToken);

    public Task<Dictionary<string, User>> GetActiveByNameAsync(
        string name,
        CancellationToken cancellationToken)
        => _inner.GetActiveByNameAsync(name, cancellationToken);

    public Task<User?> GetByLoginAsync(string login, CancellationToken cancellationToken)
        => _inner.GetByLoginAsync(login, cancellationToken);

    public Task<IEnumerable<User>> GetActiveEmployeesInDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
        => _inner.GetActiveEmployeesInDepartmentAsync(departmentId, cancellationToken);

    public Task<IEnumerable<User>> GetAllAsync(CancellationToken cancellationToken)
        => _inner.GetAllAsync(cancellationToken);

    public Task SaveAsync(User user, CancellationToken cancellationToken)
        => _inner.SaveAsync(user, cancellationToken);

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
        => _inner.DeleteAsync(id, cancellationToken);
}
