// Только для тестов: не входит в поставку. Реализация IReportRepository на словарях в памяти.
// Межрепозиторных поисков нет: отчёт адресуется своим Id и WorkDayId, оба хранятся на самой сущности.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryReportRepository : IReportRepository
{
    private readonly Dictionary<Guid, Report> _reports = new();

    public Task<Report?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _reports.TryGetValue(id, out var report);
        return Task.FromResult(report);
    }

    // Запрашиваемые Id берутся из ключей "ids"; отсутствующие Id в результат не попадают.
    public Task<Dictionary<Guid, Report>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Report>();

        foreach (var id in ids.Keys)
        {
            _reports.TryGetValue(id, out var report);
            if (report != null)
            {
                result[report.Id] = report;
            }
        }

        return Task.FromResult(result);
    }

    // BR14: не более одного отчёта на рабочий день, поэтому сервис может найти и обновить его,
    // не получая Id отчёта. Null, если у дня ещё нет отчёта.
    public Task<Report?> GetForWorkDayAsync(Guid workDayId, CancellationToken cancellationToken)
    {
        foreach (var entry in _reports)
        {
            if (entry.Value.WorkDayId == workDayId)
            {
                return Task.FromResult<Report?>(entry.Value);
            }
        }

        return Task.FromResult((Report?)null);
    }

    public Task SaveAsync(Report report, CancellationToken cancellationToken)
    {
        _reports[report.Id] = report;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _reports.Remove(id);
        return Task.CompletedTask;
    }

    public Task<IEnumerable<Report>> GetAllAsync(
    CancellationToken ct = default)
    {
        IEnumerable<Report> reports = _reports.Values.ToList();
        return Task.FromResult(reports);
    }
}
