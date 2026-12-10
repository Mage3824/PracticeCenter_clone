// Сервис правил закрытия/вскрытия расчётного периода (BR23.1, BR23.2).
// EnsureEditableAsync — единая проверка BR23.1 для сервисов мутаций данных.
using WorkTime.Application.Common;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Exceptions;
namespace WorkTime.Application.Services;

/// <summary>
/// Расчётный период: закрытие (BR23.1) и вскрытие администратором с обязательной причиной
/// (BR23.2). Права по BR19 проверяет Api-слой, здесь — только данные периода и сами правила.
/// </summary>
/// <returns></returns>
public class PeriodClosureService
{
    private readonly IPeriodClosureRepository _periodClosures;

    private readonly AuditLogService _auditLogs;

    // BR23.1: проверка использует роль вызывающего из контекста запроса и подразделение цели.
    private readonly IUserRepository _users;

    /// <summary>
    /// Создаёт сервис поверх хранилища закрытий периода, журнала событий и хранилища аккаунтов.
    /// </summary>
    /// <param name="periodClosures">Хранилище закрытий периода.</param>
    /// <param name="auditLogs">Журнал событий, куда пишется закрытие и вскрытие.</param>
    /// <param name="users">Хранилище аккаунтов: подразделение цели для проверки BR23.1 и роль вызывающего при прямом вызове без контекста.</param>
    /// <returns></returns>
    public PeriodClosureService(
        IPeriodClosureRepository periodClosures,
        AuditLogService auditLogs,
        IUserRepository users)
    {
        _periodClosures = periodClosures;
        _auditLogs = auditLogs;
        _users = users;
    }

    /// <summary>
    /// Закрывает расчётный период (BR23.1) — правка данных внутри него становится запрещена.
    /// </summary>
    /// <param name="periodClosureId">Период, который закрывают.</param>
    /// <param name="actorId">Администратор, который закрыл период.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Закрытая запись периода.</returns>
    /// <remarks>Отсутствующий id — EntityNotFoundException; повторное закрытие — BusinessRuleException BR23.1.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Период уже закрыт или в его окне остались незакрытые смены.</exception>
    public async Task<PeriodClosure> ClosePeriodAsync(
        Guid periodClosureId,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var closure = await RequireClosureAsync(periodClosureId, cancellationToken);

        if (closure.IsClosed)
        {
            throw new BusinessRuleException("BR23.1", "Этот расчётный период уже закрыт.");
        }

        var before = PeriodClosureSnapshot(closure);

        closure.IsClosed = true;
        closure.ClosedAt = DateTime.UtcNow;
        closure.ClosedBy = actorId;

        await _periodClosures.SaveAsync(closure, cancellationToken);
        // BR29/BR30: журнал пишется снапшотами состояния до и после.
        await _auditLogs.WriteUpdateAsync(
            actorId,
            "PeriodClosure",
            periodClosureId,
            before,
            PeriodClosureSnapshot(closure),
            cancellationToken);

        return closure;
    }

    // BR23.2: разбор причины идёт перед существованием id — тот же порядок, что был в контроллере.
    /// <summary>
    /// Вскрывает закрытый период (BR23.2) с обязательной причиной или номером акта; изменение
    /// логируется как «Экстренная корректировка».
    /// </summary>
    /// <param name="periodClosureId">Период, который вскрывают.</param>
    /// <param name="reason">Обязательная причина или номер акта.</param>
    /// <param name="actorId">Администратор, который вскрыл период.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <returns>Открытая запись периода с сохранённой причиной вскрытия.</returns>
    /// <remarks>Пустая причина разбирается раньше существования id — тот же порядок, что был в контроллере; открытый период — BusinessRuleException BR23.2.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Период не закрыт, или переоткрытие запрещено (например, отчёт уже сформирован).</exception>
    public async Task<PeriodClosure> ReopenPeriodAsync(
        Guid periodClosureId,
        string? reason,
        Guid actorId,
        CancellationToken cancellationToken)
    {
        var reasonText = RequireText(reason, "reason");

        var closure = await RequireClosureAsync(periodClosureId, cancellationToken);

        if (!closure.IsClosed)
        {
            throw new BusinessRuleException("BR23.2", "Переоткрыть можно только закрытый расчётный период.");
        }

        var before = PeriodClosureSnapshot(closure);

        closure.IsClosed = false;
        closure.ReopenReason = reasonText;
        closure.ReopenedByUserId = actorId;

        await _periodClosures.SaveAsync(closure, cancellationToken);
        // BR29/BR30: action журнала — EmergencyAdjustment; текст «Экстренная корректировка: <причина>» остаётся строкой after-снапшота.
        await _auditLogs.WriteUpdateAsync(
            actorId,
            "PeriodClosure",
            periodClosureId,
            before,
            new
            {
                isClosed = false,
                closedAt = closure.ClosedAt,
                closedBy = closure.ClosedBy,
                reopenReason = closure.ReopenReason,
                reopenedByUserId = closure.ReopenedByUserId,
                emergencyAdjustment = "Экстренная корректировка: " + reasonText,
            },
            cancellationToken,
            isEmergency: true);

        return closure;
    }

    // BR23.1: период ищется по подразделению ЦЕЛИ на календарный месяц ДАТЫ правки, право — по роли вызывающего.
    // Чужие данные отвергает скоуп Api-слоя (403), поэтому ручных проверок «роль = руководитель моего отдела» здесь нет.
    /// <summary>
    /// Проверка BR23.1: правка данных внутри закрытого расчётного периода. Возвращает true, когда
    /// период подразделения цели на месяц даты закрыт и правку выполняет администратор.
    /// </summary>
    /// <param name="actorId">Кто правит данные; его роль решает, разрешена ли правка.</param>
    /// <param name="targetUserId">Сотрудник, чьи данные правятся; его подразделение задаёт период.</param>
    /// <param name="date">Дата правимых данных — её календарные год и месяц.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса; при прямом вызове без контекста его роль читается из хранилища.</param>
    /// <param name="target">Цель, уже загруженная вызывающим; переиспользуется вместо чтения по targetUserId.</param>
    /// <returns>true, если период закрыт и вызывающий администратор; false, если закрытия нет или период открыт.</returns>
    /// <remarks>Администратор правит закрытый период после вскрытия (BR23.2) либо как экстренную корректировку: журнал такой правки пишется с AuditAction.EmergencyAdjustment и строкой-маркером в after-снапшоте.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Период закрыт и правка разрешена не администратору (BR23.1).</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Вызывающий или цель не найдены.</exception>
    public async Task<bool> EnsureEditableAsync(
        Guid actorId,
        Guid targetUserId,
        DateTime date,
        CancellationToken cancellationToken,
        ActorContext? actor = null,
        User? target = null)
    {
        if (target == null)
        {
            target = await RequireUserAsync(targetUserId, cancellationToken);
        }

        // Без контекста запроса роль берётся из уже загруженной цели (правка своя) либо читается один раз по actorId.
        if (actor == null)
        {
            if (actorId == target.Id)
            {
                actor = ActorContext.FromUser(target);
            }
            else
            {
                var storedActor = await RequireUserAsync(actorId, cancellationToken);
                actor = ActorContext.FromUser(storedActor);
            }
        }

        var closure = await _periodClosures.GetForDepartmentOnMonthAsync(
            target.DepartmentId,
            date.Year,
            date.Month,
            cancellationToken);

        if (closure == null || !closure.IsClosed)
        {
            return false;
        }

        if (actor.Role != UserRole.Admin)
        {
            throw new BusinessRuleException(
                "BR23.1",
                "Расчётный период закрыт — правка данных внутри него запрещена (BR23.1).");
        }

        return true;
    }

    /// <summary>
    /// Проверка BR23.1 с уже загруженной целью: подразделение цели берётся из переданного User,
    /// повторного чтения аккаунта цели нет.
    /// </summary>
    /// <param name="actorId">Кто правит данные; его роль решает, разрешена ли правка.</param>
    /// <param name="target">Цель правки, загруженная вызывающим.</param>
    /// <param name="date">Дата правимых данных — её календарные год и месяц.</param>
    /// <param name="cancellationToken">Отменяет обращения к хранилищу.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса; при прямом вызове без контекста его роль читается из хранилища.</param>
    /// <returns>true, если период закрыт и вызывающий администратор; false, если закрытия нет или период открыт.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Период закрыт и правка разрешена не администратору (BR23.1).</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Вызывающий не найден.</exception>
    public async Task<bool> EnsureEditableAsync(
        Guid actorId,
        User target,
        DateTime date,
        CancellationToken cancellationToken,
        ActorContext? actor = null)
        => await EnsureEditableAsync(actorId, target.Id, date, cancellationToken, actor: actor, target: target);

    private async Task<User> RequireUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(userId, cancellationToken);
        if (user == null)
        {
            throw new EntityNotFoundException(userId, "User");
        }

        return user;
    }

    // Снапшот состояния периода для записи «до/после» в журнале (BR29/BR30): компактный JSON формирует AuditLogService.
    private static object PeriodClosureSnapshot(PeriodClosure closure)
    {
        return new
        {
            isClosed = closure.IsClosed,
            closedAt = closure.ClosedAt,
            closedBy = closure.ClosedBy,
            reopenReason = closure.ReopenReason,
            reopenedByUserId = closure.ReopenedByUserId,
        };
    }

    private async Task<PeriodClosure> RequireClosureAsync(
        Guid periodClosureId,
        CancellationToken cancellationToken)
    {
        var closure = await _periodClosures.GetByIdAsync(periodClosureId, cancellationToken);
        if (closure == null)
        {
            throw new EntityNotFoundException(periodClosureId, "PeriodClosure");
        }

        return closure;
    }

    // Синтаксический контроль поля, который раньше делал контроллер через RequestParsers:
    // то же сообщение и тот же код в paramName (Application-слой не ссылается на Api-слой).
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
}
