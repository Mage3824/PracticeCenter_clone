using Microsoft.EntityFrameworkCore;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="ICommentRepository"/> поверх таблицы <c>comments</c>.
/// </summary>
/// <remarks>
/// Комментарий хранит <c>ReportId</c>, а не <c>WorkDayId</c>, поэтому «комментарии смены» — это
/// развёртка <c>Comment.ReportId → Report.WorkDayId</c>. Эталон делает запрос к репозиторию
/// отчётов на каждый комментарий (<c>DevRepositories.Reports.cs:144</c>) — N+1. Здесь тот же
/// ответ отдаётся одним SQL-запросом со связью <c>comments</c> и <c>reports</c>.
/// <see cref="DbUpdateConcurrencyException"/> не перехватывается и доходит до промежуточного слоя (фаза 5).
/// </remarks>
public sealed class EfCommentRepository : ICommentRepository
{
    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живут комментарии менеджера.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfCommentRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Загружает комментарий по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Комментарий по идентификатору или <c>null</c>, если записи нет.</returns>
    public async Task<Comment?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.Comments.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Собирает комментарии смены: комментарии связываются с отчётами этого дня.
    /// </summary>
    /// <param name="workDayId">День, комментарии которого нужны.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Комментарии смены: ключ — идентификатор комментария, значение — сам комментарий.</returns>
    public async Task<Dictionary<Guid, Comment>> GetAllForWorkDayAsync(
        Guid workDayId,
        CancellationToken cancellationToken)
    {
        // Один запрос вместо N+1 эталона: связь комментариев с отчётами и фильтр по смене отчёта.
        var found = await (
            from comment in _db.Comments
            join report in _db.Reports on comment.ReportId equals report.Id
            where report.WorkDayId == workDayId
            // [4b] без сортировки — эталон возвращает словарь в порядке вставки
            select comment)
            .ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Сохраняет комментарий: добавляет новую запись или обновляет отслеживаемую.
    /// </summary>
    /// <param name="comment">Сохраняемый комментарий.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(Comment comment, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(comment.Id, nameof(Comment), "DevRepositories.Reports.cs:157"); // [4b] эталон Guid не генерирует
        var tracked = await _db.Comments.FindAsync([comment.Id], cancellationToken);

        if (tracked is null)
        {
            _db.Comments.Add(comment);
        }
        else
        {
            ApplyOnto(comment, tracked);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Удаляет комментарий по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // ExecuteDeleteAsync: одно удаление без предварительного чтения и без следа в ChangeTracker.
        // Отсутствующий идентификатор — тихое пустое действие, ошибка внешнего ключа уходит выше.
        await EfRepositorySupport.ExecuteDeleteAsync(_db.Comments.Where(e => e.Id == id), cancellationToken);
    }

    /// <summary>
    /// Переносит значения из присланного комментария в отслеживаемый контекстом экземпляр.
    /// </summary>
    /// <param name="source">Комментарий, присланный вызывающим кодом.</param>
    /// <param name="target">Экземпляр, отслеживаемый контекстом.</param>
    private static void ApplyOnto(Comment source, Comment target)
    {
        target.ReportId = source.ReportId;
        target.ManagerId = source.ManagerId;
        target.Text = source.Text;
        target.CreatedAt = source.CreatedAt;
    }
}
