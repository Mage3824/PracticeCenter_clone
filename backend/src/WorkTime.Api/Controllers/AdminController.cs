// Эндпоинт 15 из api-contracts.md (GET /api/audit-logs). Конструктор принимает только сервисы
// прикладного слоя: репозиторий в контроллере не используется.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Contracts;
using WorkTime.Api.Contracts.Mapping;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Services;

namespace WorkTime.Api.Controllers;

/// <summary>Административные чтения и операции над расчётными периодами: доступ только администратору (BR29, BR23.1, BR23.2).</summary>
/// <returns></returns>
[ApiController]
[Route("api/admin")]
[Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
public class AdminController : Microsoft.AspNetCore.Mvc.ControllerBase
{
    private readonly AuditLogService _auditLogs;

    private readonly PeriodClosureService _periodClosures;

    private readonly ActorContext _actor;

    private readonly RequestContextProvider _requestContext;

    /// <summary>Контроллер администратора: журнал событий и сервис расчётных периодов.</summary>
    /// <param name="auditLogs">Сервис журнала событий.</param>
    /// <param name="periodClosures">Сервис расчётных периодов.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: его id и роль используются проверками.</param>
    /// <param name="requestContext">Контекст текущего запроса с ролью и субъектом.</param>
    /// <returns></returns>
    public AdminController(
        AuditLogService auditLogs,
        PeriodClosureService periodClosures,
        ActorContext actor,
        RequestContextProvider requestContext)
    {
        _auditLogs = auditLogs;
        _periodClosures = periodClosures;
        _actor = actor;
        _requestContext = requestContext;
    }

    /// <summary>История событий одной сущности: клиент передаёт критерий entityId, а не список записей (BR30 несёт предыдущее значение, автора и время). 200 со списком AuditLogWire, 400 на нечитаемый id.</summary>
    /// <param name="entityId">Идентификатор сущности, чью историю событий запрашивают.</param>
    /// <returns>200 с массивом записей журнала событий сущности; 400 без entityId; ошибки домена — конверт промежуточного компонента ASP.NET.</returns>
    /// <exception cref="System.ArgumentException"><c>entityId</c> равен <c>Guid.Empty</c>.</exception>
    [HttpGet("/api/audit-logs")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(AuditLogWire[]))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAuditHistory(Guid entityId)
    {
        var cancellationToken = _requestContext.GetStopSignal();

        if (entityId == Guid.Empty)
        {
            throw new ArgumentException(
                "Параметр запроса «entityId» обязателен.",
                paramName: "ENTITY_ID_MISSING");
        }

        var history = await _auditLogs.GetEntityHistoryAsync(entityId, cancellationToken);
        return Ok(WireConversion.FromAuditLogs(history));
    }

    // Проверка непригодного состояния периода — BR12 в сервисе отчётов, не в контроллере.
    /// <summary>Закрывает расчётный период (BR23.1): с этого момента редактирование данных внутри периода блокируется. 200 с PeriodClosureWire, 404 на неизвестный id, 409 на уже закрытый период.</summary>
    /// <param name="periodClosureId">Идентификатор расчётного периода.</param>
    /// <returns>200 с проводной формой закрытого расчётного периода; непригодное состояние — ошибка домена в конверте промежуточного компонента ASP.NET.</returns>
    [HttpPost("/api/period-closures/{periodClosureId}/close")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(PeriodClosureWire))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ClosePeriod(Guid periodClosureId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        var closure = await _periodClosures.ClosePeriodAsync(periodClosureId, actorId, cancellationToken);
        return Ok(ManagementWireConversion.FromPeriodClosure(closure));
    }

    // Порядок отказов прежний: сначала личность, затем причина, затем id; 409 — по состоянию периода.
    /// <summary>Вскрывает закрытый расчётный период (BR23.2): причина или номер акта обязательны, операция логируется как экстренная корректировка. 200 с PeriodClosureWire, 400 на пустую причину, 404 на неизвестный id, 409 на незакрытый период.</summary>
    /// <param name="periodClosureId">Идентификатор расчётного периода.</param>
    /// <param name="payload">Проводный запрос вскрытия периода с причиной или номером акта.</param>
    /// <returns>200 с проводной формой вскрытого расчётного периода; без причины или акта — ошибка домена в конверте промежуточного компонента ASP.NET.</returns>
    [HttpPost("/api/period-closures/{periodClosureId}/reopen")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(PeriodClosureWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReopenPeriod(Guid periodClosureId, ReopenPeriodRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        var closure = await _periodClosures.ReopenPeriodAsync(
            periodClosureId, payload.Reason, actorId, cancellationToken);
        return Ok(ManagementWireConversion.FromPeriodClosure(closure));
    }
}

