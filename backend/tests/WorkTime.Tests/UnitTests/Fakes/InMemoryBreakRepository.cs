// Только для тестов: не входит в поставку. Реализация IBreakRepository на словарях в памяти.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryBreakRepository : IBreakRepository
{
    private readonly Dictionary<Guid, Break> _breaks = new();

    // Разворачивает Break.WorkDayId в сотрудника, которому принадлежит этот рабочий день.
    private readonly IWorkDayRepository _workDays;

    public InMemoryBreakRepository(IWorkDayRepository workDays)
    {
        _workDays = workDays;
    }

    // Не подключённый репозиторий: GetUnfinishedForEmployeeAsync возвращает пустой словарь, пока не
    // передан репозиторий рабочих дней (Stage 3 подключит его как зависимость пакета).
    public InMemoryBreakRepository() : this(null!)
    {
    }

    public Task<Break?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _breaks.TryGetValue(id, out var workBreak);
        return Task.FromResult(workBreak);
    }

    // Запрашиваемые Id берутся из ключей "ids"; отсутствующие Id в результат не попадают.
    public Task<Dictionary<Guid, Break>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Break>();

        foreach (var id in ids.Keys)
        {
            _breaks.TryGetValue(id, out var workBreak);
            if (workBreak != null)
            {
                result[workBreak.Id] = workBreak;
            }
        }

        return Task.FromResult(result);
    }

    // Все перерывы одного рабочего дня — открытые и завершённые, по WorkDayId без Id от вызывающего кода.
    // Нужен BreakService/WorkTimeService/ReportService для итога и перечисления перерывов дня.
    public async Task<IEnumerable<Break>> GetByWorkDayIdAsync(Guid workDayId, CancellationToken cancellationToken)
    {
        var result = new List<Break>();

        foreach (var entry in _breaks)
        {
            if (entry.Value.WorkDayId == workDayId)
            {
                result.Add(entry.Value);
            }
        }

        return result;
    }

    // Перерывы без EndTime, относящиеся к рабочим дням этого сотрудника.
    public async Task<Dictionary<Guid, Break>> GetUnfinishedForEmployeeAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Break>();

        if (_workDays == null)
        {
            return result;
        }

        foreach (var entry in _breaks)
        {
            var workBreak = entry.Value;
            if (workBreak.EndTime != null)
            {
                continue;
            }

            var workDay = await _workDays.GetByIdAsync(workBreak.WorkDayId, cancellationToken);
            if (workDay != null && workDay.UserId == employeeId)
            {
                result[workBreak.Id] = workBreak;
            }
        }

        return result;
    }

    public Task SaveAsync(Break workBreak, CancellationToken cancellationToken)
    {
        _breaks[workBreak.Id] = workBreak;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _breaks.Remove(id);
        return Task.CompletedTask;
    }
}
