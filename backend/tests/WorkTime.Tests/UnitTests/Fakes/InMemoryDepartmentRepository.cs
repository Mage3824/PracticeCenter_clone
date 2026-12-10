// Только для тестов: не входит в поставку. Реализация IDepartmentRepository на словарях в памяти.
// Хранилище — обычный словарь по Guid Id; иерархия обходится через ParentId.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryDepartmentRepository : IDepartmentRepository
{
    private readonly Dictionary<Guid, Department> _departments = new();

    public Task<Department?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _departments.TryGetValue(id, out var department);
        return Task.FromResult(department);
    }

    // Запрашиваемые Id берутся из ключей "ids"; отсутствующие Id в результат не попадают.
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

    // Отделы, непосредственно вложенные в указанный родительский (обход иерархии для группировки BR16/BR19).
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

    // Все отделы, включая верхний уровень (совпадает с производственным репозиторием).
    public Task<IEnumerable<Department>> GetAllAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult<IEnumerable<Department>>(new List<Department>(_departments.Values));
    }

    public Task SaveAsync(Department department, CancellationToken cancellationToken)
    {
        _departments[department.Id] = department;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _departments.Remove(id);
        return Task.CompletedTask;
    }
}
