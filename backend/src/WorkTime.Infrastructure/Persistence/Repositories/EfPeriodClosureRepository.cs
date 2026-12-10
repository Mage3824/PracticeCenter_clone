using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="IPeriodClosureRepository"/> поверх таблицы <c>accounting_periods</c>.
/// </summary>
/// <remarks>
/// «Активное закрытие подразделения» — самое свежий открытый период по <c>Year</c>, затем
/// <c>Month</c> (эталонный <c>FindActiveClosure</c>, <c>DevRepositories.Support.cs:280</c>):
/// <c>WHERE is_closed = FALSE [AND department_id = @id] ORDER BY year_num DESC, month_num DESC, id LIMIT 1</c>.
/// <c>Guid.Empty</c> означает «любое подразделение». Добавлен третий ключ <c>id</c>, чтобы при
/// равных году и месяце победитель был детерминирован (у эталона он недетерминирован).
/// <see cref="DbUpdateConcurrencyException"/> не перехватывается и доходит до промежуточного слоя (фаза 5).
/// </remarks>
public sealed class EfPeriodClosureRepository : IPeriodClosureRepository
{
    /// <summary>
    /// UNIQUE <c>uq_accounting_periods</c> = «один период на подразделение, год и месяц».
    /// Эталон такого кода не бросает (проверку делает сервис через чтение), поэтому код новый:
    /// <c>PERIOD_CLOSURE_EXISTS</c>. BR23.1 тут не подходит — он про повторное закрытие.
    /// </summary>
    private static readonly UniqueRule[] UniqueRules =
    [
        new(
            "uq_accounting_periods",
            "PERIOD_CLOSURE_EXISTS",
            "Для этого отдела, года и месяца расчётный период уже существует."),
        new(
            "accounting_periods.year_num",
            "PERIOD_CLOSURE_EXISTS",
            "Для этого отдела, года и месяца расчётный период уже существует."),
    ];

    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живут периоды закрытия.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfPeriodClosureRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Выборка закрытия расчётного периода по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Закрытие периода по идентификатору или <c>null</c>, если такой строки нет.</returns>
    public async Task<PeriodClosure?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.AccountingPeriods.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Пакетная выборка закрытий по списку идентификаторов.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Словарь найденных закрытий, ключ — id; пустой, если список пуст.</returns>
    public async Task<Dictionary<Guid, PeriodClosure>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
    {
        var keys = ids.Keys.ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, PeriodClosure>();
        }

        var found = await _db.AccountingPeriods
            .Where(e => keys.Contains(e.Id))
            .ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Активное закрытие подразделения: самый свежий незакрытый период по году и месяцу.
    /// </summary>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Самый свежий незакрытый период (по году и месяцу); <c>null</c>, если открытых периодов нет. Для <c>Guid.Empty</c> — любой открытый период.</returns>
    public async Task<PeriodClosure?> GetActiveForDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var anyDepartment = departmentId == Guid.Empty;

        return await _db.AccountingPeriods
            .Where(e => !e.IsClosed)
            .Where(e => anyDepartment || e.DepartmentId == departmentId)
            // [4b] сортировка по году и месяцу — как эталон (DevRepositories.Support.cs:280-327).
            // [4b-проверка] без ThenByDescending(Month) из двух открытых периодов одного года побеждал меньший Id.
            .OrderByDescending(e => e.Year)
            .ThenByDescending(e => e.Month)
            .ThenBy(e => e.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Все закрытия подразделения — открытые и закрытые.
    /// </summary>
    /// <param name="departmentId">Подразделение, закрытия которого нужны.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Словарь закрытий подразделения, ключ — id.</returns>
    public async Task<Dictionary<Guid, PeriodClosure>> GetAllForDepartmentAsync(
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var anyDepartment = departmentId == Guid.Empty;

        // Открытые и закрытые периоды: BR23.2 требует закрытый период, чтобы его вспкрыть.
        var found = await _db.AccountingPeriods
            .Where(e => anyDepartment || e.DepartmentId == departmentId)
            // [4b] без ORDER BY — эталон: словарь в порядке вставки (DevRepositories.Support.cs:263)
            .ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Закрытие подразделения за конкретный календарный год и месяц.
    /// </summary>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <param name="year">Календарный год месяца.</param>
    /// <param name="month">Календарный месяц (1-12).</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Период за этот год и месяц, закрытый или открытый; <c>null</c>, если строки периода нет.</returns>
    public async Task<PeriodClosure?> GetForDepartmentOnMonthAsync(
        Guid departmentId,
        int year,
        int month,
        CancellationToken cancellationToken)
    {
        var anyDepartment = departmentId == Guid.Empty;

        return await _db.AccountingPeriods
            .Where(e => e.Year == year && e.Month == month)
            .Where(e => anyDepartment || e.DepartmentId == departmentId)
            // [4b] без ORDER BY — как в эталоне: DevRepositories.Support.cs:282-292 (первый совпавший)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Сохраняет закрытие: вставляет новый период или обновляет отслеживаемый экземпляр.
    /// </summary>
    /// <param name="periodClosure">Сохраняемый расчётный период.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(PeriodClosure periodClosure, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(periodClosure.Id, nameof(PeriodClosure), "DevRepositories.Support.cs:332"); // [4b] эталон Guid не генерирует
        var tracked = await _db.AccountingPeriods.FindAsync([periodClosure.Id], cancellationToken);

        EntityEntry entry;

        if (tracked is null)
        {
            entry = _db.AccountingPeriods.Add(periodClosure);
        }
        else
        {
            ApplyOnto(periodClosure, tracked);
            entry = _db.AccountingPeriods.Entry(tracked);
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
    /// Удаляет закрытие расчётного периода по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // Один DELETE без SELECT и без следа в ChangeTracker: несуществующий id — тихая пустая
        // операция; ошибка внешнего ключа при удалении родителя уходит выше (каскада нет ни в схеме, ни в эталоне).
        await EfRepositorySupport.ExecuteDeleteAsync(_db.AccountingPeriods.Where(e => e.Id == id), cancellationToken);
    }

    /// <summary>
    /// Переносит значения из присланного закрытия в отслеживаемый контекстом экземпляр.
    /// </summary>
    /// <param name="source">Закрытие, присланное вызывающим кодом.</param>
    /// <param name="target">Экземпляр, отслеживаемый контекстом.</param>
    private static void ApplyOnto(PeriodClosure source, PeriodClosure target)
    {
        target.DepartmentId = source.DepartmentId;
        target.Year = source.Year;
        target.Month = source.Month;
        target.IsClosed = source.IsClosed;
        target.ClosedAt = source.ClosedAt;
        target.ClosedBy = source.ClosedBy;
        target.ReopenReason = source.ReopenReason;
        target.ReopenedByUserId = source.ReopenedByUserId;
    }
}
