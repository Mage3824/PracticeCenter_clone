// Отделы: создание, изменение и удаление (BR19 — настройка у администратора; BR23.1 — закрытие
// периода по отделу, поэтому дерево отделов читается руководителем).
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkTime.Api.Configuration;
using WorkTime.Api.Contracts;
using WorkTime.Api.Contracts.Mapping;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Services;

namespace WorkTime.Api.Controllers;

/// <summary>Дерево подразделений: чтение — руководителю и администратору, изменение — администратору (BR19, BR23.1).</summary>
[ApiController]
[Route("api/departments")]
public class DepartmentsController : ControllerBase
{
    private readonly DepartmentService _departmentService;

    private readonly ActorContext _actor;

    private readonly RequestContextProvider _requestContext;

    /// <summary>Контроллер подразделений: сервис дерева и контекст запроса.</summary>
    /// <param name="departmentService">Сервис дерева подразделений.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: его идентификатор и роль используются проверками.</param>
    /// <param name="requestContext">Контекст текущего запроса с ролью и субъектом.</param>
    /// <returns></returns>
    public DepartmentsController(
        DepartmentService departmentService,
        ActorContext actor,
        RequestContextProvider requestContext)
    {
        _departmentService = departmentService;
        _actor = actor;
        _requestContext = requestContext;
    }

    /// <summary>Список подразделений: администратор — вся структура, руководитель — своё подразделение и его дети (аудит 3.3). 200 со списком DepartmentWire, пустой список когда подразделений нет.</summary>
    /// <returns>200 со списком DepartmentWire в области видимости вызывающего; пустой список, когда подразделений нет.</returns>
    [HttpGet("")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(DepartmentWire[]))]
    public async Task<IActionResult> ListDepartments()
    {
        var cancellationToken = _requestContext.GetStopSignal();


        // Аудит 3.3: раньше руководитель видел всю структуру подразделений.
        return Ok(ManagementWireConversion.FromDepartments(
            await _departmentService.ListVisibleForCallerAsync(_actor, cancellationToken)));
    }

    /// <summary>Подразделение по идентификатору. 200 с DepartmentWire, 404 когда идентификатор неизвестен, 403 когда подразделение вне области видимости вызывающего (аудит 3.3).</summary>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <returns>200 с DepartmentWire подразделения; 403 для подразделения вне области видимости вызывающего; 404 при неизвестном идентификаторе.</returns>
    [HttpGet("{departmentId}")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(DepartmentWire))]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDepartment(Guid departmentId)
    {
        var cancellationToken = _requestContext.GetStopSignal();


        // Аудит 3.3: чужой departmentId читал название и родителя чужого отдела.
        if (!await _departmentService.CanReadDepartmentAsync(_actor, departmentId, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Руководитель читает только своё подразделение и его дочерние узлы."));
        }

        return Ok(ManagementWireConversion.FromDepartment(
            await _departmentService.GetAsync(departmentId, cancellationToken)));
    }

    /// <summary>Дочерние узлы подразделения — только внутри области видимости вызывающего (аудит 3.3). 200 со списком DepartmentWire, 404 когда родитель неизвестен, 403 когда родитель чужой.</summary>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <returns>200 со списком дочерних DepartmentWire; 403 для подразделения вне области видимости вызывающего; 404 при неизвестном идентификаторе.</returns>
    [HttpGet("{departmentId}/children")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(DepartmentWire[]))]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListChildren(Guid departmentId)
    {
        var cancellationToken = _requestContext.GetStopSignal();


        // Аудит 3.3: дети чужого отдела выдавали структуру чужого подразделения.
        if (!await _departmentService.CanReadDepartmentAsync(_actor, departmentId, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Руководитель читает только своё подразделение и его дочерние узлы."));
        }

        return Ok(ManagementWireConversion.FromDepartments(
            await _departmentService.ListChildrenAsync(departmentId, cancellationToken)));
    }

    /// <summary>Создаёт подразделение — администратор. 200 с DepartmentWire, 400 на пустое имя или нечитаемый parentId, 404 на неизвестный родитель.</summary>
    /// <param name="payload">Проводный запрос создания подразделения.</param>
    /// <returns>200 с DepartmentWire созданного подразделения; 400 на пустое имя или непригодного родителя.</returns>
    [HttpPost("")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(DepartmentWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateDepartment(CreateDepartmentRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var department = await _departmentService.CreateAsync(
            new CreateDepartmentDraft { Name = payload.Name, ParentId = payload.ParentId },
            actorId,
            cancellationToken);

        return Ok(ManagementWireConversion.FromDepartment(department));
    }

    /// <summary>Меняет имя или родителя подразделения — администратор. 200 с DepartmentWire, 400 на нечитаемые поля, 404 на неизвестный идентификатор или новый родитель.</summary>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <param name="payload">Проводный запрос изменения подразделения.</param>
    /// <returns>200 с DepartmentWire изменённого подразделения; 400 на пустое имя или цикл в дереве, 404 при неизвестном идентификаторе.</returns>
    [HttpPut("{departmentId}")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(DepartmentWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateDepartment(Guid departmentId, UpdateDepartmentRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        var department = await _departmentService.UpdateAsync(
            departmentId,
            new UpdateDepartmentDraft { Name = payload.Name, ParentId = payload.ParentId },
            actorId,
            cancellationToken);

        return Ok(ManagementWireConversion.FromDepartment(department));
    }

    /// <summary>Удаляет подразделение — администратор. 204 без тела, 404 на неизвестный идентификатор, 409 когда у подразделения есть дети или учётные записи.</summary>
    /// <param name="departmentId">Идентификатор подразделения.</param>
    /// <returns>204 без тела; 404 при неизвестном идентификаторе.</returns>
    [HttpDelete("{departmentId}")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteDepartment(Guid departmentId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = RequestIdentity.RequireSubjectUserId(_requestContext.RequireContext());

        await _departmentService.DeleteAsync(departmentId, actorId, cancellationToken);
        return NoContent();
    }
}

