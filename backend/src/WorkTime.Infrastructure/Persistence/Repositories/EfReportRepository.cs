using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="IReportRepository"/> поверх таблицы <c>reports</c>.
/// </summary>
/// <remarks>
/// Отчёт адресован собственным <c>Id</c> и <c>WorkDayId</c>, поэтому кросс-запросы не нужны.
/// «Не более одного отчёта на смену» (BR14) обеспечивает UNIQUE <c>uq_reports_work_day</c>;
/// <c>GetForWorkDayAsync</c> читает строку детерминированно (<c>ORDER BY id LIMIT 1</c> — как
/// «первое совпадение» у эталона, но без зависимости от порядка обхода словаря).
/// <para>
/// <c>GetAllAsync</c> возвращает все отчёты без фильтра и пагинации — ровно как эталон; фильтр по
/// тексту и сортировку по ФИО делает <c>ReportSearchService</c>. Сортировка по ФИО идёт по колонке
/// <c>full_name</c> (<c>User.FullName</c>), а не по устаревшим <c>first_name</c>/<c>last_name</c>,
/// которые EF не заполняет ([D11]).
/// </para>
/// <see cref="DbUpdateConcurrencyException"/> не перехватывается и доходит до промежуточного слоя (фаза 5).
/// </remarks>
public sealed class EfReportRepository : IReportRepository
{
    /// <summary>
    /// UNIQUE <c>uq_reports_work_day</c> = «не более одного отчёта на рабочий день» (BR14).
    /// </summary>
    private static readonly UniqueRule[] UniqueRules =
    [
        new(
            "uq_reports_work_day",
            "BR14",
            "На один рабочий день разрешён только один отчёт (BR14)."),
        new(
            "reports.work_day_id",
            "BR14",
            "На один рабочий день разрешён только один отчёт (BR14)."),
    ];

    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живут отчёты.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfReportRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Выборка отчёта по его собственному идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Отчёт по идентификатору или <c>null</c>, если строки отчёта нет.</returns>
    public async Task<Report?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.Reports.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Пакетная выборка отчётов по идентификаторам за один запрос.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Найденные отчёты, ключ — идентификатор отчёта; пустой словарь при пустой выборке.</returns>
    public async Task<Dictionary<Guid, Report>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
    {
        var keys = ids.Keys.ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, Report>();
        }

        var found = await _db.Reports.Where(e => keys.Contains(e.Id)).ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Отчёт рабочего дня — не больше одного на день (BR14).
    /// </summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Отчёт этого рабочего дня или <c>null</c>, если день ещё не попал в отчёт.</returns>
    public async Task<Report?> GetForWorkDayAsync(Guid workDayId, CancellationToken cancellationToken)
    {
        return await _db.Reports
            .Where(e => e.WorkDayId == workDayId)
            // [4b] без ORDER BY — эталон берёт первый совпавший в порядке вставки
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Выборка всех отчётов без фильтра и пагинации.
    /// </summary>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Все отчёты без фильтра и сортировки — служебная выборка для сверок и переноса данных.</returns>
    public async Task<IEnumerable<Report>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _db.Reports.ToListAsync(cancellationToken); // [4b] как в эталоне — без сортировки
    }

    /// <summary>
    /// Сохраняет отчёт: вставка нового или обновление отслеживаемого экземпляра.
    /// </summary>
    /// <param name="report">Сохраняемый отчёт.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(Report report, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(report.Id, nameof(Report), "DevRepositories.Reports.cs:61"); // [4b] эталон Guid не генерирует
        var tracked = await _db.Reports.FindAsync([report.Id], cancellationToken);

        EntityEntry entry;

        if (tracked is null)
        {
            entry = _db.Reports.Add(report);
        }
        else
        {
            ApplyOnto(report, tracked);
            entry = _db.Reports.Entry(tracked);
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            var translated = EfRepositorySupport.TranslateUniqueViolation(exception, UniqueRules);

            if (translated is not null)
            {
                // Запись не сохранена, но сущность осталась в ChangeTracker: следующий SaveChanges в том же
                // контексте повторил бы ту же плохую вставку уже без перевода в BR. Сбрасываем её.
                entry.State = EntityState.Detached;
                throw translated;
            }

            throw;
        }
    }

    /// <summary>
    /// Окончательное удаление отчёта по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // Один DELETE без SELECT и без следа в ChangeTracker (ExecuteDeleteAsync):
        // удаление отсутствующего id — тихий пропуск, как у эталона; ошибка внешнего ключа уходит выше.
        await EfRepositorySupport.ExecuteDeleteAsync(_db.Reports.Where(e => e.Id == id), cancellationToken);
    }

    /// <summary>
    /// Переносит значения из присланного отчёта в отслеживаемый контекстом экземпляр.
    /// </summary>
    /// <param name="source">Отчёт, присланный вызывающим кодом.</param>
    /// <param name="target">Экземпляр, отслеживаемый контекстом.</param>
    private static void ApplyOnto(Report source, Report target)
    {
        target.WorkDayId = source.WorkDayId;
        target.Text = source.Text;
        target.CreatedAt = source.CreatedAt;
        target.UpdatedAt = source.UpdatedAt;
    }
}
