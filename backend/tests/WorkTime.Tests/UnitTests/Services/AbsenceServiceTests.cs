// xUnit-тесты AbsenceService: BR25/BR28 (статус отсутствия ставит или меняет только
// администратор или менеджер, Employee получает BusinessRuleException) и BR27 CanStartWorkDayAsync — bool без исключений.

using WorkTime.Application.Common;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class AbsenceServiceTests
{
    [Fact]
    public async Task SetAbsence_EmployeeAsActorThrowsBusinessRuleException()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var absences = new InMemoryAbsenceRepository(periodClosures);

        var departmentId = Guid.NewGuid();

        var managerId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = managerId,
                Login = "manager",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Maria Manager",
                Role = UserRole.Manager,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        var employeeId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = employeeId,
                Login = "ivan",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Ivan Petrov",
                Role = UserRole.Employee,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure { Id = closureId, DepartmentId = departmentId, Year = 2024, Month = 3, IsClosed = false },
            ct);

        var service = new AbsenceService(users, absences, periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), users));

        // Действие и проверка: BR25/BR28 — сотрудник пытается поставить статус коллеге.
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.UpsertAbsenceAsync(new ActorContext { Id = employeeId, Role = UserRole.Employee, DepartmentId = departmentId }, managerId, new DateTime(2024, 3, 10), AbsenceReason.DayOff, ct));

        Assert.Equal("BR25", ex.Code);
    }

    [Fact]
    public async Task SetAbsence_ManagerSetsStatusForEmployee()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var absences = new InMemoryAbsenceRepository(periodClosures);

        var departmentId = Guid.NewGuid();

        var managerId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = managerId,
                Login = "manager",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Maria Manager",
                Role = UserRole.Manager,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        var employeeId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = employeeId,
                Login = "ivan",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Ivan Petrov",
                Role = UserRole.Employee,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure { Id = closureId, DepartmentId = departmentId, Year = 2024, Month = 3, IsClosed = false },
            ct);

        var service = new AbsenceService(users, absences, periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), users));

        // Действие: BR25 — менеджер может поставить статус отсутствия с причиной.
        var absence = await service.UpsertAbsenceAsync(new ActorContext { Id = managerId, Role = UserRole.Manager, DepartmentId = departmentId }, employeeId, new DateTime(2024, 3, 10), AbsenceReason.Sick, ct);

        // Проверка: статус принадлежит сотруднику, датирован календарным днём и
        // помнит автора (BR30 — он нужен для подсказки в проверке BR27).
        Assert.Equal(employeeId, absence.UserId);
        Assert.Equal(new DateTime(2024, 3, 10), absence.Date);
        Assert.Equal(AbsenceReason.Sick, absence.Reason);
        Assert.True(absence.CreatedByUserId == managerId);

        var readBack = await absences.GetByIdAsync(absence.Id, ct);
        Assert.NotNull(readBack);
        Assert.Equal(absence.Id, readBack.Id);
    }

    [Fact]
    public async Task SetAbsence_AdministratorSetsStatusForEmployee()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var absences = new InMemoryAbsenceRepository(periodClosures);

        var departmentId = Guid.NewGuid();

        var adminId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = adminId,
                Login = "admin",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Ada Administrator",
                Role = UserRole.Admin,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        var employeeId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = employeeId,
                Login = "ivan",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Ivan Petrov",
                Role = UserRole.Employee,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        var service = new AbsenceService(users, absences, periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), users));

        // Действие: BR25 — администратор тоже может поставить статус.
        var absence = await service.UpsertAbsenceAsync(new ActorContext { Id = adminId, Role = UserRole.Admin, DepartmentId = departmentId }, employeeId, new DateTime(2024, 3, 11), AbsenceReason.Leave, ct);

        // Проверка
        Assert.Equal(employeeId, absence.UserId);
        Assert.Equal(AbsenceReason.Leave, absence.Reason);
        Assert.True(absence.CreatedByUserId == adminId);
    }

    [Fact]
    public async Task CanStartWorkDay_FalseWhenAbsenceIsSetForTheDate()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var absences = new InMemoryAbsenceRepository(periodClosures);

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = employeeId,
                Login = "ivan",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Ivan Petrov",
                Role = UserRole.Employee,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        var managerId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = managerId,
                Login = "manager",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Maria Manager",
                Role = UserRole.Manager,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);

        // Проверка CanStartWorkDayAsync читает отсутствие через активное закрытие отдела,
        // поэтому календарный месяц периода должен присутствовать.
        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure { Id = closureId, DepartmentId = departmentId, Year = 2024, Month = 3, IsClosed = false },
            ct);

        var service = new AbsenceService(users, absences, periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), users));
        await service.UpsertAbsenceAsync(new ActorContext { Id = managerId, Role = UserRole.Manager, DepartmentId = departmentId }, employeeId, new DateTime(2024, 3, 10), AbsenceReason.DayOff, ct);

        // Действие и проверка: BR27 — заблокирован на день отсутствия, разрешён на чистый день.
        var blocked = await service.CanStartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), ct);
        var allowed = await service.CanStartWorkDayAsync(employeeId, new DateTime(2024, 3, 15), ct);

        Assert.False(blocked);
        Assert.True(allowed);
    }

    [Fact]
    public async Task AbsenceRead_ManagerWithoutDepartment_ForeignEmployeeWithoutDepartment_Returns403()
    {
        // Аудит 3.3: IsInManagerScope ложна без отдела у любой стороны — менеджер никого не
        // читает и не пишет (API отдаёт HTTP 403); EF Core не хранит такие аккаунты, тест на InMemory-фикстурах.
        var ct = CancellationToken.None;
        var users = new InMemoryUserRepository();
        var closures = new InMemoryPeriodClosureRepository();
        var service = new AbsenceService(users, new InMemoryAbsenceRepository(closures), closures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), new PeriodClosureService(closures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), users));

        var managerId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await users.SaveAsync(
            new User
            {
                Id = managerId,
                Login = "nodept.manager",
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Manager Without Department",
                Role = UserRole.Manager,
                DepartmentId = Guid.Empty,
                IsActive = true,
            },
            ct);

        await users.SaveAsync(
            new User
            {
                Id = employeeId,
                Login = "nodept.employee",
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Employee Without Department",
                Role = UserRole.Employee,
                DepartmentId = Guid.Empty,
                IsActive = true,
            },
            ct);

        var manager = await users.GetByIdAsync(managerId, ct);
        Assert.NotNull(manager);

        Assert.False(await service.CanReadEmployeeAsync(ActorContext.FromUser(manager!), employeeId, ct));
        Assert.Null(await service.ResolveWritableTargetAsync(ActorContext.FromUser(manager!), employeeId, ct));
    }
}
