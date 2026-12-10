// Только для тестов: не входит в поставку. Реализация IWorkDayRepository на словарях в памяти.
// WorkDay хранит только Date: periodClosureId разворачивается через репозиторий закрытий в окно Year/Month.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryWorkDayRepository : IWorkDayRepository
{
    private readonly Dictionary<Guid, WorkDay> _workDays = new();

    // Даёт календарный месяц (Year/Month), которому соответствует закрытие периода.
    private readonly IPeriodClosureRepository _periodClosures;

    public InMemoryWorkDayRepository(IPeriodClosureRepository periodClosures)
    {
        _periodClosures = periodClosures;
    }

    // Не подключённый репозиторий: GetActiveForEmployeeAsync возвращает пустой словарь, пока не
    // передан репозиторий закрытий (Этап 3 подключит его как зависимость пакета).
    public InMemoryWorkDayRepository() : this(null!)
    {
    }

    public Task<WorkDay?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _workDays.TryGetValue(id, out var workDay);
        return Task.FromResult(workDay);
    }

    // Запрашиваемые Id берутся из ключей "ids"; отсутствующие Id в результат не попадают.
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

    // BR15/BR16: дни с временем окончания и не Active внутри окна
    // [startDate, endDate], включая обе границы.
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

    // Все дни одного сотрудника (открытые или завершённые) внутри окна дат, включая обе границы.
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

    // Рабочие дни сотрудника, ещё открытые (Status == Active) и лежащие внутри календарного
    // месяца указанного закрытия периода. Неизвестное закрытие -> пустой словарь.
    public async Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeAsync(Guid employeeId, Guid periodClosureId, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, WorkDay>();

        if (_periodClosures == null)
        {
            return result;
        }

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

    // BR1: открытые дни сотрудника на одну календарную дату. Ответ даётся без обращения
    // к закрытиям периодов, поэтому проверка держится даже в мире, где закрытий нет.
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

    // Фоновый BR3: открытые смены всех сотрудников с датой строго раньше календарного дня
    // границы; день границы не выборается.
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

    public Task SaveAsync(WorkDay workDay, CancellationToken cancellationToken)
    {
        _workDays[workDay.Id] = workDay;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _workDays.Remove(id);
        return Task.CompletedTask;
    }

    // Сравнение календарных дат с включением обеих границ, поэтому временная часть игнорируется.
    private static bool IsWithinPeriod(DateTime day, DateTime startDate, DateTime endDate)
    {
        var calendarDay = day.Date;
        return calendarDay >= startDate.Date && calendarDay <= endDate.Date;
    }
}
