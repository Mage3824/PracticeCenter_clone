// Только для тестов: не входит в поставку. Реализация IPeriodClosureRepository на словарях в памяти.
// PeriodClosure несёт DepartmentId, поэтому «активное закрытие отдела» учитывает отдел, а не игнорирует его.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryPeriodClosureRepository : IPeriodClosureRepository
{
    private readonly Dictionary<Guid, PeriodClosure> _closures = new();

    public Task<PeriodClosure?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _closures.TryGetValue(id, out var closure);
        return Task.FromResult(closure);
    }

    // Запрашиваемые Id берутся из ключей "ids"; отсутствующие Id в результат не попадают.
    public Task<Dictionary<Guid, PeriodClosure>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, PeriodClosure>();

        foreach (var id in ids.Keys)
        {
            _closures.TryGetValue(id, out var closure);
            if (closure != null)
            {
                result[closure.Id] = closure;
            }
        }

        return Task.FromResult(result);
    }

    public Task<PeriodClosure?> GetActiveForDepartmentAsync(Guid departmentId, CancellationToken cancellationToken)
    {
        var active = FindActiveClosure(departmentId);
        return Task.FromResult(active);
    }

    // Все закрытия одного отдела, открытые и закрытые (BR23.2 нуждается в закрытом, чтобы вскрыть его).
    public Task<Dictionary<Guid, PeriodClosure>> GetAllForDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, PeriodClosure>();

        foreach (var entry in _closures)
        {
            if (departmentId == Guid.Empty || entry.Value.DepartmentId == departmentId)
            {
                result[entry.Key] = entry.Value;
            }
        }

        return Task.FromResult(result);
    }

    // Закрытие одного отдела, соответствующее одному календарному месяцу (BR18, произвольный период).
    public Task<PeriodClosure?> GetForDepartmentOnMonthAsync(
        Guid departmentId,
        int year,
        int month,
        CancellationToken cancellationToken)
    {
        foreach (var entry in _closures)
        {
            var closure = entry.Value;
            if (closure.Year == year && closure.Month == month
                && (departmentId == Guid.Empty || closure.DepartmentId == departmentId))
            {
                return Task.FromResult<PeriodClosure?>(closure);
            }
        }

        return Task.FromResult((PeriodClosure?)null);
    }

    // Сравнение по Year, затем Month; закрытые пропускаются, Guid.Empty — «любой отдел».
    // Вскрытый администратором период (BR23.2, «экстренное исправление») снова активен: его ReopenReason остаётся видимым.
    private PeriodClosure? FindActiveClosure(Guid departmentId)
    {
        PeriodClosure? latest = null;

        foreach (var entry in _closures)
        {
            var closure = entry.Value;
            if (closure.IsClosed)
            {
                continue;
            }

            if (departmentId != Guid.Empty && closure.DepartmentId != departmentId)
            {
                continue;
            }

            if (latest == null)
            {
                latest = closure;
                continue;
            }

            if (closure.Year > latest.Year || (closure.Year == latest.Year && closure.Month > latest.Month))
            {
                latest = closure;
            }
        }

        return latest;
    }

    public Task SaveAsync(PeriodClosure periodClosure, CancellationToken cancellationToken)
    {
        _closures[periodClosure.Id] = periodClosure;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _closures.Remove(id);
        return Task.CompletedTask;
    }
}
