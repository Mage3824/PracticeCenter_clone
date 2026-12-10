// Репозитории среды разработки вынесены из WorkTime.Infrastructure на шаге 3 (фаза 5) — см. замечание об уровне в DevRepositories.Users.cs.
// Внедрение через конструктор там, где сущность сама не отвечает: WorkDay знает только Date, Break — только WorkDayId.
using System.Collections.Concurrent;
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.Infrastructure;

/// <summary>
/// Реализация <see cref="IWorkDayRepository"/> в памяти. Календарный месяц, которому
/// соответствует закрытие периода, берётся из внедрённого <see cref="IPeriodClosureRepository"/>,
/// поскольку WorkDay хранит только дату.
/// </summary>
public class InMemoryWorkDayRepository : IWorkDayRepository
{
    // Singleton-репозиторий разделяется всеми запросами: ConcurrentDictionary даёт
    // атомарные Save/Delete и перечисление без гонки.
    private readonly ConcurrentDictionary<Guid, WorkDay> _workDays = new();

    private readonly IPeriodClosureRepository _periodClosures;

    /// <summary>Создаёт репозиторий с поиском закрытий периодов, которому он делегирует.</summary>
    /// <param name="periodClosures">Даёт год и месяц, которым соответствует закрытие периода.</param>
    public InMemoryWorkDayRepository(IPeriodClosureRepository periodClosures)
    {
        _periodClosures = periodClosures;
    }

    /// <summary>Рабочий день по Id; null, если дня нет.</summary>
    public Task<WorkDay?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _workDays.TryGetValue(id, out var workDay);
        return Task.FromResult(workDay);
    }

    /// <summary>Дни по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
    public Task<Dictionary<Guid, WorkDay>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, WorkDay>();

        foreach (var id in ids.Keys)
        {
            _workDays.TryGetValue(id, out var workDay);
            if (workDay != null)
            {
                result[workDay.Id] = workDay;
            }
        }

        return Task.FromResult(result);
    }

    /// <summary>BR15/BR16: дни с временем окончания и не Active, внутри окна дат [startDate, endDate] включительно.</summary>
    public async Task<IEnumerable<WorkDay>> GetFinishedDaysForPeriodAsync(
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        var result = new List<WorkDay>();

        foreach (var entry in _workDays)
        {
            var workDay = entry.Value;
            if (workDay.EndTime == null || workDay.Status == WorkDayStatus.Active)
            {
                continue;
            }

            if (IsWithinPeriod(workDay.Date, startDate, endDate))
            {
                result.Add(workDay);
            }
        }

        return result;
    }

    /// <summary>Все дни одного сотрудника (открытые и завершённые) внутри окна дат включительно.</summary>
    public async Task<IEnumerable<WorkDay>> GetForEmployeeInPeriodAsync(
        Guid employeeId,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        var result = new List<WorkDay>();

        foreach (var entry in _workDays)
        {
            var workDay = entry.Value;
            if (workDay.UserId != employeeId)
            {
                continue;
            }

            if (IsWithinPeriod(workDay.Date, startDate, endDate))
            {
                result.Add(workDay);
            }
        }

        return result;
    }

    /// <summary>Открытые дни сотрудника в календарном месяце закрытия периода; неизвестный Id -> пустой словарь.</summary>
    public async Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeAsync(
        Guid employeeId,
        Guid periodClosureId,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, WorkDay>();

        var closure = await _periodClosures.GetByIdAsync(periodClosureId, cancellationToken);
        if (closure == null)
        {
            return result;
        }

        foreach (var entry in _workDays)
        {
            var workDay = entry.Value;
            if (workDay.UserId != employeeId)
            {
                continue;
            }

            if (workDay.Status != WorkDayStatus.Active)
            {
                continue;
            }

            if (workDay.Date.Year == closure.Year && workDay.Date.Month == closure.Month)
            {
                result[workDay.Id] = workDay;
            }
        }

        return result;
    }

    /// <summary>BR1: открытые дни сотрудника на одну календарную дату — без обращения к закрытиям периодов.</summary>
    public async Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeOnDateAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, WorkDay>();
        var needle = date.Date;

        foreach (var entry in _workDays)
        {
            var workDay = entry.Value;
            if (workDay.UserId != employeeId || workDay.Status != WorkDayStatus.Active)
            {
                continue;
            }

            if (workDay.Date.Date == needle)
            {
                result[workDay.Id] = workDay;
            }
        }

        return result;
    }

    /// <summary>Открытые смены всех сотрудников с календарной датой строго раньше границы — вопрос фонового BR3.</summary>
    public Task<IEnumerable<WorkDay>> GetActiveBeforeAsync(DateTime dateUtc, CancellationToken cancellationToken)
    {
        var boundary = dateUtc.Date;
        var result = new List<WorkDay>();

        foreach (var entry in _workDays)
        {
            var workDay = entry.Value;
            if (workDay.Status != WorkDayStatus.Active || workDay.Date.Date >= boundary)
            {
                continue;
            }

            result.Add(workDay);
        }

        return Task.FromResult<IEnumerable<WorkDay>>(result);
    }

    /// <summary>Добавляет день или заменяет сохранённый по его Id.</summary>
    public Task SaveAsync(WorkDay workDay, CancellationToken cancellationToken)
    {
        _workDays[workDay.Id] = workDay;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет рабочий день по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _workDays.TryRemove(id, out _);
        return Task.CompletedTask;
    }

    // Сравнение календарных дат включительно, поэтому временная часть границы игнорируется.
    private static bool IsWithinPeriod(DateTime day, DateTime startDate, DateTime endDate)
    {
        var calendarDay = day.Date;
        return calendarDay >= startDate.Date && calendarDay <= endDate.Date;
    }
}

/// <summary>
/// Реализация <see cref="IBreakRepository"/> в памяти. «Сотрудник» разворачивается через
/// внедрённый <see cref="IWorkDayRepository"/> (Break.WorkDayId -> WorkDay.UserId).
/// </summary>
public class InMemoryBreakRepository : IBreakRepository
{
    private readonly ConcurrentDictionary<Guid, Break> _breaks = new();

    private readonly IWorkDayRepository _workDays;

    /// <summary>Создаёт репозиторий с поиском рабочих дней, которому он делегирует.</summary>
    /// <param name="workDays">Разворачивает Break.WorkDayId в сотрудника, которому принадлежит этот день.</param>
    public InMemoryBreakRepository(IWorkDayRepository workDays)
    {
        _workDays = workDays;
    }

    /// <summary>Перерыв по Id; null, если перерыва нет.</summary>
    public Task<Break?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _breaks.TryGetValue(id, out var workBreak);
        return Task.FromResult(workBreak);
    }

    /// <summary>Перерывы по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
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

    /// <summary>Все перерывы одного рабочего дня, открытые и завершённые.</summary>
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

    /// <summary>Перерывы без EndTime, относящиеся к рабочим дням этого сотрудника.</summary>
    public async Task<Dictionary<Guid, Break>> GetUnfinishedForEmployeeAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Break>();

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

    /// <summary>Добавляет перерыв или заменяет сохранённый по его Id.</summary>
    public Task SaveAsync(Break workBreak, CancellationToken cancellationToken)
    {
        _breaks[workBreak.Id] = workBreak;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет перерыв по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _breaks.TryRemove(id, out _);
        return Task.CompletedTask;
    }
}
