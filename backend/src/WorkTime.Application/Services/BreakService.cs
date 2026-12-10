// BR11: время перерыва вычитается из отработанного и никогда не прибавляется.
// Перерывы дня сервис находит сам через IBreakRepository.GetByWorkDayIdAsync, поэтому ни один метод не получает список id перерывов.
using WorkTime.Application.Common;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Exceptions;
using WorkTime.Domain.Rules;
namespace WorkTime.Application.Services;

/// <summary>
/// Перерывы внутри открытого рабочего дня: только в активном дне (BR6), не больше одного открытого
/// перерыва (BR10), короткие перерывы исключаются, а не отклоняются (BR8), и лимит 4 часа
/// фиксируется как флаг, а не как ошибка (BR9).
/// </summary>
/// <returns></returns>
public class BreakService
{
    private readonly IBreakRepository _breaks;

    // Проверяет, что день, к которому относится перерыв, ещё открыт (BR6), и находит владельца
    // перерыва.
    private readonly IWorkDayRepository _workDays;

    // BR29/BR30: журнал пишется единым сервисом AuditLogService.
    private readonly AuditLogService _auditLogs;

    // BR23.1: единая проверка закрытого расчётного периода — вызывается до любой правки данных.
    private readonly PeriodClosureService _periodGuard;

    /// <summary>
    /// Строит сервис поверх хранилища перерывов и хранилища дней, доказывающего открытость дня.
    /// </summary>
    /// <param name="breaks">Хранилище перерывов.</param>
    /// <param name="workDays">Хранилище дней: день перерыва и его открытое состояние (BR6, BR21).</param>
    /// <param name="auditLogs">Журнал событий: единый сервис записей (BR29, BR30).</param>
    /// <param name="periodGuard">Проверка BR23.1: правка данных внутри закрытого периода запрещена не администратору.</param>
    /// <returns></returns>
    public BreakService(
        IBreakRepository breaks,
        IWorkDayRepository workDays,
        AuditLogService auditLogs,
        PeriodClosureService periodGuard)
    {
        _breaks = breaks;
        _workDays = workDays;
        _auditLogs = auditLogs;
        _periodGuard = periodGuard;
    }

    /// <summary>
    /// Открывает перерыв внутри активного рабочего дня (BR6, BR9, BR10).
    /// </summary>
    /// <param name="employeeId">Владелец дня, к которому относится перерыв.</param>
    /// <param name="workDayId">День, внутри которого открыт перерыв.</param>
    /// <param name="startTime">Время начала перерыва.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса; при прямом вызове без контекста его роль читается из хранилища.</param>
    /// <returns>Запись открытого перерыва.</returns>
    /// <remarks>Закрытый день бросает BusinessRuleException BR6; второй открытый перерыв бросает BR10. Превышение лимита 4 часа только помечает день (BR9).</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Перерыв нельзя открыть: смена не идёт или нарушено правило перерывов.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день не найден.</exception>
    public async Task<Break> StartBreakAsync(
        Guid employeeId,
        Guid workDayId,
        TimeSpan startTime,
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

        // BR6: перерыв можно начать только между «Начать работу» и «Завершить работу».
        if (workDay.Status != WorkDayStatus.Active || workDay.EndTime != null)
        {
            throw new BusinessRuleException(
                "BR6",
                "Начать перерыв можно только в открытом рабочем дне.");
        }

        var openBreaks = await _breaks.GetUnfinishedForEmployeeAsync(employeeId, cancellationToken);
        if (openBreaks.Count > 0)
        {
            throw new BusinessRuleException(
                "BR10",
                "Другой перерыв ещё открыт — сначала завершите его.");
        }

        // BR23.1: закрытый период подразделения владельца дня блокирует открытие перерыва.
        var isEmergency = await _periodGuard.EnsureEditableAsync(employeeId, workDay.UserId, workDay.Date, cancellationToken, actor: actor);

        var alreadyTaken = await SumCountedBreakTimeAsync(workDayId, Guid.Empty, cancellationToken);
        if (alreadyTaken >= WorkTimeRules.MaxBreakDuration)
        {
            workDay.IsBreakLimitExceeded = true;
            await _workDays.SaveAsync(workDay, cancellationToken);
        }

        var workBreak = new Break
        {
            Id = Guid.NewGuid(),
            WorkDayId = workDayId,
            StartTime = startTime,
            EndTime = null,
            Duration = null,
            CountedInReports = true,
        };

        await _breaks.SaveAsync(workBreak, cancellationToken);

        // BR10 + BR29/BR30: открытие перерыва — создание в журнале.
        await _auditLogs.WriteCreateAsync(employeeId, "Break", workBreak.Id, BreakSnapshot(workBreak), cancellationToken, isEmergency: isEmergency);
        return workBreak;
    }

    /// <summary>
    /// Закрывает открытый перерыв и фиксирует, засчитывается ли он в отработанное время (BR6, BR8, BR9, BR21).
    /// </summary>
    /// <param name="breakId">Перерыв для закрытия.</param>
    /// <param name="endTime">Время окончания перерыва.</param>
    /// <param name="employeeId">Сотрудник, выполняющий действие — должен владеть днём (BR21).</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса; при прямом вызове без контекста его роль читается из хранилища.</param>
    /// <returns>Завершённый перерыв; перерыв менее 5 минут сохраняется как незасчитанный (BR8).</returns>
    /// <remarks>Чужой перерыв бросает BusinessRuleException BR21; закрытый день бросает BR6. Лимит 4 часа помечает день, но не отклоняет (BR9).</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Перерыв уже закрыт или время выхода не позже времени входа.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день или открытый перерыв не найдены.</exception>
    public async Task<Break> FinishBreakAsync(
        Guid breakId,
        TimeSpan endTime,
        Guid employeeId,
        CancellationToken cancellationToken,
        ActorContext? actor = null)
    {
        var workBreak = await _breaks.GetByIdAsync(breakId, cancellationToken);
        if (workBreak == null)
        {
            throw new EntityNotFoundException(breakId, "Break");
        }

        if (workBreak.EndTime != null)
        {
            throw new BusinessRuleException(
                "BR10",
                "Этот перерыв уже завершён.");
        }

        var workDay = await _workDays.GetByIdAsync(workBreak.WorkDayId, cancellationToken);
        if (workDay == null)
        {
            throw new EntityNotFoundException(workBreak.WorkDayId, "WorkDay");
        }

        // BR21 (правка аудита 4.1): перерыв завершает только владелец рабочего дня; чужой
        // перерыв — бизнес-ошибка BR21 (409 в глобальном обработчике), а не безмолвная чужая правка.
        if (workDay.UserId != employeeId)
        {
            throw new BusinessRuleException(
                "BR21",
                "Этот перерыв принадлежит чужому рабочему дню (BR21).");
        }

        // BR6: завершение осмысленно, пока день-владелец ещё открыт.
        if (workDay.Status != WorkDayStatus.Active || workDay.EndTime != null)
        {
            throw new BusinessRuleException(
                "BR6",
                "Этот перерыв относится к рабочему дню, который не открыт.");
        }

        var duration = endTime - workBreak.StartTime;
        if (duration < TimeSpan.Zero)
        {
            throw new BusinessRuleException(
                "BR8",
                "Время окончания перерыва раньше времени его начала.");
        }

        // Правка аудита 3.2/3.3: мьютекс убран, путь вызова полностью асинхронный.
        // BR23.1: закрытый период подразделения владельца дня блокирует завершение перерыва.
        var isEmergency = await _periodGuard.EnsureEditableAsync(employeeId, workDay.UserId, workDay.Date, cancellationToken, actor: actor);

        var otherBreaks = await SumCountedBreakTimeAsync(workBreak.WorkDayId, workBreak.Id, cancellationToken);
        if (otherBreaks + duration > WorkTimeRules.MaxBreakDuration)
        {
            workDay.IsBreakLimitExceeded = true;
            await _workDays.SaveAsync(workDay, cancellationToken);
        }

        // Снапшот ДО закрытия: endTime/duration ещё пустые, перерыв ещё засчитан (BR29/BR30).
        var before = BreakSnapshot(workBreak);

        workBreak.EndTime = endTime;
        workBreak.Duration = duration;

        workBreak.CountedInReports = duration >= WorkTimeRules.MinBreakDuration;

        await _breaks.SaveAsync(workBreak, cancellationToken);

        // BR8 + BR29/BR30: закрытие перерыва — правка с JSON до и после.
        await _auditLogs.WriteUpdateAsync(employeeId, "Break", workBreak.Id, before, BreakSnapshot(workBreak), cancellationToken, isEmergency: isEmergency);
        return workBreak;
    }

    /// <summary>
    /// Перерывы рабочего дня, принадлежащего вызывающему: день должен существовать и принадлежать
    /// ему (BR21). Чтение данных, поэтому проверка закрытого расчётного периода (BR23.1) не вызывается.
    /// </summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <param name="callerId">Идентификатор вызывающего из токена.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Перерывы дня в детерминированном порядке: по времени начала, затем по идентификатору.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день с этим идентификатором не найден.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">День принадлежит другому сотруднику (BR21).</exception>
    public async Task<IEnumerable<Break>> GetBreaksForWorkDayAsync(
        Guid workDayId,
        Guid callerId,
        CancellationToken cancellationToken)
    {
        var workDay = await _workDays.GetByIdAsync(workDayId, cancellationToken);
        if (workDay == null)
        {
            throw new EntityNotFoundException(workDayId, "WorkDay");
        }

        if (workDay.UserId != callerId)
        {
            throw new BusinessRuleException(
                "BR21",
                "Этот рабочий день принадлежит другому сотруднику.");
        }

        var dayBreaks = await _breaks.GetByWorkDayIdAsync(workDayId, cancellationToken);
        return dayBreaks
            .OrderBy(b => b.StartTime)
            .ThenBy(b => b.Id);
    }

    // Снапшот перерыва для записей журнала «до/после» (BR29/BR30): компактный JSON делает AuditLogService.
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

    // Сумма засчитанных завершённых перерывов дня; перерыв с id, равным excludeBreakId, пропускается.
    // Передайте Guid.Empty, чтобы включить все перерывы дня.
    private async Task<TimeSpan> SumCountedBreakTimeAsync(
        Guid workDayId,
        Guid excludeBreakId,
        CancellationToken cancellationToken)
    {
        var dayBreaks = await _breaks.GetByWorkDayIdAsync(workDayId, cancellationToken);

        var total = TimeSpan.Zero;
        foreach (var workBreak in dayBreaks)
        {
            if (workBreak.Id == excludeBreakId)
            {
                continue;
            }

            if (!workBreak.CountedInReports || workBreak.EndTime == null)
            {
                continue;
            }

            var duration = workBreak.Duration ?? (workBreak.EndTime.Value - workBreak.StartTime);
            total += duration;
        }

        return total;
    }
}
