// Только для тестов: не входит в поставку. Реализация IAbsenceRepository на словарях в памяти.
// periodClosureId разворачивается через внедрённый IPeriodClosureRepository (Absence хранит Date); запросы по диапазону дат отвечают на BR26/BR27 напрямую.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryAbsenceRepository : IAbsenceRepository
{
    private readonly Dictionary<Guid, Absence> _absences = new();

    // Даёт Year/Month, которым соответствует закрытие периода.
    private readonly IPeriodClosureRepository _periodClosures;

    public InMemoryAbsenceRepository(IPeriodClosureRepository periodClosures)
    {
        _periodClosures = periodClosures;
    }

    // Не подключённый репозиторий: GetForPeriodClosureAsync возвращает пустой словарь, пока не
    // передан репозиторий закрытий (Этап 3 подключит его как зависимость пакета).
    public InMemoryAbsenceRepository() : this(null!)
    {
    }

    public Task<Absence?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _absences.TryGetValue(id, out var absence);
        return Task.FromResult(absence);
    }

    // Запрашиваемые Id берутся из ключей "ids"; отсутствующие Id в результат не попадают.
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

    // Отсутствия внутри календарного месяца указанного закрытия периода.
    // Неизвестный Id закрытия -> пустой словарь.
    public async Task<Dictionary<Guid, Absence>> GetForPeriodClosureAsync(Guid periodClosureId, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Absence>();

        if (_periodClosures == null)
        {
            return result;
        }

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

    // BR26: отсутствия окна отчёта, независимо от закрытия периода за ними.
    public async Task<IEnumerable<Absence>> GetByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken)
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

    // BR27: статус отсутствия одного сотрудника на одну календарную дату.
    public async Task<IEnumerable<Absence>> GetForEmployeeOnDateAsync(Guid employeeId, DateTime date, CancellationToken cancellationToken)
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

    public Task SaveAsync(Absence absence, CancellationToken cancellationToken)
    {
        _absences[absence.Id] = absence;
        return Task.CompletedTask;
    }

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
