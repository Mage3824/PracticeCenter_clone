// Бизнес-логика переехала сюда из UsersController: контроллеры зависят только от сервисов.
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Exceptions;
namespace WorkTime.Application.Services;

/// <summary>
/// Учётные записи: создание, чтение, правка и удаление, деактивация (BR24), досрочная разблокировка (BR35)
/// и гейт BR20 — в системе должен остаться хотя бы один активный администратор. Права по BR19 проверяет Api-слой.
/// </summary>
public class UserService
{
    private readonly IUserRepository _users;

    private readonly IDepartmentRepository _departments;

    private readonly AuditLogService _auditLogs;

    /// <summary>
    /// Создаёт сервис поверх хранилища учётных записей, хранилища отделов и журнала событий.
    /// </summary>
    /// <param name="users">Хранилище учётных записей.</param>
    /// <param name="departments">Хранилище отделов: отдел новой записи должен существовать.</param>
    /// <param name="auditLogs">Журнал событий BR29/BR30.</param>
    /// <returns></returns>
    public UserService(IUserRepository users, IDepartmentRepository departments, AuditLogService auditLogs)
    {
        _users = users;
        _departments = departments;
        _auditLogs = auditLogs;
    }

    // Отказ сотрудника отдаётся как 403: Api-слой спрашивает CanListUsersAsync до вызова,
    // иначе бросок внутри сервиса попал бы в конверт промежуточного обработчика как 409.
    /// <summary>
    /// Право вызывающего читать список учётных записей: администратор и руководитель — да,
    /// сотрудник и неизвестная роль — нет (BR19). Подразделение на право не влияет.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу; право читается из роли, поэтому хранилище не затрагивается.</param>
    /// <returns>true — список доступен вызывающему; false — вызывающий сотрудник или неизвестная роль (BR19).</returns>
    public Task<bool> CanListUsersAsync(ActorContext caller, CancellationToken cancellationToken)
    {
        var allowed = caller.Role == UserRole.Admin || caller.Role == UserRole.Manager;

        return Task.FromResult(allowed);
    }

    /// <summary>
    /// Список учётных записей по имени; по умолчанию только активные (BR24). Область видимости
    /// задаёт роль вызывающего: администратор — вся система, руководитель — своё подразделение.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса: его роль и подразделение задают область видимости.</param>
    /// <param name="name">Фильтр по отображаемому имени; null или пусто — без фильтра.</param>
    /// <param name="includeInactive">true добавляет деактивированные — нужно администратору для обслуживания.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Записи, подходящие под критерии и доступные вызывающему; пустая коллекция для руководителя без подразделения.</returns>
    /// <remarks>Вызывающий приходит в контексте, который разрешил промежуточный обработчик Api-слоя: его строка users не перечитывается. Сотрудник бросает BusinessRuleException BR19: политика ManagerOrAdmin не пускает его к эндпоинту, а Api-слой отдаёт отказ как 403 по предикату CanListUsersAsync, поэтому бросок — страховка прямого вызова сервиса (в конверте промежуточного обработчика BR19 даёт 409). Руководитель без подразделения получает пустую коллекцию, а не исключение: запрос корректен, просто область видимости пуста.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Запрос выходит за пределы видимого поддерева отделов вызывающего.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Отдел списка не найден.</exception>
    public async Task<IEnumerable<User>> ListUsersAsync(
        ActorContext caller,
        string? name,
        bool includeInactive,
        CancellationToken cancellationToken)
    {

        // BR19: список учётных записей читают только администратор и руководитель.
        if (!await CanListUsersAsync(caller, cancellationToken))
        {
            throw new BusinessRuleException(
                "BR19",
                "Список учётных записей доступен только администратору и руководителю.");
        }

        // Руководитель без подразделения не покрывает ни одной учётной записи: пустая
        // коллекция вместо исключения — запрос пригоден, область видимости просто пуста.
        if (caller.Role == UserRole.Manager && caller.DepartmentId == default)
        {
            return Enumerable.Empty<User>();
        }

        if (includeInactive)
        {
            var all = await _users.GetAllAsync(cancellationToken);

            return caller.Role == UserRole.Admin
                ? all
                : all.Where(user => user.DepartmentId == caller.DepartmentId);
        }

        var found = await _users.GetActiveByNameAsync(name ?? string.Empty, cancellationToken);

        return caller.Role == UserRole.Admin
            ? found.Values
            : found.Values.Where(user => user.DepartmentId == caller.DepartmentId);
    }

    // Единственное чтение строки users на запрос: этот же путь разрешает вызывающего
    // в ActorResolutionMiddleware.
    /// <summary>
    /// Учётная запись по id; её же читает промежуточный обработчик, разрешающий вызывающего запроса.
    /// </summary>
    /// <param name="userId">Искомая учётная запись.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Найденная учётная запись.</returns>
    /// <remarks>Неизвестный id — EntityNotFoundException (404).</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Пользователь с этим идентификатором не найден.</exception>
    public async Task<User> GetKnownUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            throw new EntityNotFoundException(userId, "User");
        }

        return user;
    }

    // Семантика повторяет AbsenceService.CanReadEmployeeAsync; Api-слой спрашивает этот
    // предикат до чтения и отдаёт отказ как 403.
    /// <summary>
    /// Право вызывающего читать одну учётную запись: администратор — любую, руководитель — только
    /// учётную запись своего подразделения, сотрудник — только свою.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="targetUserId">Учётная запись, которую собираются прочитать.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>true — чтение разрешено; false — учётная запись вне области видимости вызывающего.</returns>
    /// <remarks>Сотрудник, читающий себя, не проверяется повторным чтением цели: чужой id отвергается до обращения к хранилищу, чтобы отказ не выдавал существование чужого id. Для руководителя и администратора неизвестная учётная запись бросает EntityNotFoundException (404). Руководитель без подразделения получает отказ — предикат IsInManagerScope. Неизвестная роль права чтения не имеет.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Пользователь, которого нужно прочитать, не найден.</exception>
    public async Task<bool> CanReadUserAsync(
        ActorContext caller,
        Guid targetUserId,
        CancellationToken cancellationToken)
    {
        // Сотрудник читает только себя: сравнение по субъекту токена, без чтения цели.
        if (caller.Role == UserRole.Employee)
        {
            return targetUserId == caller.Id;
        }

        var target = await _users.GetByIdAsync(targetUserId, cancellationToken)
            ?? throw new EntityNotFoundException(targetUserId, "User");

        if (caller.Role == UserRole.Admin)
        {
            return true;
        }

        if (caller.Role == UserRole.Manager)
        {
            return IsInManagerScope(caller, target);
        }

        // Неизвестная роль: чтения учётных записей ни у кого — отказ по умолчанию.
        return false;
    }

    // Единственное место, где сравниваются подразделения вызывающего и цели: «без подразделения»
    // выражено Guid.Empty (User.DepartmentId), поэтому сравнение с default покрывает его.
    private static bool IsInManagerScope(ActorContext caller, User target)
    {
        if (caller.DepartmentId == default || target.DepartmentId == default)
        {
            return false;
        }

        return caller.DepartmentId == target.DepartmentId;
    }

    /// <summary>
    /// Активные сотрудники одного отдела — строки отчёта BR16, которые выбирает репозиторий.
    /// </summary>
    /// <param name="departmentId">Отдел; Guid.Empty означает всех активных сотрудников системы.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Активные сотрудники отдела.</returns>
    /// <remarks>Используется гейтом удаления отдела: отдел с людьми не удаляется.</remarks>
    public async Task<IEnumerable<User>> GetActiveEmployeesInDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        return await _users.GetActiveEmployeesInDepartmentAsync(departmentId, cancellationToken);
    }

    /// <summary>
    /// Создаёт учётную запись из черновика; пароль пишется хешем (BR34), правка идёт в журнал (BR29/BR30).
    /// </summary>
    /// <param name="draft">Логин, имя, пароль, роль и отдел новой записи.</param>
    /// <param name="actorId">Администратор, создающий запись.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Созданная запись — с хешем вместо открытого пароля.</returns>
    /// <remarks>Пустые поля — ArgumentException с кодом в paramName; неизвестный отдел — EntityNotFoundException; роль вне списка — свой код.</remarks>
    /// <exception cref="System.ArgumentException">Логин, роль или подразделение некорректны.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Логин уже занят или правила учётных записей нарушены.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Подразделение нового сотрудника не найдено.</exception>
    public async Task<User> CreateUserAsync(
        CreateUserDraft draft,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var login = RequireText(draft.Login, "login");
        var fullName = RequireText(draft.FullName, "fullName");
        var password = RequireText(draft.Password, "password");
        var role = ParseUserRole(draft.Role);
        var departmentId = draft.DepartmentId ?? throw new ArgumentException(
            "Поле «departmentId» обязательно.",
            paramName: "DEPARTMENT_ID_REQUIRED");

        var department = await _departments.GetByIdAsync(departmentId, cancellationToken);
        if (department == null)
        {
            throw new EntityNotFoundException(departmentId, "Department");
        }

        var taken = await _users.GetByLoginAsync(login, cancellationToken);
        if (taken != null)
        {
            throw new BusinessRuleException("USER_LOGIN_TAKEN", "Этот логин уже используется другим аккаунтом.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Login = login,
            // BR34: пароль пишется хешем PasswordHasher — открытый пароль не храним.
            PasswordHash = PasswordHasher.Hash(password),
            FullName = fullName,
            Role = role,
            DepartmentId = departmentId,
            IsActive = true,
            FailedLoginAttempts = 0,
            Locked = false,
            LockedUntil = null,
        };

        await _users.SaveAsync(user, cancellationToken);

        // BR29/BR30: создание учётной записи — JSON-снапшот после создания.
        await _auditLogs.WriteCreateAsync(actorId, "User", user.Id, UserSnapshot(user), cancellationToken);

        return user;
    }

    /// <summary>
    /// Правка учётной записи из черновика: поля, которые не пришли, остаются прежними.
    /// </summary>
    /// <param name="userId">Правимая учётная запись.</param>
    /// <param name="draft">Новые роль, активность, отдел и имя; null означает «оставить как было».</param>
    /// <param name="actorId">Администратор, который правит.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Правленная запись.</returns>
    /// <remarks>Значения проверяются до мутации; правка, снимающая роль администратора или деактивирующая его, проходит гейт BR20 по состоянию ДО правки.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Изменяемый пользователь не найден.</exception>
    public async Task<User> UpdateUserAsync(
        Guid userId,
        UpdateUserDraft draft,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var user = await GetKnownUserAsync(userId, cancellationToken);
        var before = UserSnapshot(user);

        // Значения готовятся до правки: сначала синтаксические ошибки (400), потом мутация.
        var nextRole = draft.Role == null
            ? user.Role
            : ParseUserRole(draft.Role);
        var nextIsActive = draft.IsActive ?? user.IsActive;

        Guid? nextDepartmentId = null;
        if (draft.DepartmentId != null)
        {
            var department = await _departments.GetByIdAsync(draft.DepartmentId.Value, cancellationToken);
            if (department == null)
            {
                throw new EntityNotFoundException(draft.DepartmentId.Value, "Department");
            }

            nextDepartmentId = draft.DepartmentId.Value;
        }

        // BR20: правка снимает роль администратора или деактивирует его (состояние ДО правки).
        var removesActiveAdmin = user.Role == UserRole.Admin && user.IsActive
            && (nextRole != UserRole.Admin || !nextIsActive);

        // Правка аудита 3.2/3.3: мьютекс учётных записей убран, гейт BR20 и запись идут через await.
        if (removesActiveAdmin)
        {
            await GuardLastActiveAdminAsync(user.Id, user.Role, user.IsActive, cancellationToken);
        }

        if (draft.FullName != null)
        {
            user.FullName = RequireText(draft.FullName, "fullName");
        }

        if (nextDepartmentId != null)
        {
            user.DepartmentId = nextDepartmentId.Value;
        }

        user.Role = nextRole;
        user.IsActive = nextIsActive;

        await _users.SaveAsync(user, cancellationToken);

        // BR29/BR30: правка учётной записи — JSON до и после.
        await _auditLogs.WriteUpdateAsync(actorId, "User", user.Id, before, UserSnapshot(user), cancellationToken);

        return user;
    }

    /// <summary>
    /// Удаляет учётную запись (BR20, BR29/BR30).
    /// </summary>
    /// <param name="userId">Удаляемая учётная запись.</param>
    /// <param name="actorId">Администратор, который удаляет.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns></returns>
    /// <remarks>Удаление последнего активного администратора запрещено — BusinessRuleException BR20.</remarks>
    public async Task DeleteUserAsync(Guid userId, Guid actorId, CancellationToken cancellationToken)
    {
        var user = await GetKnownUserAsync(userId, cancellationToken);

        // BR20: удаление последнего активного администратора запрещено.
        // Правка аудита 3.2/3.3: мьютекс убран, проверка и удаление идут через await.
        await GuardLastActiveAdminAsync(user.Id, user.Role, user.IsActive, cancellationToken);

        // Порядок снимок → удаление → запись журнала: снапшот до удаления, запись после успешного
        // удаления, поэтому отказ удаления не утверждает в журнале, что пользователь удалён (BR30).
        var before = UserSnapshot(user);

        await _users.DeleteAsync(userId, cancellationToken);

        await _auditLogs.WriteDeleteAsync(actorId, "User", userId, before, cancellationToken);
    }

    /// <summary>
    /// Блокирует доступ, сохраняя саму запись и все её исторические данные (BR24).
    /// </summary>
    /// <param name="userId">Деактивируемая учётная запись.</param>
    /// <param name="actorId">Администратор, который деактивирует.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Запись с заблокированным доступом.</returns>
    /// <remarks>Деактивация последнего активного администратора запрещена (BR20).</remarks>
    public async Task<User> DeactivateUserAsync(Guid userId, Guid actorId, CancellationToken cancellationToken)
    {
        var user = await GetKnownUserAsync(userId, cancellationToken);

        // BR20: деактивация последнего активного администратора запрещена (BR24 для остальных).
        // Правка аудита 3.2/3.3: мьютекс убран, проверка и запись идут через await.
        await GuardLastActiveAdminAsync(user.Id, user.Role, user.IsActive, cancellationToken);

        var before = UserSnapshot(user);

        user.IsActive = false;
        await _users.SaveAsync(user, cancellationToken);

        // BR24 + BR29/BR30: деактивация — правка с JSON до и после.
        await _auditLogs.WriteUpdateAsync(actorId, "User", userId, before, UserSnapshot(user), cancellationToken);

        return user;
    }

    /// <summary>
    /// Досрочная разблокировка учётной записи — право администратора (BR35).
    /// </summary>
    /// <param name="userId">Разблокируемая учётная запись.</param>
    /// <param name="actorId">Администратор, который разблокирует.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Запись со снятой блокировкой и обнулённым счётчиком попыток.</returns>
    public async Task<User> UnlockUserAsync(Guid userId, Guid actorId, CancellationToken cancellationToken)
    {
        var user = await GetKnownUserAsync(userId, cancellationToken);
        var before = UserSnapshot(user);

        user.FailedLoginAttempts = 0;
        user.Locked = false;
        user.LockedUntil = null;

        await _users.SaveAsync(user, cancellationToken);
        // BR35 + BR29/BR30: разблокировка — правка с JSON до и после.
        await _auditLogs.WriteUpdateAsync(actorId, "User", userId, before, UserSnapshot(user), cancellationToken);

        return user;
    }

    // BR20: в системе должен остаться хотя бы один активный администратор; состояние передаётся ДО правки.
    // Правка аудита 3.2/3.3: метод полностью асинхронный, мьютекс учётных записей убран.
    private async Task GuardLastActiveAdminAsync(
        Guid targetId,
        UserRole role,
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (role != UserRole.Admin || !isActive)
        {
            return;
        }

        var activeAdmins = 0;
        foreach (var candidate in await _users.GetAllAsync(cancellationToken))
        {
            if (candidate.Id != targetId && candidate.Role == UserRole.Admin && candidate.IsActive)
            {
                activeAdmins++;
            }
        }

        if (activeAdmins > 0)
        {
            return;
        }

        throw new BusinessRuleException(
            "BR20",
            "Действие оставит систему без активного администратора (BR20).");
    }

    // Синтаксический контроль полей, который раньше делал контроллер через RequestParsers:
    // те же сообщения и те же коды в paramName (Application-слой не ссылается на Api-слой).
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

    // Имя роли как в Enums.cs: Enum.TryParse + Enum.IsDefined, регистр токена не важен,
    // порядковое число отвергается (BR: номер не отправляется).
    private static UserRole ParseUserRole(string? text)
    {
        RequireText(text, "role");

        // Только имя константы: «1» — не токен роли, а порядковый номер.
        var ordinalText = text!.All(char.IsDigit);

        if (!ordinalText
            && Enum.TryParse<UserRole>(text, ignoreCase: true, out var role)
            && Enum.IsDefined(role))
        {
            return role;
        }

        throw new ArgumentException(
            "Поле «role» должно быть одним из: " + string.Join(", ", Enum.GetNames<UserRole>()) + ".",
            paramName: "ROLE_INVALID");
    }

    // Снапшот учётной записи для журнала событий (BR29/BR30): компактный JSON делает AuditLogService.
    private static object UserSnapshot(User user)
    {
        return new
        {
            login = user.Login,
            fullName = user.FullName,
            role = user.Role,
            departmentId = user.DepartmentId,
            isActive = user.IsActive,
            failedLoginAttempts = user.FailedLoginAttempts,
            locked = user.Locked,
        };
    }
}
