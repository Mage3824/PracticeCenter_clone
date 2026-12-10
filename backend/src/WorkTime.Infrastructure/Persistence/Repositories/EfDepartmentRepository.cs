using Microsoft.EntityFrameworkCore;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="IDepartmentRepository"/> поверх таблицы <c>departments</c>.
/// </summary>
/// <remarks>
/// Иерархия хранится ссылкой <c>Department.ParentId</c>; рекурсивного спуска в репозитории нет
/// (как у эталона). <c>GetChildrenOfAsync</c> исключает верхний уровень: <c>parent_id IS NULL</c>
/// ни с каким <c>parentId</c> не совпадает, в том числе с <see cref="Guid.Empty"/>.
/// <see cref="DbUpdateConcurrencyException"/> не перехватывается и доходит до промежуточного слоя (фаза 5).
/// </remarks>
public sealed class EfDepartmentRepository : IDepartmentRepository
{
    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живут подразделения.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfDepartmentRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Выборка подразделения по его идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Подразделение по идентификатору или <c>null</c>, если оно не найдено.</returns>
    public async Task<Department?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.Departments.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Пакетная выборка подразделений по набору идентификаторов одним запросом.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Найденные подразделения, ключ — их id; отсутствующие id не включены.</returns>
    public async Task<Dictionary<Guid, Department>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
    {
        var keys = ids.Keys.ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, Department>();
        }

        var found = await _db.Departments.Where(e => keys.Contains(e.Id)).ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Выборка непосредственных дочерних подразделений заданного родителя.
    /// </summary>
    /// <param name="parentId">Идентификатор родительского узла; Guid.Empty — узлы верхнего уровня.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Непосредственные дочерние подразделения; пустая последовательность для отдела-листа.</returns>
    public async Task<IEnumerable<Department>> GetChildrenOfAsync(
        Guid parentId,
        CancellationToken cancellationToken)
    {
        return await _db.Departments
            .Where(e => e.ParentId != null && e.ParentId == parentId)
            // [4b] без ORDER BY — как в эталоне: DevRepositories.Users.cs:175-189
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Выборка всех подразделений таблицы одним списком.
    /// </summary>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Все подразделения без фильтра и сортировки — служебный список для построения дерева.</returns>
    public async Task<IEnumerable<Department>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await _db.Departments.ToListAsync(cancellationToken); // [4b] как в эталоне: DevRepositories.Users.cs:193
    }

    /// <summary>
    /// Сохраняет подразделение: новый добавляется, существующий обновляется на месте.
    /// </summary>
    /// <param name="department">Сохраняемое подразделение.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(Department department, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(department.Id, nameof(Department), "DevRepositories.Users.cs:201"); // [4b] эталон Guid не генерирует
        var tracked = await _db.Departments.FindAsync([department.Id], cancellationToken);

        if (tracked is null)
        {
            _db.Departments.Add(department);
        }
        else
        {
            ApplyOnto(department, tracked);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Удаляет подразделение по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // Один DELETE без SELECT (ExecuteDeleteAsync): отсутствующий id — тихий пустой результат,
        // как Remove/TryRemove у эталона; ошибка FK при удалении родителя уходит выше как есть.
        await EfRepositorySupport.ExecuteDeleteAsync(_db.Departments.Where(e => e.Id == id), cancellationToken);
    }

    /// <summary>
    /// Переносит значения из присланного подразделения в отслеживаемый контекстом экземпляр.
    /// </summary>
    /// <param name="source">Подразделение, присланное вызывающим кодом.</param>
    /// <param name="target">Экземпляр, отслеживаемый контекстом.</param>
    /// <returns></returns>
    private static void ApplyOnto(Department source, Department target)
    {
        target.Name = source.Name;
        target.ParentId = source.ParentId;
    }
}
