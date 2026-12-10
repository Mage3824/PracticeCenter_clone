using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище рабочих дней: поиск по id, чтение по сотруднику и чтение
/// календарного периода, нужного для построения отчётов.
/// </summary>
public interface IWorkDayRepository
{
    /// <summary>
    /// Рабочий день по id или null, если его нет.
    /// </summary>
    /// <param name="id">Идентификатор дня.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>День или null.</returns>
    Task<WorkDay?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Пакетная выборка рабочих дней по id.
    /// </summary>
    /// <param name="ids">Идентификаторы для выборки, ключ — id.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Найденные дни, ключ — id.</returns>
    Task<Dictionary<Guid, WorkDay>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken);

    // «Завершённый» день: EndTime заполнен и Status не Active.
    /// <summary>
    /// Завершённые дни с календарной датой внутри включённого окна — так сервис
    /// запрашивает «расчётный период», не получая идентификаторов дней.
    /// </summary>
    /// <param name="startDate">Первая дата окна, включительно.</param>
    /// <param name="endDate">Последняя дата окна, включительно.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Завершённые дни внутри окна.</returns>
    Task<IEnumerable<WorkDay>> GetFinishedDaysForPeriodAsync(DateTime startDate, DateTime endDate, CancellationToken ct = default);

    /// <summary>
    /// Все дни одного сотрудника — открытые и завершённые — внутри включённого окна.
    /// </summary>
    /// <param name="employeeId">Владелец дней.</param>
    /// <param name="startDate">Первая дата окна, включительно.</param>
    /// <param name="endDate">Последняя дата окна, включительно.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Дни сотрудника внутри окна.</returns>
    Task<IEnumerable<WorkDay>> GetForEmployeeInPeriodAsync(Guid employeeId, DateTime startDate, DateTime endDate, CancellationToken ct = default);

    /// <summary>
    /// Открытые дни одного сотрудника, адресуемые через закрытие периода.
    /// </summary>
    /// <param name="employeeId">Владелец дней.</param>
    /// <param name="periodClosureId">Закрытие, под которым сгруппированы дни.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Открытые дни, ключ — id.</returns>
    Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeAsync(Guid employeeId, Guid periodClosureId, CancellationToken cancellationToken);

    /// <summary>
    /// Открытые дни одного сотрудника на одну календарную дату — вопрос BR1:
    /// «открыта ли смена этого сотрудника сегодня?», без закрытия периода.
    /// </summary>
    /// <param name="employeeId">Владелец дня.</param>
    /// <param name="date">Календарная дата для проверки.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Открытые дни, ключ — id; пусто, если их нет.</returns>
    Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeOnDateAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken ct = default);

    // BR3: смена автозакрывается в конце дня по серверному времени.
    /// <summary>
    /// Открытые смены всех сотрудников с календарной датой строго раньше <c>dateUtc.Date</c>.
    /// </summary>
    /// <param name="dateUtc">Граница: календарный день этой даты в выборку не входит.</param>
    /// <param name="ct">Отменяет вызов хранилища.</param>
    /// <returns>Открытые смены старше границы; пусто, если их нет.</returns>
    /// <remarks>Вопрос для фонового BR3: выборку делает служба, закрытие — <c>WorkTimeService</c>.</remarks>
    Task<IEnumerable<WorkDay>> GetActiveBeforeAsync(DateTime dateUtc, CancellationToken ct = default);

    /// <summary>
    /// Сохраняет рабочий день как есть: вставка или обновление по id.
    /// </summary>
    /// <param name="workDay">День для сохранения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(WorkDay workDay, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление рабочего дня.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого дня.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
