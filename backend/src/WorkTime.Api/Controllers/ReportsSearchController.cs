
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Services;
using WorkTime.Domain.Enums;

namespace WorkTime.Api.Controllers;

/// <summary>
/// Поиск по текстам отчётов в видимой зоне запросившего.
/// </summary>
/// <returns></returns>
[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsSearchController : ControllerBase
{
    private readonly ReportSearchService _searchService;
    private readonly UserService _userService;
    private readonly ActorContext _actor;
    private readonly RequestContextProvider _requestContext;

    /// <summary>
    /// Контроллер поиска по отчётам.
    /// </summary>
    /// <param name="searchService">Сервис поиска по текстам отчётов.</param>
    /// <param name="userService">Сервис учётных записей для предиката области видимости сотрудника.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: его id, роль и подразделение используются проверками.</param>
    /// <param name="requestContext">Контекст текущего запроса с токеном остановки.</param>
    /// <returns></returns>
    public ReportsSearchController(
        ReportSearchService searchService,
        UserService userService,
        ActorContext actor,
        RequestContextProvider requestContext)
    {
        _searchService = searchService;
        _userService = userService;
        _actor = actor;
        _requestContext = requestContext;
    }

    /// <summary>
    /// Поиск отчётов по тексту в диапазоне дат в видимой зоне запросившего.
    /// </summary>
    /// <param name="text">Текст для поиска по текстам отчётов; без параметра — фильтр только по атрибутам.</param>
    /// <param name="employeeId">Идентификатор сотрудника — фильтр по учётной записи.</param>
    /// <param name="departmentId">Идентификатор подразделения — фильтр по подразделению сотрудника.</param>
    /// <param name="from">Начальная дата диапазона в виде «YYYY-MM-DD».</param>
    /// <param name="to">Конечная дата диапазона в виде «YYYY-MM-DD».</param>
    /// <returns>200 с массивом найденных строк отчётов в видимой зоне вызывающего; 400 на непригодный диапазон дат; 403 на чужое подразделение или чужого сотрудника для руководителя.</returns>
    [HttpGet("search")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<ReportSearchItem>))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Search(
        [FromQuery] string? text,
        [FromQuery] Guid? employeeId,
        [FromQuery] Guid? departmentId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    {
        var cancellationToken =
            _requestContext.GetStopSignal();

        var caller = _actor;

        // Окно поиска задаёт подразделение вызывающего: чужие departmentId и employeeId отвергаются
        // 403 до обращения к сервису (как в AttendanceController).
        if (caller.Role == UserRole.Manager)
        {
            if (departmentId.HasValue && departmentId.Value != caller.DepartmentId)
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    ScopeForbidden.Build("Руководитель ищет отчёты только в своём подразделении."));
            }

            if (employeeId.HasValue
                && !await _userService.CanReadUserAsync(_actor, employeeId.Value, cancellationToken))
            {
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    ScopeForbidden.Build("Руководитель читает отчёты только сотрудников своего подразделения."));
            }

            departmentId = caller.DepartmentId;
        }

        if (from.HasValue && to.HasValue &&
            from.Value.Date > to.Value.Date)
        {
            return BadRequest(new
            {
                code = "INVALID_DATE_RANGE",
                message = "Начальная дата больше конечной."
            });
        }

        var result = await _searchService.SearchAsync(
            caller,
            text,
            employeeId,
            departmentId,
            from,
            to,
            cancellationToken);

        return Ok(result);
    }
}
