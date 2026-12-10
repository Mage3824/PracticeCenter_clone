using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="IAbsenceRepository"/> поверх таблицы <c>absences</c>.
/// </summary>
/// <remarks>
/// Календарный месяц периода закрытия берётся из <c>accounting_periods</c> тем же контекстом:
/// один запрос за закрытием и один запрос за отсутствиями (эталон обращался к другому
/// репозиторию, но тоже без запросов внутри цикла). Неизвестный <c>periodClosureId</c> — пустой
/// словарь, как у эталона.
/// <para>
/// DATE-колонка <c>absence_date</c> маппится конвертером <c>WorkTimeValueConverters.DateOnly</c>:
/// границы окна сравниваются по календарной дате, включительно с обеих сторон (BR26), а «за день»
/// — точным совпадением даты без времени (BR27).
/// </para>
/// <see cref="DbUpdateConcurrencyException"/> не перехватывается и доходит до обработчика ошибок ASP.NET (фаза 5).
/// </remarks>
public sealed class EfAbsenceRepository : IAbsenceRepository
{
    /// <summary>
    /// UNIQUE <c>uq_absences_user_date</c> = «один статус отсутствия на сотрудника на дату» ([D35]).
    /// Ближайшее доменное правило — BR27 («статус отсутствия уже стоит на эту дату»), его код и
    /// использует перевод; собственного кода для этой гонки эталон не бросает.
    /// </summary>
    private static readonly UniqueRule[] UniqueRules =
    [
        new(
            "uq_absences_user_date",
            "BR27",
            "Статус отсутствия для этого сотрудника на эту дату уже установлен — снимает его руководитель (BR27)."),
        new(
            "absences.user_id",
            "BR27",
            "Статус отсутствия для этого сотрудника на эту дату уже установлен — снимает его руководитель (BR27)."),
    ];

    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живут отсутствия.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfAbsenceRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Одно отсутствие по его идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Отсутствие с этим идентификатором или <c>null</c>, если такой записи в базе нет.</returns>
    public async Task<Absence?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.Absences.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Отсутствие по каждому переданному идентификатору — одним запросом.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Найденные отсутствия, ключ — id; пустой словарь, если идентификаторов нет.</returns>
    public async Task<Dictionary<Guid, Absence>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
    {
        var keys = ids.Keys.ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, Absence>();
        }

        var found = await _db.Absences.Where(e => keys.Contains(e.Id)).ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Отсутствия календарного месяца указанного закрытия периода.
    /// </summary>
    /// <param name="periodClosureId">Закрытие, к которому относятся записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Отсутствия месяца закрытия, ключ — id; пустой словарь, если закрытия нет.</returns>
    public async Task<Dictionary<Guid, Absence>> GetForPeriodClosureAsync(
        Guid periodClosureId,
        CancellationToken cancellationToken)
    {
        var closure = await _db.AccountingPeriods
            .FirstOrDefaultAsync(e => e.Id == periodClosureId, cancellationToken);

        if (closure is null)
        {
            return new Dictionary<Guid, Absence>();
        }

        var from = new DateTime(closure.Year, closure.Month, 1);
        var until = from.AddMonths(1);

        var found = await _db.Absences
            .Where(e => e.Date >= from && e.Date < until)
            // [4b] без ORDER BY — эталон: словарь в порядке вставки (DevRepositories.Support.cs:68)
            .ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Отсутствия внутри включённого диапазона календарных дат.
    /// </summary>
    /// <param name="startDate">Начало диапазона дат.</param>
    /// <param name="endDate">Конец диапазона дат.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Все отсутствия в интервале от startDate до endDate включительно, без сортировки.</returns>
    public async Task<IEnumerable<Absence>> GetByDateRangeAsync(
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        var from = startDate.Date;
        var until = endDate.Date;

        // BR26: все сотрудники внутри включённого окна по календарной дате.
        return await _db.Absences
            .Where(e => e.Date >= from && e.Date <= until)
            // [4b] без ORDER BY — как в эталоне: DevRepositories.Support.cs:89-97
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Отсутствия одного сотрудника на одну календарную дату.
    /// </summary>
    /// <param name="employeeId">Идентификатор сотрудника.</param>
    /// <param name="date">Календарная дата без временной части.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Отсутствия этого сотрудника на указанную дату; пустая последовательность, если день обычный.</returns>
    public async Task<IEnumerable<Absence>> GetForEmployeeOnDateAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        var needle = date.Date;

        // BR27: статус одного сотрудника на одну календарную дату.
        return await _db.Absences
            .Where(e => e.UserId == employeeId && e.Date == needle)
            // [4b] без ORDER BY — как в эталоне: DevRepositories.Support.cs:110-119
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Добавляет новое отсутствие либо переносит значения на отслеживаемый экземпляр и сохраняет изменения.
    /// </summary>
    /// <param name="absence">Сохраняемый статус отсутствия.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(Absence absence, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(absence.Id, nameof(Absence), "DevRepositories.Support.cs:125"); // [4b] эталон Guid не генерирует
        var tracked = await _db.Absences.FindAsync([absence.Id], cancellationToken);

        EntityEntry entry;

        if (tracked is null)
        {
            entry = _db.Absences.Add(absence);
        }
        else
        {
            ApplyOnto(absence, tracked);
            entry = _db.Absences.Entry(tracked);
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
    /// Удаляет отсутствие одним запросом, без загрузки строки в контекст.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // Один DELETE без SELECT (ExecuteDeleteAsync): отсутствующий id — тихий пустой шаг, без следа в ChangeTracker.
        // Ошибка внешнего ключа уходит выше как есть: каскада нет ни в схеме, ни в эталоне.
        await EfRepositorySupport.ExecuteDeleteAsync(_db.Absences.Where(e => e.Id == id), cancellationToken);
    }

    /// <summary>
    /// Переносит значения из присланного отсутствия в отслеживаемый контекстом экземпляр.
    /// </summary>
    /// <param name="source">Отсутствие, присланное вызывающим кодом.</param>
    /// <param name="target">Экземпляр, отслеживаемый контекстом.</param>
    private static void ApplyOnto(Absence source, Absence target)
    {
        target.UserId = source.UserId;
        target.Date = source.Date;
        target.Reason = source.Reason;
        target.CreatedByUserId = source.CreatedByUserId;
    }
}
