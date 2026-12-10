using WorkTime.Application.Common;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Exceptions;
using WorkTime.Domain.Rules;
namespace WorkTime.Application.Services;

/// <summary>
/// Жизненный цикл рабочего дня: старт (BR1, BR27), завершение (BR2, BR5, BR7) и автозакрытие с записью в журнал (BR3).
/// Отработанное время — интервал дня минус засчитанные перерывы (BR4, BR11); перерывы и отсутствия читаются из репозиториев.
/// </summary>
public class WorkTimeService
{

    // BR3: момент календарного дня, в который система авто-завершает открытую смену.
    private static readonly TimeSpan EndOfCalendarDay = TimeSpan.FromHours(23) + TimeSpan.FromMinutes(59) + TimeSpan.FromSeconds(59);

    private readonly IWorkDayRepository _workDays;

    private readonly IBreakRepository _breaks;

    private readonly IAbsenceRepository _absences;

    // BR3 + BR29/BR30: журнал пишется единым сервисом AuditLogService, день больше не
    // строит AuditLog сам.
    private readonly AuditLogService _auditLogs;

    // BR23.1: единая проверка закрытого расчётного периода — вызывается до любой правки данных.
    private readonly PeriodClosureService _periodGuard;

    /// <summary>
    /// Строит сервис поверх хранилищ дней, перерывов, отсутствий и журнала событий.
    /// </summary>
    /// <param name="workDays">Хранилище дней.</param>
    /// <param name="breaks">Хранилище перерывов: чтение по дням для итога отработанного времени.</param>
    /// <param name="absences">Хранилище отсутствий для проверки старта BR27.</param>
    /// <param name="auditLogs">Журнал событий: единый сервис записи (BR3, BR29/BR30).</param>
    /// <param name="periodGuard">Проверка BR23.1: правка данных внутри закрытого периода запрещена не администратору.</param>
    /// <returns></returns>
    public WorkTimeService(
        IWorkDayRepository workDays,
        IBreakRepository breaks,
        IAbsenceRepository absences,
        AuditLogService auditLogs,
        PeriodClosureService periodGuard)
    {
        _workDays = workDays;
        _breaks = breaks;
        _absences = absences;
        _auditLogs = auditLogs;
        _periodGuard = periodGuard;
    }

    /// <summary>
    /// Открытая смена сотрудника в текущий календарный день.
    /// </summary>
    /// <param name="employeeId">Сотрудник, чей день читается.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Открытый день или null, если показывать нечего; это чтение никогда не бросает исключение.</returns>
    public async Task<WorkDay?> GetOpenWorkDayAsync(Guid employeeId, CancellationToken cancellationToken)
    {
        var openDays = await _workDays.GetActiveForEmployeeOnDateAsync(employeeId, DateTime.UtcNow, cancellationToken);

        foreach (var entry in openDays)
        {
            return entry.Value;
        }

        return null;
    }

    /// <summary>Открытый день для явной календарной даты (без неявного перевода UTC в локальное время).</summary>
    /// <param name="employeeId">Идентификатор сотрудника.</param>
    /// <param name="date">Календарная дата без временной части.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Открытый рабочий день на заданную дату; null, если его нет.</returns>
    public async Task<WorkDay?> GetOpenWorkDayOnDateAsync(Guid employeeId, DateTime date, CancellationToken cancellationToken)
    {
        var found = await _workDays.GetActiveForEmployeeOnDateAsync(employeeId, date.Date, cancellationToken);
        return found.Values.FirstOrDefault();
    }

    /// <summary>История рабочих дней, открытые и завершённые, только для вызывающего.</summary>
    /// <param name="employeeId">Идентификатор сотрудника.</param>
    /// <param name="from">Начало диапазона дат.</param>
    /// <param name="to">Конец диапазона дат.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Рабочие дни в диапазоне дат, включая открытые и закрытые.</returns>
    public async Task<IEnumerable<WorkDay>> GetHistoryAsync(Guid employeeId, DateTime from, DateTime to,
        CancellationToken cancellationToken)
    {
        return await _workDays.GetForEmployeeInPeriodAsync(employeeId, from.Date, to.Date, cancellationToken);
    }

    /// <summary>
    /// Открывает рабочий день сотрудника на календарную дату (BR1, BR27).
    /// </summary>
    /// <param name="employeeId">Сотрудник, начинающий день.</param>
    /// <param name="date">Календарная дата дня.</param>
    /// <param name="startTime">Время начала смены.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса; при прямом вызове без контекста его роль читается из хранилища.</param>
    /// <returns>Только что открытый день.</returns>
    /// <remarks>Отсутствие на эту дату бросает BusinessRuleException BR27; второй старт при открытой смене в тот же день бросает BR1.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Смена уже открыта, день помечен отсутствием или начало смены запрещено правилом.</exception>
    public async Task<WorkDay> StartWorkDayAsync(
        Guid employeeId,
        DateTime date,
        TimeSpan startTime,
        CancellationToken cancellationToken,
        ActorContext? actor = null)
    {
        // BR27: отсутствие на эту календарную дату блокирует «Начать работу»; во всплывающей
        // подсказке автора называет Absence.CreatedByUserId.
        var blockingAbsences = await _absences.GetForEmployeeOnDateAsync(employeeId, date, cancellationToken);
        foreach (var absence in blockingAbsences)
        {
            throw new BusinessRuleException(
                "BR27",
                "Статус отсутствия [" + AbsenceReasonText(absence.Reason)
                + "] уже установлен для этой даты — снимет его руководитель (BR27).");
        }

        // BR1: второй старт в тот же календарный день блокируется; гейт спрашивает хранилище
        // дней напрямую (BR3 разрешает новый день после полуночи).
        var openDays = await _workDays.GetActiveForEmployeeOnDateAsync(employeeId, date, cancellationToken);
        if (openDays.Count > 0)
        {
            throw new BusinessRuleException(
                "BR1",
                "Рабочий день для этого сотрудника уже открыт — сначала завершите его (BR1).");
        }

        // BR23.1: закрытый период подразделения цели блокирует старт смены; сотрудник правит
        // свои данные, поэтому вызывающий и цель — один и тот же идентификатор.
        var isEmergency = await _periodGuard.EnsureEditableAsync(employeeId, employeeId, date, cancellationToken, actor: actor);

        var workDay = new WorkDay
        {
            Id = Guid.NewGuid(),
            UserId = employeeId,
            Date = date.Date,
            StartTime = startTime,
            EndTime = null,
            Status = WorkDayStatus.Active,
            CountedInReports = true,
            IsBreakLimitExceeded = false,
        };

        await _workDays.SaveAsync(workDay, cancellationToken);

        // BR1 + BR29/BR30: начало смены фиксируется в журнале как создание дня.
        await _auditLogs.WriteCreateAsync(
            employeeId,
            "WorkDay",
            workDay.Id,
            new { date = workDay.Date, startTime = workDay.StartTime, status = workDay.Status, userId = workDay.UserId },
            cancellationToken,
            isEmergency: isEmergency);
        return workDay;
    }

    /// <summary>
    /// Закрывает открытый рабочий день и фиксирует отработанное время (BR2, BR4, BR5, BR7, BR11).
    /// </summary>
    /// <param name="employeeId">Сотрудник, завершающий день.</param>
    /// <param name="workDayId">День для закрытия.</param>
    /// <param name="endTime">Время окончания смены.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса; при прямом вызове без контекста его роль читается из хранилища.</param>
    /// <returns>Завершённый день; менее 15 минут помечается как незасчитанный в отчётах (BR5).</returns>
    /// <remarks>Завершить можно только открытый день (BR2); открытый перерыв закрывается первым (BR7).</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Активной смены нет или завершение запрещено правилом.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Сотрудник или его открытая смена не найдены.</exception>
    public async Task<WorkDay> FinishWorkDayAsync(
        Guid employeeId,
        Guid workDayId,
        TimeSpan endTime,
        CancellationToken cancellationToken,
        ActorContext? actor = null)
    {
        var workDay = await _workDays.GetByIdAsync(workDayId, cancellationToken);
        if (workDay == null)
        {
            throw new EntityNotFoundException(workDayId, "WorkDay");
        }

        if (workDay.UserId != employeeId)
        {
            throw new BusinessRuleException("BR21", "Этот рабочий день принадлежит другому сотруднику.");
        }

        // BR2: «Завершить работу» недоступно, пока день не начат и ещё открыт.
        if (workDay.Status != WorkDayStatus.Active || workDay.EndTime != null)
        {
            throw new BusinessRuleException(
                "BR2",
                "Рабочий день не начат или уже завершён.");
        }

        // BR23.1: закрытый период подразделения владельца дня блокирует завершение смены.
        var isEmergency = await _periodGuard.EnsureEditableAsync(employeeId, workDay.UserId, workDay.Date, cancellationToken, actor: actor);

        // Снапшот ДО правки: журнал показывает состояние «до» (BR29/BR30).
        var before = WorkDaySnapshot(workDay);

        // BR7: ещё открытый перерыв завершается до закрытия дня.
        await FinishOpenBreaksAsync(workDayId, endTime, employeeId, cancellationToken);

        // Правка аудита 3.2/3.3: мьютекс убран, правка дня идёт через await без блокирующих вызовов.
        workDay.EndTime = endTime;
        workDay.Status = WorkDayStatus.Finished;

        var workedTime = await CalculateWorkedTimeAsync(workDay, cancellationToken);

        // BR5: меньше 15 минут отработано — день не считается в отчётах.
        workDay.CountedInReports = workedTime >= WorkTimeRules.MinDayDuration;

        await _workDays.SaveAsync(workDay, cancellationToken);

        // BR2 + BR29/BR30: завершение дня — правка с состоянием до и после; внутри закрытого
        // периода это экстренная корректировка (BR23.2).
        await _auditLogs.WriteUpdateAsync(
            employeeId,
            "WorkDay",
            workDay.Id,
            before,
            WorkDaySnapshot(workDay),
            cancellationToken,
            isEmergency: isEmergency);
        return workDay;
    }

    /// <summary>
    /// Закрытие открытой смены системой в 23:59:59 с записью автозавершения в журнале событий (BR3).
    /// </summary>
    /// <param name="employeeId">Владелец дня.</param>
    /// <param name="workDayId">День, который закрывает система.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса; при прямом вызове без контекста его роль читается из хранилища.</param>
    /// <returns>День, закрытый как AutoFinished.</returns>
    /// <remarks>Тот же путь данных, что у FinishWorkDayAsync: открытые перерывы закрываются, отработанное время пересчитывается.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Автозавершение запрещено: смена не открыта или нарушено правило длительности.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Сотрудник или его открытая смена не найдены.</exception>
    public async Task<WorkDay> AutoFinishWorkDayAsync(
        Guid employeeId,
        Guid workDayId,
        CancellationToken cancellationToken,
        ActorContext? actor = null)
    {
        var workDay = await _workDays.GetByIdAsync(workDayId, cancellationToken);
        if (workDay == null)
        {
            throw new EntityNotFoundException(workDayId, "WorkDay");
        }

        if (workDay.UserId != employeeId)
        {
            throw new BusinessRuleException("BR21", "Этот рабочий день принадлежит другому сотруднику.");
        }

        if (workDay.Status != WorkDayStatus.Active || workDay.EndTime != null)
        {
            throw new BusinessRuleException(
                "BR2",
                "Рабочий день не открыт — автозавершать нечего.");
        }

        // BR23.1: закрытый период подразделения владельца дня блокирует автозавершение смены.
        var isEmergency = await _periodGuard.EnsureEditableAsync(employeeId, workDay.UserId, workDay.Date, cancellationToken, actor: actor);

        await FinishOpenBreaksAsync(workDayId, EndOfCalendarDay, employeeId, cancellationToken);

        // Правка аудита 3.2/3.3: те же общие объекты, что и в FinishWorkDayAsync; мьютекс убран.
        // Снапшот ДО правки: журнал показывает состояние «до» (BR29/BR30).
        var before = WorkDaySnapshot(workDay);
        TimeSpan workedTime;

        workDay.EndTime = EndOfCalendarDay;
        workDay.Status = WorkDayStatus.AutoFinished;

        workedTime = await CalculateWorkedTimeAsync(workDay, cancellationToken);
        workDay.CountedInReports = workedTime >= WorkTimeRules.MinDayDuration;

        await _workDays.SaveAsync(workDay, cancellationToken);

        // BR3 + BR29/BR30: автозавершение пишется тем же сервисом журнала, автор записи — владелец смены.
        await _auditLogs.WriteUpdateAsync(
            employeeId,
            "WorkDay",
            workDay.Id,
            before,
            WorkDaySnapshot(workDay),
            cancellationToken,
            isEmergency: isEmergency);
        return workDay;
    }

    /// <summary>
    /// Автозакрытие всех открытых смен, чья дата раньше календарного дня <c>nowUtc</c> (фоновый BR3).
    /// </summary>
    /// <param name="nowUtc">Текущий момент серверного времени UTC; его календарный день не закрывается.</param>
    /// <param name="cancellationToken">Отменяет выборку и закрытие смен.</param>
    /// <returns>Число закрытых смен.</returns>
    /// <remarks>
    /// Автор записи смены — её владелец: смена закрывается тем же <see cref="AutoFinishWorkDayAsync"/>
    /// с <c>employeeId</c> = <c>WorkDay.UserId</c>, поэтому BR7, BR5 и журнал (BR29/BR30) не дублируются.
    /// Смена, которой помешало правило (BR23.1 — закрытый расчётный период, либо иное
    /// <see cref="BusinessRuleException"/>), пропускается: одна блокированная смена не роняет батч.
    /// Смена, исчезнувшая между выборкой и закрытием (<see cref="EntityNotFoundException"/>),
    /// тоже пропускается — батч не обрывается посередине тика и счётчик закрытых не теряется.
    /// Пропуск здесь не логируется — Application не знает <c>Microsoft.Extensions.Logging</c> и не
    /// должен его тянуть; итог тика пишет вызывающий (фоновая служба Api).
    /// </remarks>
    public async Task<int> AutoFinishOpenDaysAsync(DateTime nowUtc, CancellationToken cancellationToken = default)
    {
        var openDays = await _workDays.GetActiveBeforeAsync(nowUtc, cancellationToken);
        var closed = 0;

        foreach (var workDay in openDays)
        {
            try
            {
                await AutoFinishWorkDayAsync(workDay.UserId, workDay.Id, cancellationToken);
                closed++;
            }
            catch (BusinessRuleException)
            {
                // Правило не пускает эту смену (BR23.1 и другие) — пропускаем, батч продолжается.
            }
            catch (EntityNotFoundException)
            {
                // Смена исчезла между выборкой и закрытием (её удалили) — пропускаем ту же смену,
                // батч не обрывается посередине тика.
            }
        }

        return closed;
    }

    // Хелпер BR7: закрывает все ещё открытые перерывы дня в заданный момент; список перерывов
    // читается из репозитория, вызывающий его не присылает.
    private async Task FinishOpenBreaksAsync(
        Guid workDayId,
        TimeSpan endTime,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var dayBreaks = await _breaks.GetByWorkDayIdAsync(workDayId, cancellationToken);

        // Правка аудита 3.2/3.3: мьютекс убран, сохранение перерывов дня идёт через await.
        foreach (var workBreak in dayBreaks)
        {
            if (workBreak.EndTime != null)
            {
                continue;
            }

            // Снапшот ДО закрытия: endTime и duration ещё пустые (BR29/BR30).
            var before = BreakSnapshot(workBreak);

            var duration = endTime - workBreak.StartTime;
            workBreak.EndTime = endTime;
            workBreak.Duration = duration;

            // BR8: перерыв короче 5 минут нигде не учитывается.
            workBreak.CountedInReports = duration >= WorkTimeRules.MinBreakDuration;

            await _breaks.SaveAsync(workBreak, cancellationToken);

            // BR7 + BR29/BR30: закрытие открытого перерыва — правка перерыва в журнале.
            await _auditLogs.WriteUpdateAsync(
                actorId,
                "Break",
                workBreak.Id,
                before,
                BreakSnapshot(workBreak),
                cancellationToken);
        }
    }

    // BR4 + BR11: отработанное время = интервал от StartTime до EndTime минус длительности засчитанных
    // перерывов из IBreakRepository.GetByWorkDayIdAsync; открытые уже закрыты FinishOpenBreaksAsync.
    private async Task<TimeSpan> CalculateWorkedTimeAsync(
        WorkDay workDay,
        CancellationToken cancellationToken)
    {
        var elapsed = (workDay.EndTime ?? TimeSpan.Zero) - workDay.StartTime;

        var dayBreaks = await _breaks.GetByWorkDayIdAsync(workDay.Id, cancellationToken);

        var breaksTotal = TimeSpan.Zero;
        foreach (var workBreak in dayBreaks)
        {
            if (!workBreak.CountedInReports || workBreak.EndTime == null)
            {
                continue;
            }

            var duration = workBreak.Duration ?? (workBreak.EndTime.Value - workBreak.StartTime);
            breaksTotal += duration;
        }

        return elapsed - breaksTotal;
    }

    // Снапшоты дня и перерыва для старого и нового состояния журнала (BR29/BR30): компактный JSON формирует AuditLogService.
    private static object WorkDaySnapshot(WorkDay workDay)
    {
        return new
        {
            date = workDay.Date,
            startTime = workDay.StartTime,
            endTime = workDay.EndTime,
            status = workDay.Status,
            countedInReports = workDay.CountedInReports,
        };
    }

    private static object BreakSnapshot(Break workBreak)
    {
        return new
        {
            workDayId = workBreak.WorkDayId,
            startTime = workBreak.StartTime,
            endTime = workBreak.EndTime,
            duration = workBreak.Duration,
            countedInReports = workBreak.CountedInReports,
        };
    }

    // Русская метка причины отсутствия для всплывающей подсказки BR27.
    private static string AbsenceReasonText(AbsenceReason reason)
    {
        switch (reason)
        {
            case AbsenceReason.Sick:
                return "Больничный";
            case AbsenceReason.Leave:
                return "Отпуск";
            case AbsenceReason.DayOff:
                return "Выходной";
            default:
                return "Отсутствие";
        }
    }
}
