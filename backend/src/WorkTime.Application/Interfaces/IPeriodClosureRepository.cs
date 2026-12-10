using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище закрытий расчётных периодов, адресуемое по подразделению и календарному месяцу.
/// </summary>
public interface IPeriodClosureRepository
{
    /// <summary>
    /// Закрытие по id или null, если его нет.
    /// </summary>
    /// <param name="id">Идентификатор закрытия.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Закрытие или null.</returns>
    Task<PeriodClosure?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Пакетная выборка закрытий по id.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Найденные закрытия, ключ — id.</returns>
    Task<Dictionary<Guid, PeriodClosure>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Сейчас открытое закрытие одного подразделения.
    /// </summary>
    /// <param name="departmentId">Подразделение, закрытие которого нужно.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Открытое закрытие или null, если у подразделения его нет.</returns>
    Task<PeriodClosure?> GetActiveForDepartmentAsync(Guid departmentId, CancellationToken cancellationToken);

    /// <summary>
    /// Все закрытия одного подразделения, открытые и закрытые — чтобы администратор нашёл
    /// закрытое, которое нужно заново открыть по BR23.2.
    /// </summary>
    /// <param name="departmentId">Подразделение, закрытия которого нужны.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Закрытия, ключ — id.</returns>
    Task<Dictionary<Guid, PeriodClosure>> GetAllForDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Закрытие, стоящее за один календарный месяц одного подразделения — экспорт BR18
    /// произвольного периода.
    /// </summary>
    /// <param name="departmentId">Подразделение, закрытие которого нужно.</param>
    /// <param name="year">Календарный год месяца.</param>
    /// <param name="month">Календарный месяц (1-12).</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Закрытие или null, если у подразделения нет закрытия для этого месяца.</returns>
    Task<PeriodClosure?> GetForDepartmentOnMonthAsync(
        Guid departmentId,
        int year,
        int month,
        CancellationToken cancellationToken);

    /// <summary>
    /// Сохраняет закрытие: вставка нового или изменение существующего.
    /// </summary>
    /// <param name="periodClosure">Закрытие для сохранения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(PeriodClosure periodClosure, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление закрытия.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого закрытия.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
