using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище записей журнала событий с историей по сущностям, нужной аудиту BR30.
/// </summary>
public interface IAuditLogRepository
{
    /// <summary>
    /// Запись журнала по id или null, если её нет.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Запись или null.</returns>
    Task<AuditLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Пакетная выборка записей журнала по id.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Найденные записи, ключ — id.</returns>
    Task<Dictionary<Guid, AuditLog>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// История изменений одной сущности — кто и что менял, в каком порядке, чтобы сервис
    /// мог подтвердить, что действие зафиксировано в журнале, не получая идентификаторы (BR30).
    /// </summary>
    /// <param name="entityId">Сущность, история которой нужна.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Записи для этой сущности.</returns>
    Task<IEnumerable<AuditLog>> GetHistoryForEntityAsync(Guid entityId, CancellationToken ct = default);

    /// <summary>
    /// Добавляет запись журнала.
    /// </summary>
    /// <param name="auditLog">Запись для добавления.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(AuditLog auditLog, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление записи журнала.
    /// </summary>
    /// <param name="id">Идентификатор удаляемой записи.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Удаляет записи журнала, метка которых раньше граничного момента — ретенция BR29 (срок хранения 1 год).
    /// </summary>
    /// <param name="cutoffUtc">Момент UTC; записи старше него удаляются.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Число удалённых записей.</returns>
    Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
}
