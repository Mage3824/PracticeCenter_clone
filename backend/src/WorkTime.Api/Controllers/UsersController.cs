// Пользователи: создание, чтение, изменение и удаление, деактивация (BR24), разблокировка (BR35); логика и журнал — в UserService.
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

/// <summary>Учётные записи сотрудников: чтение — руководителю и администратору, изменение — администратору (BR19, BR24, BR34, BR35).</summary>
[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    private readonly UserService _userService;

    private readonly ActorContext _actor;

    private readonly RequestContextProvider _requestContext;

    /// <summary>Контроллер учётных записей: сервис сотрудников, разрешённый вызывающий запроса и контекст запроса.</summary>
    /// <param name="userService">Сервис учётных записей.</param>
    /// <param name="actor">Разрешённый вызывающий текущего запроса: его идентификатор и роль используются проверками.</param>
    /// <param name="requestContext">Контекст текущего запроса с сигналом остановки.</param>
    /// <returns></returns>
    public UsersController(UserService userService, ActorContext actor, RequestContextProvider requestContext)
    {
        _userService = userService;
        _actor = actor;
        _requestContext = requestContext;
    }

    /// <summary>Список сотрудников по имени; includeInactive добавляет заблокированные учётные записи (BR24). Область видимости задаёт роль: администратор — вся система, руководитель — только своё подразделение (пустой список, когда подразделения нет), сотрудник — отказ (BR19). 200 со списком UserWire, пустой список когда совпадений нет, 403 для сотрудника, 404 когда субъект токена неизвестен.</summary>
    /// <param name="name">Часть имени для поиска; без параметра — все учётные записи области видимости.</param>
    /// <param name="includeInactive">Добавляет заблокированные учётные записи (BR24).</param>
    /// <returns>200 со списком UserWire по имени в области видимости вызывающего; 403 для сотрудника (BR19); 404 для неизвестного субъекта токена.</returns>
    [HttpGet("")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserWire[]))]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ListUsers([FromQuery] string? name, [FromQuery] bool includeInactive)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        // BR19: отказ сотруднику отдаётся 403 по предикату до вызова сервиса: бросок BR19
        // внутри сервиса дал бы 409 вместо 403.
        if (!await _userService.CanListUsersAsync(_actor, cancellationToken))
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        // Вызывающий разрешён промежуточным обработчиком: сервис получает его контекст и не перечитывает строку пользователя.
        var found = await _userService.ListUsersAsync(_actor, name, includeInactive, cancellationToken);
        return Ok(ManagementWireConversion.FromUsers(found));
    }

    /// <summary>Учётная запись по идентификатору. 200 с UserWire, 404 когда идентификатор неизвестен, 403 когда учётная запись вне области видимости вызывающего (аудит 3.3).</summary>
    /// <param name="userId">Идентификатор учётной записи.</param>
    /// <returns>200 с UserWire учётной записи; 403 для учётной записи вне области видимости вызывающего; 404 при неизвестном идентификаторе.</returns>
    [HttpGet("{userId}")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.ManagerOrAdmin)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserWire))]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUser(Guid userId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        // Область видимости одиночной записи та же, что у списка: отказ отдаётся 403 по предикату
        // до вызова сервиса.
        if (!await _userService.CanReadUserAsync(_actor, userId, cancellationToken))
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                ScopeForbidden.Build("Руководитель читает только учётные записи своего подразделения."));
        }

        var user = await _userService.GetKnownUserAsync(userId, cancellationToken);
        return Ok(ManagementWireConversion.FromUser(user));
    }

    /// <summary>Создаёт учётную запись — администратор (BR34: пароль приходит только в запросе и никогда не возвращается). 200 с UserWire, 400 на пустые поля или нечитаемый токен роли, 404 на неизвестное подразделение, 409 на занятый логин или нарушение BR.</summary>
    /// <param name="payload">Проводный запрос создания учётной записи с паролем.</param>
    /// <returns>200 с UserWire созданной учётной записи; пароль на провод не выходит; 400 на непригодные поля.</returns>
    [HttpPost("")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateUser(CreateUserRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        var user = await _userService.CreateUserAsync(
            new CreateUserDraft
            {
                Login = payload.Login,
                FullName = payload.FullName,
                Password = payload.Password,
                Role = payload.Role,
                DepartmentId = payload.DepartmentId,
            },
            actorId,
            cancellationToken);

        return Ok(ManagementWireConversion.FromUser(user));
    }

    /// <summary>Меняет имя, роль, подразделение и доступ учётной записи — администратор (BR24: снятие доступа без удаления записи). 200 с UserWire, 400 на нечитаемый токен роли, 404 на неизвестный идентификатор или подразделение, 409 на нарушение бизнес-правила.</summary>
    /// <param name="userId">Идентификатор учётной записи.</param>
    /// <param name="payload">Проводный запрос изменения учётной записи.</param>
    /// <returns>200 с UserWire изменённой учётной записи; 400 на непригодные поля, 404 при неизвестном идентификаторе.</returns>
    [HttpPut("{userId}")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserWire))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateUser(Guid userId, UpdateUserRequest payload)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        var user = await _userService.UpdateUserAsync(
            userId,
            new UpdateUserDraft
            {
                Role = payload.Role,
                IsActive = payload.IsActive,
                DepartmentId = payload.DepartmentId,
                FullName = payload.FullName,
            },
            actorId,
            cancellationToken);

        return Ok(ManagementWireConversion.FromUser(user));
    }

    /// <summary>Удаляет учётную запись — администратор. 200 без тела, 404 на неизвестный идентификатор, 409 когда удаление нарушает бизнес-правило.</summary>
    /// <param name="userId">Идентификатор учётной записи.</param>
    /// <returns>204 без тела; 404 при неизвестном идентификаторе.</returns>
    [HttpDelete("{userId}")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteUser(Guid userId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        await _userService.DeleteUserAsync(userId, actorId, cancellationToken);
        return NoContent();
    }

    /// <summary>Блокирует доступ учётной записи, сохраняя её саму и всю историю (BR24). 200 с UserWire, 404 на неизвестный идентификатор, 409 на нарушение бизнес-правила.</summary>
    /// <param name="userId">Идентификатор учётной записи.</param>
    /// <returns>200 с UserWire заблокированной учётной записи; 404 при неизвестном идентификаторе.</returns>
    [HttpPost("{userId}/deactivate")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserWire))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeactivateUser(Guid userId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        var user = await _userService.DeactivateUserAsync(userId, actorId, cancellationToken);
        return Ok(ManagementWireConversion.FromUser(user));
    }

    /// <summary>Досрочная разблокировка учётной записи — право администратора (BR35). 200 с UserWire, 404 на неизвестный идентификатор.</summary>
    /// <param name="userId">Идентификатор учётной записи.</param>
    /// <returns>200 с UserWire разблокированной учётной записи; 404 при неизвестном идентификаторе.</returns>
    [HttpPost("{userId}/unlock")]
    [Authorize(Policy = WorkTimeAuthorizationPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UserWire))]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlockUser(Guid userId)
    {
        var cancellationToken = _requestContext.GetStopSignal();
        var actorId = _actor.Id;

        var user = await _userService.UnlockUserAsync(userId, actorId, cancellationToken);
        return Ok(ManagementWireConversion.FromUser(user));
    }
}

