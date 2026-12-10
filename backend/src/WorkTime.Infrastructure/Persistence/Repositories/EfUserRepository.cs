using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="IUserRepository"/> поверх таблицы <c>users</c>.
/// </summary>
/// <remarks>
/// Поведение повторяет эталон в памяти (<c>DevRepositories.Users.cs:19</c>): поиск по логину
/// возвращает и деактивированные аккаунты (BR24/BR35 — иначе AuthService потерял бы различие
/// «нет такого логина» / «заблокирован»), список по имени ключуется по логину, <c>SaveAsync</c>
/// — вставка или обновление по <c>Id</c>, <c>DeleteAsync</c> — тихое удаление без каскада.
/// <para>
/// Навигационных свойств у домена нет, поэтому <c>Include</c> недоступен; дочерние строки
/// (смены, отсутствия, журнал) здесь не читаются и не удаляются — все FK в контракте RESTRICT.
/// </para>
/// <para>
/// <see cref="DbUpdateConcurrencyException"/> не перехватывается: оптимистичная блокировка по
/// <c>row_version</c> должна доходить до промежуточного слоя (маппинг на HTTP добавляется на фазе 5).
/// </para>
/// </remarks>
public sealed class EfUserRepository : IUserRepository
{
    /// <summary>
    /// UNIQUE-индексы таблицы <c>users</c> и их доменные коды: логин — <c>USER_LOGIN_TAKEN</c>
    /// (тот же код бросает <c>UserService.cs:126</c>), email — <c>USER_EMAIL_TAKEN</c>
    /// (колонка есть в схеме, а свойства <c>User.Email</c> нет, поэтому на практике правило
    /// недостижимо; добавлено, чтобы гонка не превращалась в 500).
    /// </summary>
    private static readonly UniqueRule[] UniqueRules =
    [
        new("uq_users_login", "USER_LOGIN_TAKEN", "Этот логин уже используется другим аккаунтом."),
        new("users.login", "USER_LOGIN_TAKEN", "Этот логин уже используется другим аккаунтом."),
        new("uq_users_email", "USER_EMAIL_TAKEN", "Этот адрес электронной почты уже используется другим аккаунтом."),
        new("users.email", "USER_EMAIL_TAKEN", "Этот адрес электронной почты уже используется другим аккаунтом."),
    ];

    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живут аккаунты.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfUserRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Учётная запись по идентификатору, включая деактивированные.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Учётная запись по идентификатору или <c>null</c>, если сотрудника нет в таблице.</returns>
    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.Users.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Пакетная выборка учётных записей по идентификаторам.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Найденные учётные записи, ключ — <c>Id</c>; отсутствующие id просто не попадают в результат.</returns>
    public async Task<Dictionary<Guid, User>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
    {
        var keys = ids.Keys.ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, User>();
        }

        var found = await _db.Users.Where(e => keys.Contains(e.Id)).ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Поиск активных учётных записей по логину или отображаемому имени.
    /// </summary>
    /// <param name="name">Отображаемое имя для поиска.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Активные учётные записи, подходящие под отображаемое имя; ключ — логин.</returns>
    public async Task<Dictionary<string, User>> GetActiveByNameAsync(
        string name,
        CancellationToken cancellationToken)
    {
        // Эталон ключует результат по Login, а XML-документация интерфейса обещает ключ по имени — расхождение
        // (см. .dsh-switchman/repo-contract.md п. 2.2): ключ остаётся логином.
        var needle = name.ToLower();

        var found = await _db.Users
            .Where(e => e.IsActive)
            .Where(e => e.Login.ToLower().Contains(needle) || e.FullName.ToLower().Contains(needle))
            // [4b] как в эталоне (DevRepositories.Users.cs:50-69) — порядок обхода словаря
            .ToListAsync(cancellationToken);

        var result = new Dictionary<string, User>();
        foreach (var user in found)
        {
            result[user.Login] = user;
        }

        return result;
    }

    /// <summary>
    /// Учётная запись по логину, поиск без учёта регистра.
    /// </summary>
    /// <param name="login">Логин, по которому ищут учётную запись.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Учётная запись с таким логином (регистр не учитывается) или <c>null</c>.</returns>
    public async Task<User?> GetByLoginAsync(string login, CancellationToken cancellationToken)
    {
        var needle = login.ToLower();

        return await _db.Users.FirstOrDefaultAsync(e => e.Login.ToLower() == needle, cancellationToken);
    }

    /// <summary>
    /// Активные сотрудники подразделения.
    /// </summary>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Активные сотрудники отдела; при <c>Guid.Empty</c> — активные сотрудники всех отделов; без сортировки.</returns>
    public async Task<IEnumerable<User>> GetActiveEmployeesInDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var allDepartments = departmentId == Guid.Empty;

        return await _db.Users
            .Where(e => e.IsActive)
            .Where(e => allDepartments || e.DepartmentId == departmentId)
            // [4b] как в эталоне (DevRepositories.Users.cs:92-106)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Все учётные записи таблицы, включая деактивированные.
    /// </summary>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Все учётные записи, включая деактивированные (BR20/BR24), без сортировки.</returns>
    public async Task<IEnumerable<User>> GetAllAsync(CancellationToken cancellationToken)
    {
        // Причина — проверка «последнего администратора» считает и деактивированные аккаунты.
        return await _db.Users.ToListAsync(cancellationToken); // [4b] как в эталоне — без сортировки
    }

    /// <summary>
    /// Сохраняет учётную запись: вставка или обновление по <c>Id</c>, как у эталона.
    /// </summary>
    /// <param name="user">Сохраняемая учётная запись.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(User user, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(user.Id, nameof(User), "DevRepositories.Users.cs:127"); // [4b] эталон Guid не генерирует
        // FindAsync сначала смотрит ChangeTracker, поэтому повторно загруженный тем же
        // контекстом аккаунт не читается из БД ещё раз.
        var tracked = await _db.Users.FindAsync([user.Id], cancellationToken);

        EntityEntry entry;

        if (tracked is null)
        {
            entry = _db.Users.Add(user);
        }
        else
        {
            ApplyOnto(user, tracked);
            entry = _db.Users.Entry(tracked);
        }

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
        {
            var translated = EfRepositorySupport.TranslateUniqueViolation(exception, UniqueRules);

            if (translated is not null)
            {
                // Запись не сохранена, но сущность осталась в ChangeTracker: следующий SaveChanges в том же
                // контексте повторил бы ту же плохую вставку уже без перевода в BR. Сбрасываем её.
                entry.State = EntityState.Detached;
                throw translated;
            }

            throw;
        }
    }

    /// <summary>
    /// Удаляет учётную запись по <c>Id</c>; отсутствующий id — тихая пустая операция.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // ExecuteDeleteAsync: один DELETE без SELECT и без следа в ChangeTracker;
        // ошибка внешнего ключа уходит выше как есть — каскада нет ни в схеме, ни в эталоне.
        await EfRepositorySupport.ExecuteDeleteAsync(_db.Users.Where(e => e.Id == id), cancellationToken);
    }

    /// <summary>
    /// Переносит значения из присланного аккаунта в отслеживаемый контекстом экземпляр.
    /// </summary>
    /// <param name="source">Аккаунт, присланный вызывающим кодом.</param>
    /// <param name="target">Экземпляр, отслеживаемый контекстом (его <c>row_version</c> — OriginalValue).</param>
    private static void ApplyOnto(User source, User target)
    {
        target.Login = source.Login;
        target.PasswordHash = source.PasswordHash;
        target.FullName = source.FullName;
        target.Role = source.Role;
        target.DepartmentId = source.DepartmentId;
        target.IsActive = source.IsActive;
        target.FailedLoginAttempts = source.FailedLoginAttempts;
        target.LockedUntil = source.LockedUntil;
        target.Locked = source.Locked;
        target.LastFailedLoginAt = source.LastFailedLoginAt;
    }
}
