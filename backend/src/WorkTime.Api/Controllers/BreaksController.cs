// Эндпоинты 5 и 6 из api-contracts.md.
// Владелец перерыва при завершении находится через Break.WorkDayId.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Contracts;
using WorkTime.Api.Contracts.Mapping;
using WorkTime.Api.Contracts.Validators;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Services;

namespace WorkTime.Api.Controllers;

/// <summary>Перерывы рабочего дня: начало адресуется днём, которому принадлежит перерыв (BR6), закрытие — только id перерыва. Все аутентифицированные роли (BR19), владение днём проверяет сервис (BR21 — 409).</summary>
/// <returns></returns>
[ApiController]
[Route("api")]
[Authorize]
public class BreaksController : Microsoft.AspNetCore.Mvc.ControllerBase
{
    private readonly BreakService _breakService;

    private readonly ActorContext _actor;

    private readonly RequestContextProvider _requestContext;

    /// <summary>Контроллер перерывов: сервис перерывов и проверка личности субъекта.</summary>
    /// <param name="breakService">Сервис перерывов.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: его id и роль используются проверками.</param>
    /// <param name="requestContext">Контекст текущего запроса с ролью и субъектом.</param>
    /// <returns></returns>
    public BreaksController(
        BreakService breakService,
        ActorContext actor,
        RequestContextProvider requestContext)
    {
        _breakService = breakService;
        _actor = actor;
        _requestContext = requestContext;
    }

    /// <summary>Перерывы рабочего дня, принадлежащего вызывающему (BR21 — 409 на чужой день).</summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <returns>200 с массивом BreakWire дня в порядке хранилища: по времени начала, затем по id.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день с этим идентификатором не найден — 404.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Чужой рабочий день (BR21) — 409.</exception>
    [HttpGet("work-days/{workDayId}/breaks")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BreakWire[]))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GetBreaks(Guid workDayId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var callerId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var dayBreaks = await _breakService.GetBreaksForWorkDayAsync(workDayId, callerId, cancellationToken);

        var wires = dayBreaks
            .Select(WireConversion.FromBreak)
            .ToArray();

        return Ok(wires);
    }

    /// <summary>Начинает перерыв открытого рабочего дня: BR6 (день не открыт), BR10 (перерыв уже открыт) и BR21 (чужой день) — 409. Превышение лимита перерывов в 4 часа (BR9) — не ошибка: день получает флаг isBreakLimitExceeded.</summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <param name="payload">Проводный запрос начала перерыва.</param>
    /// <returns>200 с BreakWire открытого перерыва; 400 на нечитаемое время, 404 на неизвестный рабочий день.</returns>
    [HttpPost("work-days/{workDayId}/breaks/start")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BreakWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> StartBreak(Guid workDayId, StartBreakRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var employeeId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        var startTime = RequestParsers.ParseTimeOfDayText(payload.StartTime, "startTime");

        var workBreak = await _breakService.StartBreakAsync(employeeId, workDayId, startTime, cancellationToken, actor: _actor);
        return Ok(WireConversion.FromBreak(workBreak));
    }

    /// <summary>Закрывает перерыв: BR6, BR8 (конец раньше начала) и BR10 (уже закрыт) — 409. Перерыв короче пяти минут закрывается без ошибки и не считается в отчётах (BR8): countedInReports = false.</summary>
    /// <param name="breakId">Идентификатор перерыва.</param>
    /// <param name="payload">Проводный запрос завершения перерыва.</param>
    /// <returns>200 с BreakWire закрытого перерыва; 400 на нечитаемое время, 404 на неизвестный перерыв.</returns>
    [HttpPost("breaks/{breakId}/finish")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(BreakWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> FinishBreak(Guid breakId, FinishBreakRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var employeeId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        var endTime = RequestParsers.ParseTimeOfDayText(payload.EndTime, "endTime");

        var workBreak = await _breakService.FinishBreakAsync(breakId, endTime, employeeId, cancellationToken, actor: _actor);
        return Ok(WireConversion.FromBreak(workBreak));
    }
}

