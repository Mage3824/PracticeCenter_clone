using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище перерывов внутри рабочего дня, включая чтение по дням, которое позволяет
/// сервису суммировать перерывы дня, не получая их ids.
/// </summary>
public interface IBreakRepository
{
    /// <summary>
    /// Перерыв по id или null, если его нет.
    /// </summary>
    /// <param name="id">Идентификатор перерыва.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Перерыв или null.</returns>
    Task<Break?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Пакетная выборка перерывов по id.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Найденные перерывы, ключ — id.</returns>
    Task<Dictionary<Guid, Break>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Перерывы одного сотрудника, ещё открытые (BR10 допускает не больше одного).
    /// </summary>
    /// <param name="employeeId">Владелец перерывов.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Открытые перерывы, ключ — id.</returns>
    Task<Dictionary<Guid, Break>> GetUnfinishedForEmployeeAsync(Guid employeeId, CancellationToken cancellationToken);

    /// <summary>
    /// Все перерывы одного рабочего дня, открытые и завершённые — запрос, который позволяет
    /// сервису суммировать и перечислять их, не получая ids.
    /// </summary>
    /// <param name="workDayId">День, перерывы которого нужны.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Перерывы дня в порядке, который вернул хранилище; порядок не гарантирован.</returns>
    Task<IEnumerable<Break>> GetByWorkDayIdAsync(Guid workDayId, CancellationToken ct = default);

    /// <summary>
    /// Сохраняет перерыв как есть: вставка либо обновление.
    /// </summary>
    /// <param name="workBreak">Перерыв для сохранения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(Break workBreak, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление перерыва.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого перерыва.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
