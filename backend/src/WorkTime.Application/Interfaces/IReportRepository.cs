using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище текстовых отчётов завершённых дней, адресуемое по дню, а не по
/// идентификатору отчёта, который выдумывает вызывающий.
/// </summary>
public interface IReportRepository
{
    /// <summary>
    /// Отчёт по идентификатору или null, если он отсутствует.
    /// </summary>
    /// <param name="id">Идентификатор отчёта.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Отчёт или null.</returns>
    Task<Report?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Пакетная выборка отчётов по идентификаторам.
    /// </summary>
    /// <param name="ids">Идентификаторы отчётов для выборки.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Найденные отчёты, ключ — идентификатор отчёта.</returns>
    Task<Dictionary<Guid, Report>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Отчёт рабочего дня — не больше одного на день — чтобы сервис находил его и
    /// обновлял, не получая идентификатора отчёта.
    /// </summary>
    /// <param name="workDayId">День, отчёт которого нужен.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Отчёт дня или null.</returns>
    Task<Report?> GetForWorkDayAsync(Guid workDayId, CancellationToken ct = default);

    /// <summary>
    /// Сохраняет отчёт как есть: вставка или обновление.
    /// </summary>
    /// <param name="report">Отчёт для сохранения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(Report report, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление отчёта.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого отчёта.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
    /// <summary>
    /// Все отчёты без фильтра — только для служебных обходов.
    /// </summary>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Все сохранённые отчёты.</returns>
    Task<IEnumerable<Report>> GetAllAsync(
        CancellationToken cancellationToken);
}
