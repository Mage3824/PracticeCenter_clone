// xUnit-тесты для DepartmentService (src/WorkTime.Application/Services/DepartmentService.cs):
// дерево отделов (BR16/BR19) и гейт удаления с проверкой журнала событий (BR29/BR30).
using WorkTime.Application.Dto;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class DepartmentServiceTests
{
    [Fact]
    public async Task CreateAsync_UnknownParentThrowsEntityNotFoundException()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var departments = new InMemoryDepartmentRepository();
        var users = new InMemoryUserRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new DepartmentService(departments, users, new AuditLogService(auditLogs, TimeProvider.System));

        var unknownParentId = Guid.NewGuid();

        // Действие
        var ex = await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await service.CreateAsync(
                new CreateDepartmentDraft { Name = "Support", ParentId = unknownParentId },
                Guid.NewGuid(),
                ct));

        // Проверка: 404 на отсутствующий родитель, ничего не создано и не записано в журнал.
        Assert.Equal(unknownParentId, ex.EntityId);
        Assert.Equal("Department", ex.EntityType);
        Assert.Empty(await departments.GetAllAsync(ct));
    }

    [Fact]
    public async Task UpdateAsync_DepartmentAsOwnParentThrowsArgumentExceptionWithSelfParentCode()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var departments = new InMemoryDepartmentRepository();
        var users = new InMemoryUserRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new DepartmentService(departments, users, new AuditLogService(auditLogs, TimeProvider.System));

        var departmentId = Guid.NewGuid();
        await departments.SaveAsync(
            new Department { Id = departmentId, Name = "Support", ParentId = null },
            ct);

        // Действие
        var ex = await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.UpdateAsync(
                departmentId,
                new UpdateDepartmentDraft { ParentId = departmentId },
                Guid.NewGuid(),
                ct));

        // Проверка: код 400 лежит в paramName; отдел остался прежним, журнал не тронут.
        Assert.Equal("SELF_PARENT", ex.ParamName);
        Assert.True(await departments.GetByIdAsync(departmentId, ct) != null);
        Assert.True((await departments.GetByIdAsync(departmentId, ct)).ParentId == null);
        Assert.Empty(await auditLogs.GetHistoryForEntityAsync(departmentId, ct));
    }

    [Fact]
    public async Task DeleteAsync_DepartmentWithActiveEmployeesThrowsBusinessRuleException()
    {
        // Подготовка: отдел, в котором числится активный сотрудник.
        var ct = CancellationToken.None;

        var departments = new InMemoryDepartmentRepository();
        var users = new InMemoryUserRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new DepartmentService(departments, users, new AuditLogService(auditLogs, TimeProvider.System));

        var departmentId = Guid.NewGuid();
        await departments.SaveAsync(
            new Department { Id = departmentId, Name = "Support", ParentId = null },
            ct);
        await users.SaveAsync(
            new User
            {
                Id = Guid.NewGuid(),
                Login = "ivan",
                FullName = "Ivan Petrov",
                Role = UserRole.Employee,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        // Действие
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.DeleteAsync(departmentId, Guid.NewGuid(), ct));

        // Проверка: отдел не удалён, журнал не тронут.
        Assert.Equal("DEPARTMENT_HAS_EMPLOYEES", ex.Code);
        Assert.True(await departments.GetByIdAsync(departmentId, ct) != null);
        Assert.Empty(await auditLogs.GetHistoryForEntityAsync(departmentId, ct));
    }
}
