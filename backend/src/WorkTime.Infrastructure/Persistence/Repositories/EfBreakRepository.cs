using Microsoft.EntityFrameworkCore;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core реализация <see cref="IBreakRepository"/> поверх таблицы <c>shift_breaks</c>.
/// </summary>
/// <remarks>
/// «Сотрудник» определяется через смену (<c>Break.WorkDayId → WorkDay.UserId</c>). Эталон делает
/// это запросом на каждый перерыв (<c>DevRepositories.WorkTime.cs:278</c>) — N+1. Здесь тот же
/// ответ отдаётся одним <c>INNER JOIN shift_breaks → work_shifts</c>: запросов внутри цикла нет.
/// <para>
/// TIME-колонки <c>start_time</c>/<c>end_time</c> маппятся на <see cref="TimeSpan"/> напрямую,
/// длительность перерыва — в <c>duration_minutes</c> конвертером минут; признак «перерыв открыт»
/// читается по <c>end_time IS NULL</c>, а не по длительности ([D39]).
/// </para>
/// <see cref="DbUpdateConcurrencyException"/> не перехватывается и доходит до промежуточного слоя (фаза 5).
/// </remarks>
public sealed class EfBreakRepository : IBreakRepository
{
    private readonly ApplicationDbContext _db;

    /// <summary>
    /// Контекст базы данных, в котором живут перерывы.
    /// </summary>
    /// <param name="db">Контекст приложения.</param>
    /// <returns></returns>
    public EfBreakRepository(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Выборка одного перерыва по идентификатору.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Перерыв с этим идентификатором или <c>null</c>, если он не найден.</returns>
    public async Task<Break?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _db.Breaks.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);
    }

    /// <summary>
    /// Пакетная выборка перерывов по идентификаторам одним запросом.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Найденные перерывы, ключ — id.</returns>
    public async Task<Dictionary<Guid, Break>> GetAllByIdsAsync(
        Dictionary<Guid, Guid> ids,
        CancellationToken cancellationToken)
    {
        var keys = ids.Keys.ToList();
        if (keys.Count == 0)
        {
            return new Dictionary<Guid, Break>();
        }

        var found = await _db.Breaks.Where(e => keys.Contains(e.Id)).ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Все перерывы одного рабочего дня одним запросом.
    /// </summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Все перерывы этого рабочего дня, включая ещё не закрытые, в порядке, который вернул провайдер.</returns>
    public async Task<IEnumerable<Break>> GetByWorkDayIdAsync(
        Guid workDayId,
        CancellationToken cancellationToken)
    {
        // Эталон не сортирует, и здесь сортировки нет: порядок перерывов дня задаёт вызывающий
        // слой — BreakService.GetBreaksForWorkDayAsync сортирует их в памяти.
        return await _db.Breaks
            .Where(e => e.WorkDayId == workDayId)
            .ToListAsync(cancellationToken); // [4b] как в эталоне: DevRepositories.WorkTime.cs:247-259
    }

    /// <summary>
    /// Ещё не закрытые перерывы сотрудника.
    /// </summary>
    /// <param name="employeeId">Владелец перерывов.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Открытые перерывы, ключ — id.</returns>
    public async Task<Dictionary<Guid, Break>> GetUnfinishedForEmployeeAsync(
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        // Один запрос вместо N+1 эталона: перерывы соединены со сменами и отфильтрованы по владельцу смены.
        var found = await (
            from workBreak in _db.Breaks
            join workDay in _db.WorkDays on workBreak.WorkDayId equals workDay.Id
            where workBreak.EndTime == null && workDay.UserId == employeeId
            orderby workBreak.Id
            select workBreak)
            .ToListAsync(cancellationToken);

        return found.ToDictionary(e => e.Id);
    }

    /// <summary>
    /// Сохраняет перерыв: вставка нового либо обновление отслеживаемого контекстом экземпляра.
    /// </summary>
    /// <param name="workBreak">Сохраняемый перерыв.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task SaveAsync(Break workBreak, CancellationToken cancellationToken)
    {
        EfRepositorySupport.RequireAssignedId(workBreak.Id, nameof(Break), "DevRepositories.WorkTime.cs:291"); // [4b] эталон Guid не генерирует
        var tracked = await _db.Breaks.FindAsync([workBreak.Id], cancellationToken);

        if (tracked is null)
        {
            _db.Breaks.Add(workBreak);
        }
        else
        {
            ApplyOnto(workBreak, tracked);
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Удаляет перерыв по идентификатору одним DELETE.
    /// </summary>
    /// <param name="id">Идентификатор записи.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns></returns>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // Один DELETE без SELECT и без следа в ChangeTracker: отсутствующий id — тихий пропуск, как
        // Remove/TryRemove у эталона; ошибка внешнего ключа уходит выше (каскада нет ни в схеме, ни в эталоне).
        await EfRepositorySupport.ExecuteDeleteAsync(_db.Breaks.Where(e => e.Id == id), cancellationToken);
    }

    // Переносит значения из присланного перерыва в экземпляр, отслеживаемый контекстом.
    private static void ApplyOnto(Break source, Break target)
    {
        target.WorkDayId = source.WorkDayId;
        target.StartTime = source.StartTime;
        target.EndTime = source.EndTime;
        target.Duration = source.Duration;
        target.CountedInReports = source.CountedInReports;
    }
}
