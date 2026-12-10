// Репозитории «в памяти» вынесены из WorkTime.Infrastructure на шаге 3 (фаза 5) -
// см. замечание об уровне в DevRepositories.Users.cs.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.Infrastructure;

/// <summary>
/// Реализация «в памяти» <see cref="IAbsenceRepository"/>. Календарный месяц, которому
/// соответствует закрытие периода, берётся из внедрённого <see cref="IPeriodClosureRepository"/>,
/// поскольку Absence хранит только дату.
/// </summary>
public class InMemoryAbsenceRepository : IAbsenceRepository
{
    private readonly Dictionary<Guid, Absence> _absences = new();

    private readonly IPeriodClosureRepository _periodClosures;

    /// <summary>Создаёт репозиторий с поиском закрытий периодов, которому он делегирует.</summary>
    /// <param name="periodClosures">Даёт год и месяц, которым соответствует закрытие периода.</param>
    public InMemoryAbsenceRepository(IPeriodClosureRepository periodClosures)
    {
        _periodClosures = periodClosures;
    }

    /// <summary>Отсутствие по Id; null, если записи нет.</summary>
    public Task<Absence?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _absences.TryGetValue(id, out var absence);
        return Task.FromResult(absence);
    }

    /// <summary>Отсутствия по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
    public Task<Dictionary<Guid, Absence>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Absence>();

        foreach (var id in ids.Keys)
        {
            _absences.TryGetValue(id, out var absence);
            if (absence != null)
            {
                result[absence.Id] = absence;
            }
        }

        return Task.FromResult(result);
    }

    /// <summary>Отсутствия внутри календарного месяца закрытия периода; неизвестный Id -> пустой словарь.</summary>
    public async Task<Dictionary<Guid, Absence>> GetForPeriodClosureAsync(
        Guid periodClosureId,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Absence>();

        var closure = await _periodClosures.GetByIdAsync(periodClosureId, cancellationToken);
        if (closure == null)
        {
            return result;
        }

        foreach (var entry in _absences)
        {
            var absence = entry.Value;
            if (absence.Date.Year == closure.Year && absence.Date.Month == closure.Month)
            {
                result[absence.Id] = absence;
            }
        }

        return result;
    }

    /// <summary>Отсутствия в окне дат включительно (BR26), независимо от закрытия периода за ними.</summary>
    public async Task<IEnumerable<Absence>> GetByDateRangeAsync(
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        var result = new List<Absence>();

        foreach (var entry in _absences)
        {
            if (IsWithinPeriod(entry.Value.Date, startDate, endDate))
            {
                result.Add(entry.Value);
            }
        }

        return result;
    }

    /// <summary>Статус отсутствия одного сотрудника на одну календарную дату (BR27).</summary>
    public async Task<IEnumerable<Absence>> GetForEmployeeOnDateAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        var result = new List<Absence>();
        var needle = date.Date;

        foreach (var entry in _absences)
        {
            var absence = entry.Value;
            if (absence.UserId == employeeId && absence.Date.Date == needle)
            {
                result.Add(absence);
            }
        }

        return result;
    }

    /// <summary>Добавляет отсутствие или заменяет сохранённое по его Id.</summary>
    public Task SaveAsync(Absence absence, CancellationToken cancellationToken)
    {
        _absences[absence.Id] = absence;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет отсутствие по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _absences.Remove(id);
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
/// Реализация «в памяти» <see cref="IAuditLogRepository"/>. Записи адресуются своим
/// Id и читаются обратно по сущности, которую они изменили (BR30).
/// </summary>
public class InMemoryAuditLogRepository : IAuditLogRepository
{
    private readonly Dictionary<Guid, AuditLog> _auditLogs = new();

    /// <summary>Запись журнала по Id; null, если записи нет.</summary>
    public Task<AuditLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _auditLogs.TryGetValue(id, out var auditLog);
        return Task.FromResult(auditLog);
    }

    /// <summary>Записи журнала по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
    public Task<Dictionary<Guid, AuditLog>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, AuditLog>();

        foreach (var id in ids.Keys)
        {
            _auditLogs.TryGetValue(id, out var auditLog);
            if (auditLog != null)
            {
                result[auditLog.Id] = auditLog;
            }
        }

        return Task.FromResult(result);
    }

    /// <summary>Записи журнала об одной сущности (BR30/BR29).</summary>
    public async Task<IEnumerable<AuditLog>> GetHistoryForEntityAsync(
        Guid entityId,
        CancellationToken cancellationToken)
    {
        var result = new List<AuditLog>();

        foreach (var entry in _auditLogs)
        {
            if (entry.Value.EntityId == entityId)
            {
                result.Add(entry.Value);
            }
        }

        return result;
    }

    /// <summary>Добавляет запись журнала или заменяет сохранённую по её Id.</summary>
    public Task SaveAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        _auditLogs[auditLog.Id] = auditLog;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет запись журнала по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _auditLogs.Remove(id);
        return Task.CompletedTask;
    }


    /// <summary>Удаляет записи журнала старше указанной даты (BR29); возвращает число удалённых.</summary>
    public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
    {
        var expired = new List<Guid>();

        foreach (var entry in _auditLogs)
        {
            if (entry.Value.Timestamp < cutoffUtc)
            {
                expired.Add(entry.Key);
            }
        }

        foreach (var id in expired)
        {
            _auditLogs.Remove(id);
        }

        return Task.FromResult(expired.Count);
    }
}

/// <summary>
/// Реализация «в памяти» <see cref="IPeriodClosureRepository"/>. Закрытие несёт свой
/// отдел, поэтому активное закрытие отдела отвечает на запрос прямо.
/// </summary>
public class InMemoryPeriodClosureRepository : IPeriodClosureRepository
{
    private readonly Dictionary<Guid, PeriodClosure> _closures = new();

    /// <summary>Закрытие периода по Id; null, если записи нет.</summary>
    public Task<PeriodClosure?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _closures.TryGetValue(id, out var closure);
        return Task.FromResult(closure);
    }

    /// <summary>Закрытия по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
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

    /// <summary>Активное закрытие отдела (Guid.Empty — любой отдел); null, если активного нет.</summary>
    public Task<PeriodClosure?> GetActiveForDepartmentAsync(Guid departmentId, CancellationToken cancellationToken)
    {
        var active = FindActiveClosure(departmentId);
        return Task.FromResult(active);
    }

    /// <summary>Все закрытия одного отдела, открытые и закрытые (BR23.2 нуждается в закрытом, чтобы вскрыть).</summary>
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

    /// <summary>Закрытие отдела за указанный календарный месяц (BR18, произвольный период).</summary>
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

    // Сравнение самое свежее и самое открытое по Year, затем Month; закрытые закрытия пропускаются. Guid.Empty
    // означает «любой отдел». Закрытие, вскрытое администратором (BR23.2), больше не закрыто.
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

    /// <summary>Добавляет закрытие или заменяет сохранённое по его Id.</summary>
    public Task SaveAsync(PeriodClosure periodClosure, CancellationToken cancellationToken)
    {
        _closures[periodClosure.Id] = periodClosure;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет закрытие периода по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _closures.Remove(id);
        return Task.CompletedTask;
    }
}
