using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище статусов отсутствий, адресуемое по сотруднику, дате и закрытию периода.
/// </summary>
public interface IAbsenceRepository
{
    /// <summary>
    /// Запись отсутствия по id или null, если её нет.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Запись или null.</returns>
    Task<Absence?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Пакетная выборка записей отсутствий по id.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Найденные записи, ключ — id.</returns>
    Task<Dictionary<Guid, Absence>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Записи отсутствий, сгруппированные под одним закрытием периода.
    /// </summary>
    /// <param name="periodClosureId">Закрытие, к которому относятся записи.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Записи, ключ — id.</returns>
    Task<Dictionary<Guid, Absence>> GetForPeriodClosureAsync(Guid periodClosureId, CancellationToken cancellationToken);

    /// <summary>
    /// Записи отсутствий любого сотрудника внутри окна с включением краёв — это
    /// источник колонки BR26 в месячном отчёте.
    /// </summary>
    /// <param name="startDate">Первая дата окна, включительно.</param>
    /// <param name="endDate">Последняя дата окна, включительно.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Записи внутри окна.</returns>
    Task<IEnumerable<Absence>> GetByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken ct = default);

    /// <summary>
    /// Записи отсутствий одного сотрудника на одну календарную дату — поиск BR26/BR27 и
    /// проверка запрета старта дня BR27.
    /// </summary>
    /// <param name="employeeId">Сотрудник, записи которого нужны.</param>
    /// <param name="date">Календарная дата для поиска.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Записи для этого сотрудника и даты.</returns>
    Task<IEnumerable<Absence>> GetForEmployeeOnDateAsync(Guid employeeId, DateTime date, CancellationToken ct = default);

    /// <summary>
    /// Сохраняет запись отсутствия как есть: вставка либо обновление.
    /// </summary>
    /// <param name="absence">Запись для сохранения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(Absence absence, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление записи отсутствия.
    /// </summary>
    /// <param name="id">Идентификатор удаляемой записи.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
