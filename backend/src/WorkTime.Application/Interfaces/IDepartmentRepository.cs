using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище дерева подразделений: узлы по id, дочерние узлы и всё дерево.
/// </summary>
public interface IDepartmentRepository
{
    /// <summary>
    /// Подразделение по id или null, если его нет.
    /// </summary>
    /// <param name="id">Идентификатор подразделения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Подразделение или null.</returns>
    Task<Department?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Пакетная выборка подразделений по id.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Найденные подразделения, ключ — id.</returns>
    Task<Dictionary<Guid, Department>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken);

    /// <summary>
    /// Подразделения непосредственно под одним родителем — обход иерархии для группировки BR16/BR19.
    /// </summary>
    /// <param name="parentId">Родительский узел, дочерние узлы которого нужны.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Дочерние подразделения родителя.</returns>
    Task<IEnumerable<Department>> GetChildrenOfAsync(Guid parentId, CancellationToken ct = default);

    // Административный контроллер перечисляет дерево отделов.
    /// <summary>
    /// Все подразделения, включая верхнего уровня — без этого узлы без родителя
    /// недостижимы через <see cref="GetChildrenOfAsync"/>.
    /// </summary>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Все подразделения.</returns>
    Task<IEnumerable<Department>> GetAllAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Сохраняет подразделение как есть: вставка нового или обновление по id.
    /// </summary>
    /// <param name="department">Подразделение для сохранения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(Department department, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление подразделения.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого подразделения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
