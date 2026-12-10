// Только для тестов: не входит в поставку. Реализация ICommentRepository на словарях в памяти.
// Comment хранит ReportId, а не WorkDayId — «для рабочего дня» разворачивается через репозиторий отчётов.
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryCommentRepository : ICommentRepository
{
    private readonly Dictionary<Guid, Comment> _comments = new();

    // Разворачивает Comment.ReportId в рабочий день, которому принадлежит отчёт.
    private readonly IReportRepository _reports;

    public InMemoryCommentRepository(IReportRepository reports)
    {
        _reports = reports;
    }

    // Не подключённый репозиторий: GetAllForWorkDayAsync возвращает пустой словарь, пока не
    // передан репозиторий отчётов (Этап 3 подключит его как зависимость пакета).
    public InMemoryCommentRepository() : this(null!)
    {
    }

    public Task<Comment?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _comments.TryGetValue(id, out var comment);
        return Task.FromResult(comment);
    }

    // Комментарии всех отчётов, относящихся к указанному рабочему дню.
    public async Task<Dictionary<Guid, Comment>> GetAllForWorkDayAsync(Guid workDayId, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, Comment>();

        if (_reports == null)
        {
            return result;
        }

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

    public Task SaveAsync(Comment comment, CancellationToken cancellationToken)
    {
        _comments[comment.Id] = comment;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _comments.Remove(id);
        return Task.CompletedTask;
    }
}
