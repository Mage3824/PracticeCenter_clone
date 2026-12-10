// Бизнес-логика переехала сюда из DepartmentsController: контроллеры зависят только от
// сервисов, не от репозиториев.
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Exceptions;
namespace WorkTime.Application.Services;

/// <summary>
/// Отделы: создание, чтение, правка и удаление поверх хранилища отделов, людей и журнала событий.
/// Дерево BR16/BR19 — родитель должен существовать и не быть самим отделом; удаление проверяет детей и сотрудников.
/// </summary>
public class DepartmentService
{
    private readonly IDepartmentRepository _departments;

    private readonly IUserRepository _users;

    private readonly AuditLogService _auditLogs;

    /// <summary>
    /// Создаёт сервис поверх хранилища отделов, хранилища людей (гейт удаления) и журнала событий.
    /// </summary>
    /// <param name="departments">Хранилище отделов.</param>
    /// <param name="users">Хранилище людей: отдел с активными сотрудниками не удаляется.</param>
    /// <param name="auditLogs">Журнал событий BR29/BR30.</param>
    /// <returns></returns>
    public DepartmentService(
        IDepartmentRepository departments,
        IUserRepository users,
        AuditLogService auditLogs)
    {
        _departments = departments;
        _users = users;
        _auditLogs = auditLogs;
    }

    /// <summary>
    /// Весь список отделов: верхние узлы (ParentId = null) иначе недостижимы через детей.
    /// </summary>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Весь отдел: верхние узлы, ветки и листья; порядок не гарантируется.</returns>
    public async Task<IEnumerable<Department>> ListAsync(CancellationToken cancellationToken)
    {
        return await _departments.GetAllAsync(cancellationToken);
    }

    // Аудит 3.3: раньше весь список и одиночный узел были доступны руководителю без ограничений;
    // отказ Api-слой отдаёт как 403 до чтения узла.
    /// <summary>
    /// Список подразделений в области видимости вызывающего: администратор — вся структура,
    /// руководитель — своё подразделение и его поддерево.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Подразделения, которые вызывающий вправе читать; пустая коллекция для руководителя без подразделения.</returns>
    /// <remarks>Обход дерева идёт с защитой от цикла: каждый узел добавляется один раз. Руководитель без подразделения получает пустую коллекцию, а не исключение — запрос пригоден, область видимости просто пуста.</remarks>
    public async Task<IEnumerable<Department>> ListVisibleForCallerAsync(
        ActorContext caller,
        CancellationToken cancellationToken)
    {
        var all = await _departments.GetAllAsync(cancellationToken);

        if (caller.Role != UserRole.Manager)
        {
            return all;
        }

        if (caller.DepartmentId == default)
        {
            return Enumerable.Empty<Department>();
        }

        var visible = new List<Department>();
        var added = new HashSet<Guid>();
        var pending = new List<Guid> { caller.DepartmentId };

        while (pending.Count > 0)
        {
            var parentId = pending[pending.Count - 1];
            pending.RemoveAt(pending.Count - 1);

            foreach (var department in all)
            {
                if (department.Id == parentId && added.Add(department.Id))
                {
                    visible.Add(department);
                }
                else if (department.ParentId == parentId)
                {
                    pending.Add(department.Id);
                }
            }
        }

        return visible;
    }

    /// <summary>
    /// Право вызывающего читать один узел дерева: администратор — любой узел, руководитель —
    /// только своё подразделение и непосредственные дети своего подразделения.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="departmentId">Подразделение, которое собираются прочитать.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>true — чтение разрешено; false — узел вне области видимости вызывающего.</returns>
    /// <remarks>Неизвестный идентификатор бросает EntityNotFoundException (404), поэтому отказ области видимости не выдаёт существование чужого узла. Неизвестная роль права чтения дерева не имеет.</remarks>
    public async Task<bool> CanReadDepartmentAsync(
        ActorContext caller,
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var department = await RequireDepartmentAsync(departmentId, cancellationToken);

        if (caller.Role == UserRole.Admin)
        {
            return true;
        }

        if (caller.Role == UserRole.Manager)
        {
            return department.Id == caller.DepartmentId || department.ParentId == caller.DepartmentId;
        }

        return false;
    }

    /// <summary>
    /// Отдел по идентификатору; тот же путь используется для детей и для проверки родителя при создании и правке.
    /// </summary>
    /// <param name="departmentId">Искомый отдел.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Найденный отдел.</returns>
    /// <remarks>Отсутствующий идентификатор — EntityNotFoundException (404).</remarks>
    public async Task<Department> GetAsync(Guid departmentId, CancellationToken cancellationToken)
    {
        return await RequireDepartmentAsync(departmentId, cancellationToken);
    }

    /// <summary>
    /// Непосредственные дети отдела — дерево BR16/BR19.
    /// </summary>
    /// <param name="departmentId">Родитель, детей которого читают.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Дети отдела.</returns>
    /// <remarks>Родитель читается перед списком: несуществующий родитель даёт 404, а не пустой список.</remarks>
    public async Task<IEnumerable<Department>> ListChildrenAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        await RequireDepartmentAsync(departmentId, cancellationToken);
        return await _departments.GetChildrenOfAsync(departmentId, cancellationToken);
    }

    /// <summary>
    /// Создаёт отдел из черновика (BR16/BR19) и пишет изменение в журнал (BR29/BR30).
    /// </summary>
    /// <param name="draft">Имя и родитель нового отдела.</param>
    /// <param name="actorId">Администратор, создающий отдел.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Созданный отдел.</returns>
    /// <remarks>Пустое имя — ArgumentException FIELD_MISSING; отсутствующий родитель — EntityNotFoundException; отдел, указанный как собственный родитель — BusinessRuleException SELF_PARENT.</remarks>
    public async Task<Department> CreateAsync(
        CreateDepartmentDraft draft,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var name = RequireText(draft.Name, "name");
        var parentId = draft.ParentId;

        if (parentId != null)
        {
            await RequireDepartmentAsync(parentId.Value, cancellationToken);
        }

        var department = new Department
        {
            Id = Guid.NewGuid(),
            Name = name,
            ParentId = parentId,
        };

        await _departments.SaveAsync(department, cancellationToken);
        // BR29/BR30: создание отдела — JSON-снапшот после создания.
        await _auditLogs.WriteCreateAsync(actorId, "Department", department.Id, DepartmentSnapshot(department), cancellationToken);

        return department;
    }

    /// <summary>
    /// Правка отдела из черновика: поля, которые не пришли, остаются прежними.
    /// </summary>
    /// <param name="departmentId">Правимый отдел.</param>
    /// <param name="draft">Новые имя и родитель; null означает «оставить как было».</param>
    /// <param name="actorId">Администратор, который правит.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Правленный отдел.</returns>
    /// <remarks>Синтаксические ошибки проверяются до мутации; новый родитель должен существовать и не быть самим отделом.</remarks>
    /// <exception cref="System.ArgumentException">Данные обновления некорректны: пустое название или родитель, создающий цикл в дереве.</exception>
    public async Task<Department> UpdateAsync(
        Guid departmentId,
        UpdateDepartmentDraft draft,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var department = await RequireDepartmentAsync(departmentId, cancellationToken);
        var before = DepartmentSnapshot(department);

        if (draft.Name != null)
        {
            department.Name = RequireText(draft.Name, "name");
        }

        if (draft.ParentId != null)
        {
            if (draft.ParentId.Value == departmentId)
            {
                throw new ArgumentException(
                    "Отдел не может быть сам себе родительским.",
                    paramName: "SELF_PARENT");
            }

            await RequireDepartmentAsync(draft.ParentId.Value, cancellationToken);
            department.ParentId = draft.ParentId.Value;
        }

        await _departments.SaveAsync(department, cancellationToken);
        // BR29/BR30: правка отдела — JSON до и после.
        await _auditLogs.WriteUpdateAsync(actorId, "Department", department.Id, before, DepartmentSnapshot(department), cancellationToken);

        return department;
    }

    /// <summary>
    /// Удаляет отдел, сначала проверив дерево и людей (BR16/BR19, BR29/BR30).
    /// </summary>
    /// <param name="departmentId">Удаляемый отдел.</param>
    /// <param name="actorId">Администратор, который удаляет.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns></returns>
    /// <remarks>Отдел с подчинёнными или с активными сотрудниками не удаляется: иначе повисают ParentId детей и ссылки на несуществующий отдел.</remarks>
    public async Task DeleteAsync(Guid departmentId, Guid actorId, CancellationToken cancellationToken)
    {
        var department = await RequireDepartmentAsync(departmentId, cancellationToken);

        // Удаление отдела с подчинёнными оставило бы их ParentId висящим — сначала дерево.
        var children = await _departments.GetChildrenOfAsync(departmentId, cancellationToken);
        foreach (var unused in children)
        {
            throw new BusinessRuleException(
                "DEPARTMENT_HAS_CHILDREN",
                "Перед удалением отдела переместите или удалите подчинённые отделы.");
        }

        var employees = await _users.GetActiveEmployeesInDepartmentAsync(departmentId, cancellationToken);
        foreach (var unused in employees)
        {
            throw new BusinessRuleException(
                "DEPARTMENT_HAS_EMPLOYEES",
                "Сначала переведите сотрудников этого отдела в другой отдел.");
        }

        // BR29/BR30: снапшот до удаления, запись после успешного удаления — при отказе удаления
        // журнал не утверждает, что живой отдел удалён.
        var before = DepartmentSnapshot(department);

        await _departments.DeleteAsync(departmentId, cancellationToken);

        await _auditLogs.WriteDeleteAsync(actorId, "Department", departmentId, before, cancellationToken);
    }

    private async Task<Department> RequireDepartmentAsync(Guid departmentId, CancellationToken cancellationToken)
    {
        var department = await _departments.GetByIdAsync(departmentId, cancellationToken);
        if (department == null)
        {
            throw new EntityNotFoundException(departmentId, "Department");
        }

        return department;
    }

    // Синтаксический контроль поля, который раньше делал контроллер через RequestParsers:
    // то же сообщение и тот же код в paramName (Application-слой не ссылается на Api-слой).
    private static string RequireText(string? text, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException(
                "Поле «" + fieldName + "» обязательно.",
                paramName: "FIELD_MISSING");
        }

        return text!;
    }

    // Снапшот отдела для журнала до/после (BR29/BR30): компактный JSON делает AuditLogService.
    private static object DepartmentSnapshot(Department department)
    {
        return new
        {
            name = department.Name,
            parentId = department.ParentId,
        };
    }
}
