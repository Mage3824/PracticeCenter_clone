// Читающий и правящий — всегда субъект токена (id в тело не попадает). Владение BR21 и окна правки
// BR14/BR12 обеспечивает ReportService (409); «отчёта нет» — тело null, а не 404 (контракт §2).
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Contracts;
using WorkTime.Api.Contracts.Mapping;
using WorkTime.Api.Contracts.Services;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Services;
using WorkTime.Domain.Enums;

namespace WorkTime.Api.Controllers;

/// <summary>Отчёты: дневный свод закрытого дня, месячная сводка по периоду или подразделению, текст отчёта, комментарии руководителя и экспорт (BR12, BR13, BR14, BR15, BR16, BR17).</summary>
[ApiController]
[Route("api/reports")]
[Authorize]
public class ReportsController : Microsoft.AspNetCore.Mvc.ControllerBase
{
    private readonly ReportService _reportService;

    private readonly ActorContext _actor;

    private readonly RequestContextProvider _requestContext;

    /// <summary>Контроллер отчётов: сервис отчётов, разрешённый вызывающий и контекст запроса.</summary>
    /// <param name="reportService">Сервис отчётов.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: его id, роль и подразделение используются проверками.</param>
    /// <param name="requestContext">Контекст текущего запроса с ролью и субъектом.</param>
    /// <returns></returns>
    public ReportsController(
        ReportService reportService,
        ActorContext actor,
        RequestContextProvider requestContext)
    {
        _reportService = reportService;
        _actor = actor;
        _requestContext = requestContext;
    }

    /// <summary>Дневный свод рабочего дня. Незавершённый день или отсутствующий отчёт — 200 с телом null (BR15), а не пустое тело; 400 на нечитаемый id, 404 на отсутствующий день, 403 на день чужого подразделения для руководителя, 409 на BR12 (окно редактирования закрыто).</summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <returns>200 с DailyReportWire дня; 200 с телом null для незавершённого дня или отсутствующего свода (BR15); 403 для дня вне области видимости руководителя; 404 для отсутствующего дня.</returns>
    [HttpGet("daily/{workDayId}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(DailyReportWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> GetDailyReport(Guid workDayId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var currentUserId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var caller = _actor;

        // Отказ руководителю отдаётся 403 до вызова сервиса; для сотрудника BR21 остаётся 409 в конверте промежуточного слоя.
        if (caller.Role == UserRole.Manager
            && !await _reportService.CanReadWorkDayAsync(_actor, workDayId, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Руководитель читает дневный свод только сотрудников своего подразделения."));
        }

        // Вызывающий уже прочитан выше из проверенного токена — сервис не перечитывает его (BR21 берёт роль той же записи).
        var report = await _reportService.GetDailyReportAsync(currentUserId, workDayId, cancellationToken, current: _actor);

        if (report == null)
        {
            return new ContentResult
            {
                ContentType = "application/json",
                StatusCode = StatusCodes.Status200OK,
                Content = "null",
            };
        }

        return Ok(WireConversion.FromDailyReport(report));
    }

    /// <summary>Месячная сводка: окно берётся из закрытого расчётного периода или из подразделения, никогда из списка id. Ничего не выбрасывается — BR15, BR16, BR26, BR5 и BR4/BR11 формируют payload; пустой список, когда окно не разрешается. Доступ руководителю и администратору (BR19).</summary>
    /// <param name="periodClosureId">Идентификатор расчётного периода.</param>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <returns>200 с массивом MonthlyReportWire за окно периода в области видимости вызывающего; пустой массив, когда сводок нет; 403 на чужое подразделение или чужое закрытие периода.</returns>
    [HttpGet("monthly")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(MonthlyReportWire[]))]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetMonthlyReports(Guid? periodClosureId, Guid? departmentId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var currentUserId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var caller = _actor;

        var closureId = periodClosureId ?? Guid.Empty;
        var idOfDepartment = departmentId ?? Guid.Empty;

        // Окно задаёт вызывающий, а не клиент: руководителю departmentId подменяется его отделом (как в AttendanceController).
        if (!await _reportService.CanReadMonthlyWindowAsync(_actor, closureId, idOfDepartment, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Руководитель читает месячную сводку только своего подразделения."));
        }

        if (caller.Role == UserRole.Manager)
        {
            idOfDepartment = caller.DepartmentId;
        }

        var reports = await _reportService.GetMonthlyReportAsync(closureId, idOfDepartment, cancellationToken);
        return Ok(WireConversion.FromMonthlyReports(reports));
    }

    /// <summary>Создаёт или обновляет текстовый отчёт закрытого дня (BR14 один отчёт на день, BR12 окно редактирования: после окончания дня правит только администратор). 200 с ReportWire, 400 на отсутствие поля text, 404 на отсутствующий день или редактора, 409 на BR21 и BR22 (владение), BR14 и BR12.</summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <param name="payload">Проводный запрос текста отчёта.</param>
    /// <returns>200 с ReportWire сохранённого отчёта; 400 на непригодный день; ошибки домена — конверт промежуточного слоя.</returns>
    [HttpPost("{workDayId}")]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(ReportWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateOrUpdateReport(Guid workDayId, CreateReportRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var editorId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var editor = _actor;

        // Текст отчёта вправе быть пустым (сотрудник очищает черновик), поэтому проверяется
        // только наличие поля. Редактор уже прочитан из токена — сервис не перечитывает его (BR21 и BR12 берут роль той же записи).
        var report = await _reportService.CreateOrUpdateReportAsync(editorId, workDayId, payload.Text!, cancellationToken, editor: _actor);
        return Ok(WireConversion.FromReport(report));
    }

    /// <summary>Комментарий руководителя к отчёту, видимый руководителю и администратору (BR13). 200 с CommentWire, 400 на пустой reportId или text, 404 на отсутствующий отчёт или автор.</summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <param name="payload">Проводный запрос комментария к отчёту.</param>
    /// <returns>200 с CommentWire добавленного комментария; 400 на пустой текст; ошибки домена — конверт промежуточного слоя.</returns>
    /// <exception cref="System.ArgumentException">Текст комментария пуст.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день или автор комментария не найдены.</exception>
    [HttpPost("{workDayId}/comments")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(CommentWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddComment(Guid workDayId, CreateCommentRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var managerId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());


        var reportId = payload.ReportId ?? throw new ArgumentException(
            "Поле «reportId» обязательно.",
            paramName: "REPORT_ID_REQUIRED");

        // Существование отчёта, сверка report.WorkDayId и сборка сущности Comment делает
        // ReportService (BR13): тот же порядок проверок, те же коды в paramName.
        var comment = await _reportService.AddCommentAsync(reportId, workDayId, managerId, payload.Text, cancellationToken, manager: _actor);
        return Ok(ManagementWireConversion.FromComment(comment));
    }

    /// <summary>Комментарии отчёта дня (BR13). 200 со списком CommentWire, пустой список когда комментариев нет. Доступ руководителю и администратору; руководитель читает комментарии только своего подразделения (аудит 3.3).</summary>
    /// <param name="workDayId">Идентификатор рабочего дня.</param>
    /// <returns>200 со списком CommentWire; пустой список, когда комментариев нет; 403 для дня вне области видимости руководителя.</returns>
    [HttpGet("{workDayId}/comments")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(CommentWire[]))]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ListComments(Guid workDayId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var currentUserId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var caller = _actor;

        // Аудит 3.3: чужой workDayId выдавал комментарии руководителя к отчёту чужого сотрудника.
        if (caller.Role == UserRole.Manager
            && !await _reportService.CanReadWorkDayAsync(_actor, workDayId, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Руководитель читает комментарии только своего подразделения."));
        }

        var comments = await _reportService.ListCommentsAsync(workDayId, cancellationToken);
        return Ok(ManagementWireConversion.FromComments(comments.Values));
    }

    // Excel появляется на этапе 4, поэтому сейчас CSV.
    /// <summary>Экспорт месячной сводки в CSV: UTF-8 с маркой порядка байтов и разделителем «;», чтобы файл открывался в Excel на русской локали. Правила окна те же, что у месячной сводки, доступ руководителю и администратору (BR17). 200 с байтами файла, 403 на чужое подразделение или чужое закрытие периода.</summary>
    /// <param name="periodClosureId">Идентификатор расчётного периода.</param>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <returns>Файл CSV (UTF-8 с маркой порядка байтов, разделитель «;») как вложение; 400 на непригодное окно периода; 403 на окно чужого подразделения.</returns>
    [HttpGet("monthly/export")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(byte[]))]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportMonthlyReportCsv(Guid? periodClosureId, Guid? departmentId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var currentUserId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var caller = _actor;

        var closureId = periodClosureId ?? Guid.Empty;
        var idOfDepartment = departmentId ?? Guid.Empty;

        // Аудит 3.3: окно то же, что у GET /monthly — те же строки BR16 утекают в файл.
        // Окно руководителя подменяется его подразделением.
        if (!await _reportService.CanReadMonthlyWindowAsync(_actor, closureId, idOfDepartment, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Руководитель экспортирует месячную сводку только своего подразделения."));
        }

        if (caller.Role == UserRole.Manager)
        {
            idOfDepartment = caller.DepartmentId;
        }

        var reports = WireConversion.FromMonthlyReports(
            await _reportService.GetMonthlyReportAsync(
                closureId,
                idOfDepartment,
                cancellationToken));

        var body = MonthlyReportCsv.Build(reports);

        HttpContext.Response.ContentType = "text/csv; charset=utf-8";
        HttpContext.Response.Headers.Append("Content-Disposition", "attachment; filename=\"monthly-report.csv\"");
        await HttpContext.Response.Body.WriteAsync(body, 0, body.Length);

        return new StatusCodeResult(StatusCodes.Status200OK);
    }

    // Excel построен на этапе 4 поверх той же сводки, что отдаёт CSV.
    /// <summary>Экспорт месячной сводки в XLSX (BR17, BR18): те же параметры окна и та же проверка области видимости, что у CSV-экспорта; единицы часовых колонок и «Всего» — часы (минуты/60, округление AwayFromZero до двух знаков); колонка «Отсутствия» по BR26.</summary>
    /// <param name="periodClosureId">Идентификатор расчётного периода.</param>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <returns>200 с байтами XLSX: тип содержимого «application/vnd.openxmlformats-officedocument.spreadsheetml.sheet», заголовок Content-Disposition с именем «monthly-report.xlsx»; пустое окно — файл XLSX только с заголовками; 403 на чужое подразделение или чужое закрытие периода.</returns>
    [HttpGet("monthly/export.xlsx")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ExportMonthlyReportExcel(Guid? periodClosureId, Guid? departmentId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var currentUserId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var caller = _actor;

        var closureId = periodClosureId ?? Guid.Empty;
        var idOfDepartment = departmentId ?? Guid.Empty;

        if (!await _reportService.CanReadMonthlyWindowAsync(_actor, closureId, idOfDepartment, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Руководитель читает месячную сводку только своего подразделения."));
        }

        if (caller.Role == UserRole.Manager)
        {
            idOfDepartment = caller.DepartmentId;
        }

        var reports = await _reportService.GetMonthlyReportAsync(closureId, idOfDepartment, cancellationToken);

        return File(MonthlyReportXlsx.Build(WireConversion.FromMonthlyReports(reports)),
            MonthlyReportXlsx.ContentType,
            MonthlyReportXlsx.FileName);
    }
}

