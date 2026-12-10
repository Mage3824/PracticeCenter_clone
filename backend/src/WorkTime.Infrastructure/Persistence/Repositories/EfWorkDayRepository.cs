using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="IWorkDayRepository"/> поверх таблицы <c>work_shifts</c>.
/// </summary>
/// <remarks>
/// Календарный месяц периода закрытия берётся из той же таблицы <c>accounting_periods</c> тем же
/// контекстом: один запрос за закрытием и один запрос за сменами, без обращения к другому
/// репозиторию и без запросов внутри цикла.
/// <para>
/// DATE-колонка <c>work_date</c> маппится конвертером <c>WorkTimeValueConverters.DateOnly</c>,
/// поэтому границы окон сравниваются по календарной дате (<c>startDate.Date</c>, <c>endDate.Date</c>,
/// включительно с обеих сторон — хелпер <c>IsWithinPeriod</c> эталона); время границ игнорируется.
/// </para>
/// <para>
/// Перерывы смены здесь не читаются: у <c>WorkDay</c> нет коллекции <c>Breaks</c> и навигационных
/// свойств, их отдаёт <see cref="EfBreakRepository"/>. <see cref="DbUpdateConcurrencyException"/>
/// не перехватывается и доходит до промежуточного слоя ASP.NET (фаза 5).
/// </para>
/// </remarks>
public sealed class EfWorkDayRepository : IWorkDayRepository
{
    /// <summary>
    /// UNIQUE <c>uq_work_shifts_user_date</c> = «одна смена на сотрудника на дату» (BR1):
    /// тот же код и то же сообщение бросает <c>WorkTimeService.cs:121</c>.
    /// </summary>
    private static readonly UniqueRule[] UniqueRules =
    [
        new(
            "uq_work_shifts_user_date",
            "BR1",
            "Рабочий день для этого сотрудника уже открыт — сначала завершите его (BR1)."),
        new(
            "work_shifts.user_id",
            "BR1",
            "Рабочий день для этого сотрудника уже открыт — сначала завершите его (BR1)."),
    ];

    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живут рабочие смены.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfWorkDayRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// SELECT одной смены по идентификатору из таблицы <c>work_shifts</c>.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Смена по идентификатору или <c>null</c>, если строки рабочего дня нет.</returns>
    public async Task<WorkDay?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.WorkDays.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Пакетная выборка смен по идентификаторам: один SQL-запрос со списком id.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Найденные смены, ключ — id; пустый словарь, если идентификаторы не переданы.</returns>
    public async Task<Dictionary<Guid, WorkDay>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
    {
        var keys = ids.Keys.ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, WorkDay>();
        }

        var found = await _db.WorkDays.Where(e => keys.Contains(e.Id)).ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Завершённые смены всех сотрудников в окне дат включительно: есть время окончания и статус не Active.
    /// </summary>
    /// <param name="startDate">Начало диапазона дат.</param>
    /// <param name="endDate">Конец диапазона дат.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Завершённые смены всех сотрудников в интервале дат включительно; открытые смены исключены.</returns>
    public async Task<IEnumerable<WorkDay>> GetFinishedDaysForPeriodAsync(
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        var from = startDate.Date;
        var until = endDate.Date;

        // «Завершённый» = есть время окончания и статус не Active, то есть Finished и AutoFinished вместе.
        var finished = await _db.WorkDays
            .Where(e => e.EndTime != null && e.Status != WorkDayStatus.Active)
            .Where(e => e.Date >= from && e.Date <= until)
            // [4b] без ORDER BY — как в эталоне: DevRepositories.WorkTime.cs:66-82
            .ToListAsync(cancellationToken);

        // SQLite не переводит TimeSpan в ORDER BY (NotSupportedException), поэтому порядок
        // внутри дня по start_time задаётся в памяти — новых запросов это не добавляет.
        return finished; // [4b] как в эталоне: DevRepositories.WorkTime.cs:66-82 (без сортировки)
    }

    /// <summary>
    /// Все смены одного сотрудника в окне дат включительно — открытые и завершённые.
    /// </summary>
    /// <param name="employeeId">Идентификатор сотрудника.</param>
    /// <param name="startDate">Начало диапазона дат.</param>
    /// <param name="endDate">Конец диапазона дат.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Смены этого сотрудника в интервале дат включительно, открытые и закрытые.</returns>
    public async Task<IEnumerable<WorkDay>> GetForEmployeeInPeriodAsync(
        Guid employeeId,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        var from = startDate.Date;
        var until = endDate.Date;

        var days = await _db.WorkDays
            .Where(e => e.UserId == employeeId)
            .Where(e => e.Date >= from && e.Date <= until)
            // [4b] без ORDER BY — как в эталоне: DevRepositories.WorkTime.cs:95-109
            .ToListAsync(cancellationToken);

        // SQLite не переводит TimeSpan в ORDER BY, поэтому порядок внутри дня — в памяти.
        return days; // [4b] как в эталоне: DevRepositories.WorkTime.cs:95-109 (без сортировки)
    }

    /// <summary>
    /// Открытые смены одного сотрудника в календарном месяце закрытия: месяц берётся из
    /// <c>accounting_periods</c> тем же контекстом, одним запросом за закрытие и одним за смены.
    /// </summary>
    /// <param name="employeeId">Владелец дней.</param>
    /// <param name="periodClosureId">Закрытие, под которым сгруппированы дни.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Открытые смены этого сотрудника в месяце закрытия, ключ — id; пустый словарь, если закрытия нет.</returns>
    public async Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeAsync(
        Guid employeeId,
        Guid periodClosureId,
        CancellationToken cancellationToken)
    {
        var closure = await _db.AccountingPeriods
            .FirstOrDefaultAsync(e => e.Id == periodClosureId, cancellationToken);

        if (closure is null)
        {
            return new Dictionary<Guid, WorkDay>();
        }

        // Месяц закрытия задаётся кортежем Year/Month: окно [первое число месяца, первое число
        // следующего), поэтому DATE сравнивается с DATE — извлечение Year/Month из строки даты хрупко на SQLite.
        var from = new DateTime(closure.Year, closure.Month, 1);
        var until = from.AddMonths(1);

        var found = await _db.WorkDays
            .Where(e => e.UserId == employeeId && e.Status == WorkDayStatus.Active)
            .Where(e => e.Date >= from && e.Date < until)
            .ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Открытые смены одного сотрудника на одну календарную дату — вопрос BR1: открыта ли смена сегодня.
    /// </summary>
    /// <param name="employeeId">Владелец дня.</param>
    /// <param name="date">Календарная дата для проверки.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Открытые смены этого сотрудника на эту дату, ключ — id.</returns>
    public async Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeOnDateAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        var needle = date.Date;

        var found = await _db.WorkDays
            .Where(e => e.UserId == employeeId && e.Status == WorkDayStatus.Active)
            .Where(e => e.Date == needle)
            .ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Открытые смены всех сотрудников с календарной датой строго раньше границы — выборка для фонового BR3.
    /// </summary>
    /// <param name="dateUtc">Граница: календарный день этой даты не выборается.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Открытые смены с календарной датой раньше границы.</returns>
    public async Task<IEnumerable<WorkDay>> GetActiveBeforeAsync(DateTime dateUtc, CancellationToken cancellationToken)
    {
        var boundary = dateUtc.Date;

        var found = await _db.WorkDays
            .Where(e => e.Status == WorkDayStatus.Active)
            .Where(e => e.Date < boundary)
            // [4b] без ORDER BY — как остальные [4b]-методы и эталон: порядок не контрактный
            .ToListAsync(cancellationToken);

        return found;
    }

    /// <summary>
    /// Сохраняет смену как есть: вставка нового рабочего дня либо обновление отслеживаемого контекстом
    /// экземпляра по id; нарушение UNIQUE переводится в бизнес-ошибку BR.
    /// </summary>
    /// <param name="workDay">Сохраняемый рабочий день.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(WorkDay workDay, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(workDay.Id, nameof(WorkDay), "DevRepositories.WorkTime.cs:181"); // [4b] эталон Guid не генерирует
        var tracked = await _db.WorkDays.FindAsync([workDay.Id], cancellationToken);

        EntityEntry entry;

        if (tracked is null)
        {
            entry = _db.WorkDays.Add(workDay);
        }
        else
        {
            ApplyOnto(workDay, tracked);
            entry = _db.WorkDays.Entry(tracked);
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
    /// Окончательное удаление смены: один SQL-DELETE без предварительного SELECT.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // Один DELETE без SELECT и без следа в ChangeTracker: отсутствующий id — тихая пустая
        // операция; ошибка внешнего ключа при дочерних строках уходит выше как есть.
        await EfRepositorySupport.ExecuteDeleteAsync(_db.WorkDays.Where(e => e.Id == id), cancellationToken);
    }

    /// <summary>
    /// Переносит значения из присланной смены в отслеживаемый контекстом экземпляр.
    /// </summary>
    /// <param name="source">Смена, присланная вызывающим кодом.</param>
    /// <param name="target">Экземпляр, отслеживаемый контекстом.</param>
    /// <returns></returns>
    private static void ApplyOnto(WorkDay source, WorkDay target)
    {
        target.UserId = source.UserId;
        target.Date = source.Date;
        target.StartTime = source.StartTime;
        target.EndTime = source.EndTime;
        target.Status = source.Status;
        target.CountedInReports = source.CountedInReports;
        target.IsBreakLimitExceeded = source.IsBreakLimitExceeded;
    }
}
