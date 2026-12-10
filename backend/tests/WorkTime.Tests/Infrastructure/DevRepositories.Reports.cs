// Репозитории «в памяти» вынесены из WorkTime.Infrastructure на шаге 3 (фаза 5) -
// см. замечание об уровне в DevRepositories.Users.cs.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.Infrastructure;

/// <summary>
/// Реализация <see cref="IReportRepository"/> «в памяти»: отчёт адресуется своим
/// Id и рабочим днём, который он описывает, поэтому межрепозиторные поиски не нужны.
/// </summary>
public class InMemoryReportRepository : IReportRepository
{
    private readonly Dictionary<Guid, Report> _reports = new();

    /// <summary>Отчёты по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
    public Task<Report?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _reports.TryGetValue(id, out var report);
        return Task.FromResult(report);
    }

    /// <summary>Отчёты по Id из ключей "ids"; отсутствующие Id в результат не попадают.</summary>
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

    /// <summary>Отчёт рабочего дня по workDayId (BR14: не более одного отчёта на день); null, если отчёта ещё нет.</summary>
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

    /// <summary>Добавляет отчёт или заменяет сохранённый по его Id.</summary>
    public Task SaveAsync(Report report, CancellationToken cancellationToken)
    {
        _reports[report.Id] = report;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет отчёт по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _reports.Remove(id);
        return Task.CompletedTask;
    }
    // Возвращает копию списка отчётов
    public Task<IEnumerable<Report>> GetAllAsync(
        CancellationToken cancellationToken)
    {
        IEnumerable<Report> result = _reports.Values.ToList();
        return Task.FromResult(result);
    }
}

/// <summary>
/// Реализация <see cref="ICommentRepository"/> «в памяти». Комментарии рабочего дня
/// разворачиваются через внедрённый <see cref="IReportRepository"/> (Comment.ReportId -> Report.WorkDayId).
/// </summary>
public class InMemoryCommentRepository : ICommentRepository
{
    private readonly Dictionary<Guid, Comment> _comments = new();

    private readonly IReportRepository _reports;

    /// <summary>Создаёт репозиторий с поиском отчётов, которому он делегирует.</summary>
    /// <param name="reports">Позволяет развёрнуть Comment.ReportId в рабочий день отчёта.</param>
    public InMemoryCommentRepository(IReportRepository reports)
    {
        _reports = reports;
    }

    /// <summary>Комментарий по его Id; null, если комментария нет.</summary>
    public Task<Comment?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _comments.TryGetValue(id, out var comment);
        return Task.FromResult(comment);
    }

    /// <summary>
    /// Пакетная выборка комментариев по Id: найденные ключуются по Id, отсутствующие просто не попадают в результат.
    /// Это пакетный примитив класса «в памяти» — сам <see cref="ICommentRepository"/> адресует комментарии
    /// по Id или по их отчёту.
    /// </summary>
    /// <param name="ids">Запрашиваемые Id; ключи — сами Id.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Найденные комментарии, ключи — их Id.</returns>
    public Task<Dictionary<Guid, Comment>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Comment>();

        foreach (var id in ids.Keys)
        {
            _comments.TryGetValue(id, out var comment);
            if (comment != null)
            {
                result[comment.Id] = comment;
            }
        }

        return Task.FromResult(result);
    }

    /// <summary>Комментарии всех отчётов указанного рабочего дня; пустой словарь, если отчётов нет.</summary>
    public async Task<Dictionary<Guid, Comment>> GetAllForWorkDayAsync(
        Guid workDayId,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Comment>();

        foreach (var entry in _comments)
        {
            var comment = entry.Value;
            var report = await _reports.GetByIdAsync(comment.ReportId, cancellationToken);
            if (report != null && report.WorkDayId == workDayId)
            {
                result[comment.Id] = comment;
            }
        }

        return result;
    }

    /// <summary>Добавляет комментарий или заменяет сохранённый по его Id.</summary>
    public Task SaveAsync(Comment comment, CancellationToken cancellationToken)
    {
        _comments[comment.Id] = comment;
        return Task.CompletedTask;
    }

    /// <summary>Удаляет комментарий по Id.</summary>
    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _comments.Remove(id);
        return Task.CompletedTask;
    }
}
