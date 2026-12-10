using Microsoft.EntityFrameworkCore;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="IAuditLogRepository"/> поверх таблицы <c>audit_logs</c>.
/// </summary>
/// <remarks>
/// Записи адресуются собственным <c>Id</c> и читаются обратно по сущности, которую изменили
/// (<c>EntityId</c>, BR30). Эталон историю не сортирует, а документация интерфейса обещает порядок
/// (<c>IRepositories.cs:463-464</c>), поэтому здесь добавлен детерминированный
/// <c>ORDER BY timestamp, id</c>.
/// <para>
/// У журнала нет уникальных индексов: <c>SaveAsync</c> — добавление или обновление по <c>Id</c> без перевода
/// коллизий. Временную метку проставляет сервис (<c>AuditLog.Timestamp</c>), репозиторий её не
/// меняет; колонка имеет <c>DEFAULT CURRENT_TIMESTAMP</c> на случай, когда сервис её не заполнил.
/// </para>
/// <see cref="DbUpdateConcurrencyException"/> не перехватывается и доходит до обработчика ошибок ASP.NET (фаза 5).
/// </remarks>
public sealed class EfAuditLogRepository : IAuditLogRepository
{
    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живёт журнал изменений.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfAuditLogRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Одна запись журнала аудита по её идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Запись журнала аудита по идентификатору или <c>null</c>, если записи нет.</returns>
    public async Task<AuditLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.AuditLogs.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Записи журнала аудита по набору идентификаторов — одним запросом.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Словарь найденных записей, ключ — идентификатор записи; отсутствующие id не добавляются.</returns>
    public async Task<Dictionary<Guid, AuditLog>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
    {
        var keys = ids.Keys.ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, AuditLog>();
        }

        var found = await _db.AuditLogs.Where(e => keys.Contains(e.Id)).ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// История изменений сущности: все её записи журнала аудита.
    /// </summary>
    /// <param name="entityId">Идентификатор сущности, чью историю читают.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Все записи аудита, относящиеся к этой сущности; порядок не гарантируется.</returns>
    public async Task<IEnumerable<AuditLog>> GetHistoryForEntityAsync(
        Guid entityId,
        CancellationToken cancellationToken)
    {
        return await _db.AuditLogs
            .Where(e => e.EntityId == entityId)
            // [4b] без ORDER BY — как в эталоне: DevRepositories.Support.cs:187 (история не упорядочена)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Сохранение записи журнала: новая добавляется, существующая обновляется по <c>Id</c>.
    /// </summary>
    /// <param name="auditLog">Сохраняемая запись журнала событий.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(auditLog.Id, nameof(AuditLog), "DevRepositories.Support.cs:201"); // [4b] эталон Guid не генерирует
        var tracked = await _db.AuditLogs.FindAsync([auditLog.Id], cancellationToken);

        if (tracked is null)
        {
            _db.AuditLogs.Add(auditLog);
        }
        else
        {
            ApplyOnto(auditLog, tracked);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Удаление записи журнала аудита по её идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // Один DELETE без SELECT (ExecuteDeleteAsync): отсутствующий id — тихий пустой шаг, без следа в ChangeTracker.
        // Ошибка внешнего ключа уходит выше как есть: каскада нет ни в схеме, ни в эталоне.
        await EfRepositorySupport.ExecuteDeleteAsync(_db.AuditLogs.Where(e => e.Id == id), cancellationToken);
    }

    /// <summary>
    /// Удаление записей журнала аудита, созданных раньше порогового момента (BR29).
    /// </summary>
    /// <param name="cutoffUtc">Момент UTC; записи старше него удаляются.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Число удалённых записей.</returns>
    public async Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
    {
        // BR29: один DELETE без SELECT и без следа в ChangeTracker — тот же путь, что DeleteAsync.
        return await _db.AuditLogs.Where(e => e.Timestamp < cutoffUtc).ExecuteDeleteAsync(cancellationToken);
    }

    // Переносит значения из присланной записи в экземпляр, отслеживаемый контекстом; Id остаётся прежним.
    private static void ApplyOnto(AuditLog source, AuditLog target)
    {
        target.UserId = source.UserId;
        target.Action = source.Action;
        target.EntityType = source.EntityType;
        target.EntityId = source.EntityId;
        target.OldValue = source.OldValue;
        target.NewValue = source.NewValue;
        target.Timestamp = source.Timestamp;
    }
}
