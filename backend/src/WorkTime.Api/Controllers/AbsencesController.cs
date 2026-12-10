// Эндпоинт 11 из api-contracts.md: статусы отсутствия (BR25, BR27, BR28). Дата и причина
// читаются напрямую (DateOnly / AbsenceReason), область видимости чтения фильтрует сервис.
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Contracts;
using WorkTime.Api.Contracts.Mapping;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Services;

namespace WorkTime.Api.Controllers;

/// <summary>Статусы отсутствия сотрудников. Управление — руководитель/администратор (BR25, BR28).
/// Чтение — в области видимости вызывающего: сотрудник только себя, руководитель свой отдел, администратор всех.</summary>
[ApiController]
[Route("api/absences")]
[Authorize]
public class AbsencesController : ControllerBase
{
    private readonly AbsenceService _absenceService;
    private readonly ActorContext _actor;
    private readonly RequestContextProvider _requestContext;

    /// <summary>Контроллер отсутствий: сервис статусов, разрешённый вызывающий запроса и контекст запроса.</summary>
    /// <param name="absenceService">Сервис статусов отсутствия.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: его id и роль используются проверками BR25 и области видимости.</param>
    /// <param name="requestContext">Контекст текущего запроса с токеном остановки.</param>
    /// <returns></returns>
    public AbsencesController(
        AbsenceService absenceService,
        ActorContext actor,
        RequestContextProvider requestContext)
    {
        _absenceService = absenceService;
        _actor = actor;
        _requestContext = requestContext;
    }

    /// <summary>Ставит или меняет статус отсутствия на день (BR25 — право и причина, BR28 — сохранение
    /// переиспользует id существующей записи за день).</summary>
    /// <param name="employeeId">Сотрудник, чей день помечается.</param>
    /// <param name="payload">Дата и причина статуса; читаются напрямую, без ручных парсеров.</param>
    /// <returns>200 с AbsenceWire; 400 на невалидные поля; 403 вне области видимости вызывающего; 404 на неизвестного вызывающего или сотрудника; 409 на BR25 как страховка прямого вызова сервиса.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Вызывающий или сотрудник не найдены — 404 (вызывающего разрешает промежуточный компонент ASP.NET).</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Закрытый расчётный период подразделения цели (BR23.1) — 409.</exception>
    [HttpPost("{employeeId}")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(AbsenceWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetAbsence(Guid employeeId, SetAbsenceRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        // Предикат области видимости читает цель один раз; она же передаётся в сервис, чтобы страховка BR25
        // и проверка BR23.1 не перечитывали строки users.
        var target = await _absenceService.ResolveWritableTargetAsync(_actor, employeeId, cancellationToken);
        if (target == null)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Сотрудник вне области видимости вызывающего."));
        }

        var absence = await _absenceService.UpsertAbsenceAsync(
            _actor,
            employeeId,
            payload.Date!.Value.ToDateTime(TimeOnly.MinValue),
            payload.Reason!.Value,
            cancellationToken,
            target);
        return Ok(WireConversion.FromAbsence(absence));
    }

    /// <summary>PUT — та же семантика, что и POST: BR28 сохранение переиспользует id существующей записи за день.</summary>
    /// <param name="employeeId">Сотрудник, чей день помечается.</param>
    /// <param name="payload">Дата и причина статуса; читаются напрямую, без ручных парсеров.</param>
    /// <returns>200 с AbsenceWire; 400 на невалидные поля; 403 вне области видимости вызывающего; 404 на неизвестного вызывающего или сотрудника; 409 на BR25 как страховка прямого вызова сервиса.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Вызывающий или сотрудник не найдены — 404 (вызывающего разрешает промежуточный компонент ASP.NET).</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Закрытый расчётный период подразделения цели (BR23.1) — 409.</exception>
    [HttpPut("{employeeId}")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(AbsenceWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateAbsence(Guid employeeId, SetAbsenceRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        // Предикат области видимости читает цель один раз; она же передаётся в сервис, чтобы страховка BR25
        // и проверка BR23.1 не перечитывали строки users.
        var target = await _absenceService.ResolveWritableTargetAsync(_actor, employeeId, cancellationToken);
        if (target == null)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Сотрудник вне области видимости вызывающего."));
        }

        var absence = await _absenceService.UpsertAbsenceAsync(
            _actor,
            employeeId,
            payload.Date!.Value.ToDateTime(TimeOnly.MinValue),
            payload.Reason!.Value,
            cancellationToken,
            target);
        return Ok(WireConversion.FromAbsence(absence));
    }

    /// <summary>Статус отсутствия за день (BR27 — подсказка в интерфейсе). Без date — сегодняшний день.</summary>
    /// <param name="employeeId">Сотрудник, статус которого читают.</param>
    /// <param name="date">Календарная дата; пустая — сегодня.</param>
    /// <returns>200 с одиночным AbsenceWire; 403 вне области видимости вызывающего; 400 на нечитаемую дату; 404 — отсутствия на дату нет (uq_absences_user_date гарантирует максимум одну запись на сотрудника в день).</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Сотрудник не найден — 404 для руководителя и администратора.</exception>
    [HttpGet("{employeeId}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(AbsenceWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAbsenceForDate(Guid employeeId, [FromQuery] DateOnly? date)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var caller = _actor;

        if (!await _absenceService.CanReadEmployeeAsync(_actor, employeeId, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Сотрудник вне области видимости вызывающего."));
        }

        var day = (date ?? DateOnly.FromDateTime(DateTime.Today)).ToDateTime(TimeOnly.MinValue);
        var found = await _absenceService.GetAbsencesForEmployeeOnDateAsync(employeeId, day, cancellationToken);
        var absence = found.FirstOrDefault();

        return absence is null ? NotFound() : Ok(WireConversion.FromAbsence(absence));
    }

    /// <summary>Отсутствия в диапазоне дат в области видимости вызывающего: сотрудник — свои,
    /// руководитель — свой отдел, администратор — все. Окно включённое, не длиннее 31 дня.</summary>
    /// <param name="from">Нижняя граница окна включительно.</param>
    /// <param name="to">Верхняя граница окна включительно.</param>
    /// <returns>200 со списком AbsenceRangeWire (пустой список, когда строк нет); 400 на перевёрнутые границы (DATE_RANGE_INVALID) и на окно длиннее 31 дня (DATE_RANGE_TOO_LONG).</returns>
    /// <exception cref="System.ArgumentException">Перевёрнутые границы или окно длиннее MaxRangeDays — 400.</exception>
    [HttpGet("")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(AbsenceRangeWire[]))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAbsencesInRange(
        [FromQuery, Required] DateOnly? from,
        [FromQuery, Required] DateOnly? to)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var caller = _actor;

        var rows = await _absenceService.GetAbsencesInRangeAsync(
            _actor,
            from!.Value.ToDateTime(TimeOnly.MinValue),
            to!.Value.ToDateTime(TimeOnly.MinValue),
            cancellationToken);
        return Ok(AbsenceRangeWireConversion.FromRows(rows));
    }
}
