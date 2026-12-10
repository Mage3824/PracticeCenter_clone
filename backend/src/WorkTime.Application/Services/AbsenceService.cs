// Сервис постановки и чтения статуса «Отсутствует» на календарный день: правила BR25, BR27, BR28.
// CanStartWorkDayAsync — проверка без исключений; бросок делает WorkTimeService.StartWorkDayAsync.
using System.Globalization;
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Exceptions;
namespace WorkTime.Application.Services;

/// <summary>
/// Статус отсутствия сотрудника за календарный день: кто может его выставить (BR25, BR28) и
/// ограничитель, не дающий начать рабочий день в такую дату (BR27).
/// </summary>
public class AbsenceService
{

    // Аудит 3.3: верхняя граница включённого окна чтения отсутствий — 31 календарный день.
    private const int MaxRangeDays = 31;

    private const string DateFormat = "yyyy-MM-dd";

    private readonly IUserRepository _users;

    private readonly IAbsenceRepository _absences;

    // Отдаёт календарный месяц (Year/Month) закрытия периода, чтобы отсутствие по дате можно
    // было найти через отдел сотрудника.
    private readonly IPeriodClosureRepository _periodClosures;

    // BR29/BR30: журнал пишется единым сервисом AuditLogService.
    private readonly AuditLogService _auditLogs;

    // BR23.1: единый ограничитель закрытого расчётного периода — вызывается до любой правки данных.
    private readonly PeriodClosureService _periodGuard;

    /// <summary>
    /// Строит сервис поверх хранилища аккаунтов, хранилища отсутствий и хранилища закрытий,
    /// которое ограничивает отсутствие расчётным периодом.
    /// </summary>
    /// <param name="users">Хранилище аккаунтов: автор и цель смены статуса.</param>
    /// <param name="absences">Хранилище отсутствий.</param>
    /// <param name="periodClosures">Хранилище закрытий для определения месяца, к которому относится отсутствие.</param>
    /// <param name="auditLogs">Журнал событий: единый сервис записи (BR29, BR30).</param>
    /// <param name="periodGuard">Ограничитель BR23.1: правка данных внутри закрытого периода запрещена не администратору.</param>
    /// <returns></returns>
    public AbsenceService(
        IUserRepository users,
        IAbsenceRepository absences,
        IPeriodClosureRepository periodClosures,
        AuditLogService auditLogs,
        PeriodClosureService periodGuard)
    {
        _users = users;
        _absences = absences;
        _periodClosures = periodClosures;
        _auditLogs = auditLogs;
        _periodGuard = periodGuard;
    }

    /// <summary>
    /// Ставит или меняет статус отсутствия сотрудника на один календарный день (BR25, BR28).
    /// </summary>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: администратор или руководитель, который меняет статус (BR25).</param>
    /// <param name="employeeId">Сотрудник, чей день помечается.</param>
    /// <param name="date">Календарная дата, которую покрывает статус.</param>
    /// <param name="reason">Причина нерабочего дня.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <param name="target">Цель, прочитанная API-слоем предикатом области видимости; если пустая — сервис читает её сам.</param>
    /// <returns>Запись статуса этого дня; существующая запись переиспользует свой идентификатор, чтобы история осталась привязанной к ней (BR28).</returns>
    /// <remarks>Автор приходит контекстом запроса, его строка не перечитывается; неизвестная цель бросает EntityNotFoundException (404); автор-сотрудник бросает BusinessRuleException BR25 (409). Руководитель вне подразделения цели тоже бросает BR25 — это страховка прямого вызова сервиса: API-слой проверяет область видимости до вызова и отдаёт 403. Существующий статус на эту дату перезаписывается (BR28), отказа нет.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Автор не администратор и не руководитель либо руководитель вне подразделения цели (BR25); закрытый расчётный период подразделения цели (BR23.1).</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Сотрудник-цель не найден.</exception>
    public async Task<Absence> UpsertAbsenceAsync(
        ActorContext actor,
        Guid employeeId,
        DateTime date,
        AbsenceReason reason,
        CancellationToken cancellationToken,
        User? target = null)
    {
        // Автор приходит контекстом разрешённого вызывающего: учётная запись читается один раз на запрос.
        var actorId = actor.Id;

        // BR25/BR28: сотруднику нельзя ставить или менять статус.
        if (actor.Role != UserRole.Admin && actor.Role != UserRole.Manager)
        {
            throw new BusinessRuleException(
                "BR25",
                "Статус отсутствия может установить только администратор или руководитель.");
        }

        // Цель передаёт API-слой предикатом области видимости: повторного чтения учётной записи нет.
        if (target == null)
        {
            target = await _users.GetByIdAsync(employeeId, cancellationToken);
        }

        if (target == null)
        {
            throw new EntityNotFoundException(employeeId, "User");
        }

        // Аудит 3.3 (запись): проверка стоит после загрузки цели и до сохранения, поэтому чужая
        // запись не создаётся и не меняется; API-слой отдаёт 403, здесь — страховка прямого вызова.
        if (actor.Role == UserRole.Manager && !IsInManagerScope(actor, target))
        {
            throw new BusinessRuleException(
                "BR25",
                "Руководитель может ставить статус отсутствия только сотрудникам своего подразделения.");
        }

        // BR23.1: закрытый период подразделения цели блокирует постановку статуса отсутствия.
        // Автор и цель приходят вместе с вызовом, поэтому ограничитель не перечитывает учётные записи.
        var isEmergency = await _periodGuard.EnsureEditableAsync(
            actorId,
            employeeId,
            date,
            cancellationToken,
            actor: actor,
            target: target);

        // Аудит 3.2/3.3: мьютекс и синхронный вызов асинхронных методов убраны — путь полностью асинхронный.
        // BR28: правка существующего статуса переиспользует его Id, чтобы история привязана к одной записи.
        var existing = await FindAbsenceForAsync(employeeId, date, cancellationToken, target);
        if (existing != null)
        {
            // Состояние ДО перезаписи статуса (BR29/BR30).
            var before = new { reason = existing.Reason, date = existing.Date };

            existing.Reason = reason;

            // BR25/BR30: автор, поставивший текущий статус, записывается, чтобы подсказка BR27
            // могла назвать, к кому обращаться сотруднику.
            existing.CreatedByUserId = actorId;

            await _absences.SaveAsync(existing, cancellationToken);

            // BR28 + BR29/BR30: перезапись статуса — правка с JSON до и после.
            await _auditLogs.WriteUpdateAsync(
                actorId,
                "Absence",
                existing.Id,
                before,
                new { reason = existing.Reason, date = existing.Date },
                cancellationToken,
                isEmergency: isEmergency);
            return existing;
        }

        var absence = new Absence
        {
            Id = Guid.NewGuid(),
            UserId = employeeId,
            Date = date.Date,
            Reason = reason,

            // BR25: администратор или руководитель, поставивший этот статус (автор по BR30).
            CreatedByUserId = actorId,
        };

        await _absences.SaveAsync(absence, cancellationToken);

        // BR25 + BR29/BR30: новый статус отсутствия — создание в журнале.
        await _auditLogs.WriteCreateAsync(
            actorId,
            "Absence",
            absence.Id,
            new { userId = absence.UserId, date = absence.Date, reason = absence.Reason },
            cancellationToken,
            isEmergency: isEmergency);
        return absence;
    }

    /// <summary>
    /// Ограничитель BR27: может ли сотрудник начать рабочий день в эту дату.
    /// </summary>
    /// <param name="employeeId">Сотрудник, который собирается начать рабочий день.</param>
    /// <param name="date">Календарная дата для проверки.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <returns>false, если дата несёт статус отсутствия; заблокированная дата никогда не бросает исключение.</returns>
    public async Task<bool> CanStartWorkDayAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        var absences = await FindAbsenceForAsync(employeeId, date, cancellationToken);
        return absences == null;
    }

    /// <summary>
    /// Записи отсутствий сотрудника за один календарный день — источник подсказки BR27.
    /// </summary>
    /// <param name="employeeId">Сотрудник, чьи записи нужны.</param>
    /// <param name="date">Календарная дата.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Записи для этого сотрудника и даты; обычное чтение без проверки правил.</returns>
    public async Task<IEnumerable<Absence>> GetAbsencesForEmployeeOnDateAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken)
    {
        return await _absences.GetForEmployeeOnDateAsync(employeeId, date, cancellationToken);
    }

    // Аудит 3.3: единственное место, где сравниваются подразделения руководителя и цели.
    // Цель в области руководителя только при совпадении подразделений; без подразделения — отказ.
    private static bool IsInManagerScope(ActorContext caller, User target)
    {
        // «Без подразделения» в домене выражено Guid.Empty (User.DepartmentId), поэтому сравнение
        // с default покрывает отсутствующий отдел.
        if (caller.DepartmentId == default || target.DepartmentId == default)
        {
            return false;
        }

        return caller.DepartmentId == target.DepartmentId;
    }

    /// <summary>
    /// Право вызывающего читать отсутствия сотрудника: администратор — любого сотрудника,
    /// руководитель — только сотрудника своего подразделения, сотрудник — только себя.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="employeeId">Сотрудник, которого собираются прочитать.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>true — чтение разрешено; false — сотрудник вне области видимости вызывающего.</returns>
    /// <remarks>Сотрудник, читающий себя, не проверяется повторным чтением учётной записи: чужой идентификатор отвергается до обращения к хранилищу, чтобы отказ не выдавал существование чужого идентификатора. Для руководителя и администратора отсутствующий сотрудник бросает EntityNotFoundException (404). Руководитель без подразделения читает отказ даже на сотрудника без подразделения — предикат IsInManagerScope.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Сотрудник, которого нужно прочитать, не найден.</exception>
    public async Task<bool> CanReadEmployeeAsync(
        ActorContext caller,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        // Сотрудник читает только себя (BR27): сравнение по субъекту токена, без чтения цели.
        if (caller.Role == UserRole.Employee)
        {
            return employeeId == caller.Id;
        }

        var target = await _users.GetByIdAsync(employeeId, cancellationToken)
            ?? throw new EntityNotFoundException(employeeId, "User");

        // Администратор видит всю систему.
        if (caller.Role == UserRole.Admin)
        {
            return true;
        }

        // Руководитель — только своё подразделение (тот же предикат, что у записи и диапазона).
        if (caller.Role == UserRole.Manager)
        {
            return IsInManagerScope(caller, target);
        }

        // Неизвестная роль: чтения нет ни у кого — отказ по умолчанию.
        return false;
    }

    /// <summary>
    /// Цель для постановки статуса отсутствия: администратор — любой сотрудник, руководитель —
    /// только сотрудник своего подразделения, сотрудник — никого (BR25, BR28).
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="employeeId">Сотрудник, которому собираются поставить статус.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Цель, если запись разрешена; <c>null</c> — вне области видимости вызывающего, API отдаёт 403.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Сотрудник, которого нужно изменить, не найден — 404.</exception>
    /// <remarks>Сотрудник не меняет статусы даже на себя (BR28): отказ возвращается до чтения цели, поэтому он не выдаёт существование чужого идентификатора. Для руководителя и администратора отсутствующий сотрудник бросает EntityNotFoundException (404). Руководитель без подразделения получает <c>null</c> по любому сотруднику — предикат IsInManagerScope.</remarks>
    public async Task<User?> ResolveWritableTargetAsync(
        ActorContext caller,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        // BR28: сотруднику статус недоступен даже на себя — отказ без чтения цели.
        if (caller.Role == UserRole.Employee)
        {
            return null;
        }

        var target = await _users.GetByIdAsync(employeeId, cancellationToken);
        if (target == null)
        {
            throw new EntityNotFoundException(employeeId, "User");
        }

        // Администратор покрывает всю систему.
        if (caller.Role == UserRole.Admin)
        {
            return target;
        }

        // Руководитель — только своё подразделение (тот же предикат, что у чтения).
        if (caller.Role == UserRole.Manager && IsInManagerScope(caller, target))
        {
            return target;
        }

        // Руководитель вне подразделения или неизвестная роль: запись запрещена.
        return null;
    }

    // Аудит 3.4: строки несут имя сотрудника вместо идентификаторов записи и автора статуса;
    // границы окна проверяются здесь же.
    /// <summary>
    /// Строки отсутствий внутри диапазона дат в пределах области видимости вызывающего:
    /// администратор — все сотрудники, руководитель — своё подразделение, сотрудник — себя.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="startDate">Первая дата окна, включительно.</param>
    /// <param name="endDate">Последняя дата окна, включительно.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Строки окна, упорядоченные по дате, затем по имени сотрудника.</returns>
    /// <remarks>Перевёрнутые границы и окно длиннее MaxRangeDays календарных дней бросают ArgumentException (400) с разными кодами: DATE_RANGE_INVALID и DATE_RANGE_TOO_LONG. Имена и подразделения читаются одним пакетным запросом по всем идентификаторам сразу — без отдельных запросов на строку. Руководитель без подразделения получает пустой список: предикат области видимости не покрывает ни одну строку.</remarks>
    /// <exception cref="System.ArgumentException">Границы интервала дат некорректны или окно превышает разрешённую длину.</exception>
    public async Task<IReadOnlyList<AbsenceRangeRowDto>> GetAbsencesInRangeAsync(
        ActorContext caller,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken)
    {
        var from = startDate.Date;
        var until = endDate.Date;

        if (until < from)
        {
            throw new ArgumentException(
                "Границы диапазона перевёрнуты: дата «from» не может быть позже даты «to».",
                paramName: "DATE_RANGE_INVALID");
        }

        // Включённое окно: 31 календарный день проходит, 32 — отвергается.
        if ((until - from).TotalDays + 1 > MaxRangeDays)
        {
            throw new ArgumentException(
                "Диапазон дат слишком длинный: окно не превышает " + MaxRangeDays + " календарных дней.",
                paramName: "DATE_RANGE_TOO_LONG");
        }

        var absences = (await _absences.GetByDateRangeAsync(from, until, cancellationToken)).ToList();

        if (absences.Count == 0)
        {
            return Array.Empty<AbsenceRangeRowDto>();
        }

        // Один пакетный запрос к учётным записям по всем идентификаторам сразу: имя и подразделение
        // нужны каждой строке, отдельный запрос на строку дал бы лишние обращения.
        var keys = new Dictionary<Guid, Guid>();

        foreach (var absence in absences)
        {
            keys[absence.UserId] = absence.UserId;
        }

        var users = await _users.GetAllByIdsAsync(keys, cancellationToken);
        var rows = new List<AbsenceRangeRowDto>();

        foreach (var absence in absences)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Запись без учётной записи в ответ не попадает: её некому назвать.
            if (!users.TryGetValue(absence.UserId, out var user))
            {
                continue;
            }

            // Область видимости руководителя: чужое подразделение не попадает в ответ, и руководитель
            // без подразделения не получает ни одной строки (тот же предикат, что у чтения).
            if (caller.Role == UserRole.Manager && !IsInManagerScope(caller, user))
            {
                continue;
            }

            // Сотрудник закрыт политикой API, но проверка остаётся как страховка сервиса.
            if (caller.Role == UserRole.Employee && user.Id != caller.Id)
            {
                continue;
            }

            rows.Add(new AbsenceRangeRowDto
            {
                EmployeeId = user.Id,
                EmployeeName = user.FullName,
                Date = absence.Date.ToString(DateFormat, CultureInfo.InvariantCulture),
                Reason = absence.Reason.ToString(),
            });
        }

        // Порядок задаёт сервис: хранилище сортировки не даёт (EfAbsenceRepository.cs:108).
        rows.Sort((left, right) =>
        {
            var byDate = string.CompareOrdinal(left.Date, right.Date);

            if (byDate != 0)
            {
                return byDate;
            }

            var byName = string.CompareOrdinal(left.EmployeeName, right.EmployeeName);

            return byName != 0 ? byName : left.EmployeeId.CompareTo(right.EmployeeId);
        });

        return rows;
    }

    // Находит запись отсутствия этого сотрудника на эту календарную дату через активное закрытие
    // его отдела; null, когда ничего не блокирует старт.
    private async Task<Absence?> FindAbsenceForAsync(
        Guid employeeId,
        DateTime date,
        CancellationToken cancellationToken,
        User? user = null)
    {
        // Цель передаётся вызывающим, когда уже прочитана: повторного чтения учётной записи нет.
        if (user == null)
        {
            user = await _users.GetByIdAsync(employeeId, cancellationToken);
        }

        if (user == null)
        {
            return null;
        }

        var closure = await _periodClosures.GetActiveForDepartmentAsync(user.DepartmentId, cancellationToken);
        if (closure != null)
        {
            var absences = await _absences.GetForPeriodClosureAsync(closure.Id, cancellationToken);

            foreach (var entry in absences)
            {
                var absence = entry.Value;
                if (absence.UserId == employeeId && SameCalendarDay(absence.Date, date))
                {
                    return absence;
                }
            }
        }

        // BR27 привязан к календарной дате, а не к закрытию периода: отсутствие блокирует старт
        // даже без активного закрытия. Сравнение только по дате (.Date), без времени и поясов.
        foreach (var absence in await _absences.GetForEmployeeOnDateAsync(employeeId, date.Date, cancellationToken))
        {
            if (SameCalendarDay(absence.Date, date))
            {
                return absence;
            }
        }

        return null;
    }

    private static bool SameCalendarDay(DateTime left, DateTime right)
    {
        return left.Day == right.Day && left.Month == right.Month && left.Year == right.Year;
    }
}

