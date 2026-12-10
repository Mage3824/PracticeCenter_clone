// xUnit-тесты BreakService (src/WorkTime.Application/Services/BreakService.cs): правила BR8, BR9, BR10 и BR6.
// Ключевая связка: InMemoryBreakRepository(workDays) через GetUnfinishedForEmployeeAsync разворачивает Break.WorkDayId в владельца дня — это делает BR10 достижимым.

using WorkTime.Application.Common;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class BreakServiceTests
{
    [Fact]
    public async Task FinishBreak_ShorterThanFiveMinutesSetsCountedInReportsToFalse()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();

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
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var service = new BreakService(breaks, workDays, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);
        var workBreak = await service.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(12), ct);

        // Действие: BR8 — трёхминутный перерыв не должен бросать.
        var result = await service.FinishBreakAsync(workBreak.Id, TimeSpan.FromHours(12) + TimeSpan.FromMinutes(3), employeeId, ct);

        // Проверка
        Assert.False(result.CountedInReports);
        Assert.Equal(TimeSpan.FromMinutes(3), result.Duration);

        var storedDay = await workDays.GetByIdAsync(workDay.Id, ct);
        Assert.NotNull(storedDay);
        Assert.False(storedDay.IsBreakLimitExceeded);
    }

    [Fact]
    public async Task FinishBreak_LongerThanFourHoursSetsBreakLimitExceededOnWorkDay()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();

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
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var service = new BreakService(breaks, workDays, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(8), ct);
        var workBreak = await service.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(9), ct);

        // Действие: BR9 — пятичасовой перерыв превышает лимит 4 часа. Система его не отвергает.
        var result = await service.FinishBreakAsync(workBreak.Id, TimeSpan.FromHours(14), employeeId, ct);

        // Проверка
        Assert.Equal(TimeSpan.FromHours(5), result.Duration);
        Assert.True(result.CountedInReports);

        var storedDay = await workDays.GetByIdAsync(workDay.Id, ct);
        Assert.NotNull(storedDay);
        Assert.True(storedDay.IsBreakLimitExceeded);
    }

    [Fact]
    public async Task StartBreak_WhenFourHourCapAlreadyTakenSetsBreakLimitExceeded()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();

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
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var service = new BreakService(breaks, workDays, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // День уже содержит ровно 4 часа засчитанных перерывов (09:00 - 13:00).
        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(8), ct);
        var firstBreak = await service.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(9), ct);
        await service.FinishBreakAsync(firstBreak.Id, TimeSpan.FromHours(13), employeeId, ct);

        // Действие: BR9 на старте — открыть ещё один перерыв сверх лимита не является ошибкой.
        var secondBreak = await service.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(14), ct);

        // Проверка
        var storedDay = await workDays.GetByIdAsync(workDay.Id, ct);
        Assert.NotNull(storedDay);
        Assert.True(storedDay.IsBreakLimitExceeded);
        Assert.True(secondBreak.CountedInReports);
        Assert.Equal(workDay.Id, secondBreak.WorkDayId);
    }

    [Fact]
    public async Task StartBreak_AnotherBreakStillOpenThrowsBusinessRuleException()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();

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
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var service = new BreakService(breaks, workDays, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);

        // У сотрудника уже есть один открытый (незавершённый) перерыв.
        await service.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(12), ct);

        // Действие и проверка: BR10 — второй перерыв, пока первый ещё открыт.
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(14), ct));

        Assert.Equal("BR10", ex.Code);
    }
}
