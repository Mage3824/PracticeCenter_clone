using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище аккаунтов: поиск по id, имени и логину, список сотрудников подразделения и
/// путь записи, используемый администрацией и счётчиками входа.
/// </summary>
public interface IUserRepository
{
    /// <summary>
    /// Аккаунт по id или null, если его нет.
    /// </summary>
    /// <param name="id">Идентификатор аккаунта.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Аккаунт или null.</returns>
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Пакетная выборка аккаунтов по id.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Найденные аккаунты, ключ — id; отсутствующие id просто отсутствуют.</returns>
    Task<Dictionary<Guid, User>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Активные аккаунты, подходящие под отображаемое имя.
    /// </summary>
    /// <param name="name">Отображаемое имя для поиска.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Подходящие активные аккаунты, ключ — имя.</returns>
    Task<Dictionary<String, User>> GetActiveByNameAsync(String name, CancellationToken cancellationToken);

    // Не поиск по подстроке — используется на экране входа.
    /// <summary>
    /// Аккаунт с точным логином или null, если такого аккаунта нет.
    /// </summary>
    /// <param name="login">Логин для точного совпадения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Аккаунт или null.</returns>
    Task<User?> GetByLoginAsync(String login, CancellationToken cancellationToken);

    /// <summary>
    /// Активные аккаунты одного подразделения — строки BR16 таблицы отчёта, выбираемые
    /// хранилищем, а не собираемые вызывающим.
    /// </summary>
    /// <param name="departmentId">Подразделение для фильтра; Guid.Empty означает все активные аккаунты системы.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Активные аккаунты подразделения (или всей системы).</returns>
    Task<IEnumerable<User>> GetActiveEmployeesInDepartmentAsync(
        Guid departmentId,
        CancellationToken ct = default);

    // Чтение всех записей принадлежит контракту репозитория, а не вызывающему коду.
    /// <summary>
    /// Все аккаунты, включая деактивированные — администрация нуждается в них, потому что
    /// BR24 сохраняет деактивированные записи в системе.
    /// </summary>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Все аккаунты.</returns>
    Task<IEnumerable<User>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Сохраняет аккаунт как есть: вставка или обновление по id.
    /// </summary>
    /// <param name="user">Аккаунт для сохранения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(User user, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление аккаунта.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого аккаунта.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
