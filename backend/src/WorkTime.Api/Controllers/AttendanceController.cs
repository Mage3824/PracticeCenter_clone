using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Services;
using WorkTime.Domain.Enums;

namespace WorkTime.Api.Controllers;

/// <summary>Сводка посещаемости для руководителя и администратора. Подразделение руководителя определяет сервер.</summary>
[ApiController]
[Route("api/attendance")]
[Authorize]
public sealed class AttendanceController : ControllerBase
{
    private readonly AttendanceSummaryService _summary;
    private readonly ActorContext _actor;
    private readonly RequestContextProvider _context;

    /// <summary>
    /// Контроллер сводки посещаемости за день.
    /// </summary>
    /// <param name="summary">Сервис сводки посещаемости.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: роль и подразделение руководителя задают область сводки.</param>
    /// <param name="context">Контекст текущего запроса с ролью и субъектом.</param>
    public AttendanceController(AttendanceSummaryService summary, ActorContext actor, RequestContextProvider context)
    {
        _summary = summary;
        _actor = actor;
        _context = context;
    }

    /// <summary>
    /// Сводка посещаемости за день для руководителя и администратора.
    /// </summary>
    /// <param name="date">Дата в виде «YYYY-MM-DD»; без параметра — текущий день по UTC.</param>
    /// <param name="departmentId">Идентификатор подразделения; для руководителя игнорируется и берётся его подразделение.</param>
    /// <returns>200 со списком строк посещаемости за день; подразделение берётся из руководителя, администратор может запросить любое.</returns>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Сотрудник, чью активность запрашивают, не найден.</exception>
    [HttpGet("summary")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(List<AttendanceRowDto>))]
    public async Task<IActionResult> GetSummary([FromQuery] DateTime? date,
        [FromQuery] Guid? departmentId)
    {
        var cancellationToken = _context.GetStopSignal();
        var caller = _actor;
        var requestedDepartment = caller.Role == UserRole.Manager
            ? caller.DepartmentId
            : departmentId ?? Guid.Empty;
        // «Сегодня» по UTC: смена пишется по UTC-дате, локальная дата теряла смену в московском времени после 21:00.
        return Ok(await _summary.GetSummaryAsync((date ?? DateTime.UtcNow).Date,
            requestedDepartment, cancellationToken));
    }
}
