// Эндпоинты 2 и 3 из api-contracts.md плюс чтение «текущей смены» для фронтенда после
// перезагрузки страницы. Отказы BR1, BR2 и BR21 бросают сервисы, 409 и 404 даёт обработчик.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Contracts;
using WorkTime.Api.Contracts.Mapping;
using WorkTime.Api.Contracts.Validators;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Services;
using WorkTime.Domain.Exceptions;

namespace WorkTime.Api.Controllers;

/// <summary>Рабочие дни: открытие и закрытие смены, текущая открытая смена, аварийное авто-завершение и состояние кнопки «Начать работу». Все аутентифицированные роли (BR19, BR3), владение днём проверяет сервис (BR21 — 409).</summary>
/// <returns></returns>
[ApiController]
[Route("api/work-days")]
[Authorize]
public class WorkDaysController : Microsoft.AspNetCore.Mvc.ControllerBase
{
    private readonly WorkTimeService _workTimeService;

    private readonly ActorContext _actor;

    private readonly AbsenceService _absenceService;

    private readonly RequestContextProvider _requestContext;

    /// <summary>Контроллер рабочих дней: сервис смен, сервис отсутствий и контекст запроса.</summary>
    /// <param name="workTimeService">Сервис рабочего времени.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: его id и роль используются проверками.</param>
    /// <param name="absenceService">Сервис статусов отсутствия для проверки права открывать смену.</param>
    /// <param name="requestContext">Контекст текущего запроса с ролью и субъектом.</param>
    /// <returns></returns>
    public WorkDaysController(
        WorkTimeService workTimeService,
        ActorContext actor,
        AbsenceService absenceService,
        RequestContextProvider requestContext)
    {
        _workTimeService = workTimeService;
        _actor = actor;
        _absenceService = absenceService;
        _requestContext = requestContext;
    }

    /// <summary>Открывает рабочий день. 200 с WorkDayWire, 400 на нечитаемые дату или время, 404 на неизвестного субъекта токена, 409 на BR1 (день уже открыт) и BR27 (день помечен отсутствием).</summary>
    /// <param name="payload">Проводный запрос начала рабочего дня.</param>
    /// <returns>200 с WorkDayWire открытого дня; ошибки — 400, 404 или 409.</returns>
    [HttpPost("start")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WorkDayWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> StartWorkDay(StartWorkDayRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var employeeId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        // Разрыв идентичности этапа 2: сервис не резолвит пользователя, поэтому неизвестный
        // субъект иначе создал бы день «для никого».

        var date = RequestParsers.ParseDateText(payload.Date, "date");
        var startTime = RequestParsers.ParseTimeOfDayText(payload.StartTime, "startTime");

        var workDay = await _workTimeService.StartWorkDayAsync(employeeId, date, startTime, cancellationToken, actor: _actor);
        return Ok(WireConversion.FromWorkDay(workDay));
    }

    /// <summary>Закрывает рабочий день; открытый перерыв закрывается автоматически вместе с днём (BR7 делает сервис). 200 с WorkDayWire, 400 на нечитаемое время, 404 на отсутствующий день, 409 на BR2 (день не открыт) и BR21 (чужой день).</summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <param name="payload">Проводный запрос завершения рабочего дня.</param>
    /// <returns>200 с WorkDayWire закрытого дня; ошибки — 400, 404 или 409.</returns>
    [HttpPost("{workDayId}/finish")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WorkDayWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> FinishWorkDay(Guid workDayId, FinishWorkDayRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var employeeId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        var endTime = RequestParsers.ParseTimeOfDayText(payload.EndTime, "endTime");

        var workDay = await _workTimeService.FinishWorkDayAsync(employeeId, workDayId, endTime, cancellationToken, actor: _actor);
        return Ok(WireConversion.FromWorkDay(workDay));
    }

    /// <summary>Текущая открытая смена сотрудника. Открытой смены нет — 200 с телом null, а не 204: контракт различает «нечего показать» и «ошибка произошла». 400 на нечитаемого субъекта.</summary>
    /// <param name="date">Дата в виде «YYYY-MM-DD»; без параметра — текущий открытый день.</param>
    /// <returns>200 с WorkDayWire открытой смены либо тело «null», когда открытой смены нет.</returns>
    [HttpGet("current")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WorkDayWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetCurrentWorkDay([FromQuery] DateTime? date)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var employeeId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        var openDay = date.HasValue
            ? await _workTimeService.GetOpenWorkDayOnDateAsync(employeeId, date.Value, cancellationToken)
            : await _workTimeService.GetOpenWorkDayAsync(employeeId, cancellationToken);

        if (openDay != null)
        {
            return Ok(WireConversion.FromWorkDay(openDay));
        }

        // null в MVC даёт 204 No Content, а §2 требует 200: открытой смены нет -> 200 с телом
        // «null» (application/json), как в ReportsController.
        return new ContentResult
        {
            ContentType = "application/json",
            StatusCode = StatusCodes.Status200OK,
            Content = "null",
        };
    }

    /// <summary>История рабочих дней аутентифицированного сотрудника за диапазон дат.</summary>
    /// <param name="from">Начальная дата диапазона в виде «YYYY-MM-DD».</param>
    /// <param name="to">Конечная дата диапазона в виде «YYYY-MM-DD»; диапазон не длиннее 366 дней.</param>
    /// <returns>200 с массивом WorkDayWire, отсортированным по убыванию даты.</returns>
    /// <exception cref="System.ArgumentException">Границы интервала дат некорректны.</exception>
    [HttpGet("history")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WorkDayWire[]))]
    public async Task<IActionResult> GetHistory([FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        if (to.Date < from.Date || (to.Date - from.Date).TotalDays > 366)
            throw new ArgumentException("Диапазон дат должен быть от 0 до 366 дней.");
        var employeeId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());
        var days = await _workTimeService.GetHistoryAsync(employeeId, from, to, _requestContext.GetStopSignal());
        return Ok(days.OrderByDescending(d => d.Date).Select(WireConversion.FromWorkDay).ToArray());
    }

    /// <summary>Аварийное авто-завершение смены на 23:59:59 (BR3): запись в журнал событий делает сервис. 200 с WorkDayWire, 404 на отсутствующий день, 409 на BR2 (день не открыт).</summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <returns>200 с WorkDayWire смены, закрытой на 23:59:59; 404 на неизвестный день.</returns>
    [HttpPost("{workDayId}/auto-finish")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WorkDayWire))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AutoFinishWorkDay(Guid workDayId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var employeeId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        var workDay = await _workTimeService.AutoFinishWorkDayAsync(employeeId, workDayId, cancellationToken, actor: _actor);
        return Ok(WireConversion.FromWorkDay(workDay));
    }

    /// <summary>Состояние кнопки «Начать работу»: BR27 приходит как false, тот же факт при открытии дня выбрасывает 409. 200 с CanStartWorkDayWire, 400 на нечитаемую дату, 409 на BR21 (вопрос про чужого сотрудника).</summary>
    /// <param name="employeeId">Идентификатор сотрудника.</param>
    /// <param name="date">Дата в виде «YYYY-MM-DD»; без параметра — текущий день.</param>
    /// <returns>200 с CanStartWorkDayWire: можно ли открывать смену и почему нет.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Начало смены для этого дня запрещено бизнес-правилом (BR21/BR27).</exception>
    [HttpGet("{employeeId}/can-start")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(CanStartWorkDayWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GetStartEligibility(Guid employeeId, [FromQuery] string? date)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var callerId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        if (employeeId != callerId)
        {
            throw new BusinessRuleException("BR21", "Сотрудник может проверять только свой рабочий день.");
        }

        var day = RequestParsers.ParseDateText(date, "date");
        var canStart = await _absenceService.CanStartWorkDayAsync(employeeId, day, cancellationToken);

        return Ok(new CanStartWorkDayWire { CanStart = canStart });
    }
}

