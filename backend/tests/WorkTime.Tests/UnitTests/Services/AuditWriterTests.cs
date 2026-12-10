// xUnit-тесты единого модуля записи журнала (подэтап 4.1): old/new — компактный JSON-снапшот
// состояния (BR29, BR30), метка из TimeProvider и ретенция записей старше срока хранения.
using WorkTime.Application.Dto;
using WorkTime.Application.Common;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class AuditWriterTests
{
    private static readonly DateTimeOffset Now = new(2024, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static User MakeUser(Guid id, string login, UserRole role, Guid departmentId)
    {
        return new User
        {
            Id = id,
            Login = login,
            PasswordHash = "hash",
            FullName = login,
            Role = role,
            DepartmentId = departmentId,
            IsActive = true,
        };
    }

    [Fact]
    public async Task UpdateUserAsync_WritesJsonBeforeAndAfter()
    {
        var ct = CancellationToken.None;
        var users = new InMemoryUserRepository();
        var departments = new InMemoryDepartmentRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var departmentId = Guid.NewGuid();
        await departments.SaveAsync(new Department { Id = departmentId, Name = "Отдел" }, ct);

        var userId = Guid.NewGuid();
        await users.SaveAsync(MakeUser(userId, "ivan", UserRole.Employee, departmentId), ct);

        var audit = new AuditLogService(auditLogs, new FixedTimeProvider(Now));
        var service = new UserService(users, departments, audit);

        await service.UpdateUserAsync(userId, new UpdateUserDraft { Role = "Manager" }, Guid.NewGuid(), ct);

        var history = new List<AuditLog>(await audit.GetEntityHistoryAsync(userId, ct));
        Assert.Single(history);

        var entry = history[0];
        Assert.True(entry.Action == AuditAction.Update);
        Assert.Equal("User", entry.EntityType);
        Assert.Equal(Now.UtcDateTime, entry.Timestamp);
        Assert.Contains("\"role\":\"Employee\"", (entry.OldValue ?? string.Empty));
        Assert.Contains("\"role\":\"Manager\"", (entry.NewValue ?? string.Empty));
    }

    [Fact]
    public async Task FinishBreakAsync_WritesJsonBeforeAndAfter()
    {
        var ct = CancellationToken.None;
        var workDays = new InMemoryWorkDayRepository();
        var breaks = new InMemoryBreakRepository(workDays);
        var auditLogs = new InMemoryAuditLogRepository();
        var employeeId = Guid.NewGuid();

        var day = new WorkDay
        {
            Id = Guid.NewGuid(),
            UserId = employeeId,
            Date = new DateTime(2024, 3, 10),
            StartTime = TimeSpan.FromHours(9),
            EndTime = null,
            Status = WorkDayStatus.Active,
        };
        await workDays.SaveAsync(day, ct);

        // Проверка BR23.1 читает вызывающего и цель; закрытия периода в этой фикстуре нет.
        var users = new InMemoryUserRepository();
        await users.SaveAsync(MakeUser(employeeId, "ivan", UserRole.Employee, Guid.NewGuid()), ct);

        var audit = new AuditLogService(auditLogs, new FixedTimeProvider(Now));
        var service = new BreakService(breaks, workDays, audit, new PeriodClosureService(new InMemoryPeriodClosureRepository(), audit, users));

        var workBreak = await service.StartBreakAsync(employeeId, day.Id, TimeSpan.FromHours(10), ct);
        await service.FinishBreakAsync(workBreak.Id, TimeSpan.FromHours(10) + TimeSpan.FromMinutes(30), employeeId, ct);

        var history = new List<AuditLog>(await audit.GetEntityHistoryAsync(workBreak.Id, ct));
        Assert.Contains(history, e => e.Action == AuditAction.Create && e.EntityType == "Break");

        var update = history.Single(e => e.Action == AuditAction.Update);
        Assert.Equal("Break", update.EntityType);
        Assert.Contains("\"endTime\":null", (update.OldValue ?? string.Empty));
        Assert.Contains("\"duration\":null", (update.OldValue ?? string.Empty));
        Assert.Contains("\"endTime\":\"", (update.NewValue ?? string.Empty));
        Assert.Contains("\"duration\":\"", (update.NewValue ?? string.Empty));
    }

    [Fact]
    public async Task CreateOrUpdateReportAsync_UpdateWritesJsonBeforeAndAfter()
    {
        var ct = CancellationToken.None;
        var reports = new InMemoryReportRepository();
        var workDays = new InMemoryWorkDayRepository();
        var breaks = new InMemoryBreakRepository(workDays);
        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var absences = new InMemoryAbsenceRepository();
        var comments = new InMemoryCommentRepository(reports);
        var auditLogs = new InMemoryAuditLogRepository();

        var adminId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();
        await users.SaveAsync(MakeUser(adminId, "admin", UserRole.Admin, departmentId), ct);
        // Проверка BR23.1 читает цель правки — владельца дня; закрытия периода в фикстуре нет.
        await users.SaveAsync(MakeUser(employeeId, "ivan", UserRole.Employee, departmentId), ct);

        var day = new WorkDay
        {
            Id = Guid.NewGuid(),
            UserId = employeeId,
            Date = new DateTime(2024, 3, 10),
            StartTime = TimeSpan.FromHours(9),
            EndTime = TimeSpan.FromHours(17),
            Status = WorkDayStatus.Finished,
        };
        await workDays.SaveAsync(day, ct);

        var audit = new AuditLogService(auditLogs, new FixedTimeProvider(Now));
        var service = new ReportService(reports, workDays, breaks, periodClosures, users, absences, comments, audit, new PeriodClosureService(periodClosures, audit, users));

        var created = await service.CreateOrUpdateReportAsync(adminId, day.Id, "первый текст", ct);
        var updated = await service.CreateOrUpdateReportAsync(adminId, day.Id, "второй текст", ct);

        var history = new List<AuditLog>(await audit.GetEntityHistoryAsync(created.Id, ct));
        Assert.Contains(history, e => e.Action == AuditAction.Create && e.EntityType == "Report");

        var update = history.Single(e => e.Action == AuditAction.Update);
        Assert.Contains("\"text\":\"первый текст\"", (update.OldValue ?? string.Empty));
        Assert.Contains("\"text\":\"второй текст\"", (update.NewValue ?? string.Empty));
        Assert.NotNull(updated.UpdatedAt);
    }

    [Fact]
    public async Task UpsertAbsenceAsync_RewriteWritesJsonBeforeAndAfter()
    {
        var ct = CancellationToken.None;
        var users = new InMemoryUserRepository();
        var absences = new InMemoryAbsenceRepository();
        var periodClosures = new InMemoryPeriodClosureRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var departmentId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        await users.SaveAsync(MakeUser(adminId, "admin", UserRole.Admin, departmentId), ct);
        await users.SaveAsync(MakeUser(employeeId, "ivan", UserRole.Employee, departmentId), ct);

        var audit = new AuditLogService(auditLogs, new FixedTimeProvider(Now));
        var service = new AbsenceService(users, absences, periodClosures, audit, new PeriodClosureService(periodClosures, audit, users));
        var date = new DateTime(2024, 3, 10);

        var first = await service.UpsertAbsenceAsync(new ActorContext { Id = adminId, Role = UserRole.Admin, DepartmentId = departmentId }, employeeId, date, AbsenceReason.DayOff, ct);
        var second = await service.UpsertAbsenceAsync(new ActorContext { Id = adminId, Role = UserRole.Admin, DepartmentId = departmentId }, employeeId, date, AbsenceReason.Sick, ct);

        // BR28: перезапись переиспользует Id, поэтому в истории остаётся одна запись.
        Assert.Equal(first.Id, second.Id);

        var history = new List<AuditLog>(await audit.GetEntityHistoryAsync(first.Id, ct));
        Assert.Contains(history, e => e.Action == AuditAction.Create && e.EntityType == "Absence");

        var update = history.Single(e => e.Action == AuditAction.Update);
        Assert.Contains("\"reason\":\"DayOff\"", (update.OldValue ?? string.Empty));
        Assert.Contains("\"reason\":\"Sick\"", (update.NewValue ?? string.Empty));
    }

    // BR34: снапшот учётной записи не содержит хеш пароля — журнал читает человек и аудит.
    [Fact]
    public async Task UserSnapshot_ExcludesPasswordHash()
    {
        var ct = CancellationToken.None;
        var users = new InMemoryUserRepository();
        var departments = new InMemoryDepartmentRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var departmentId = Guid.NewGuid();
        await departments.SaveAsync(new Department { Id = departmentId, Name = "Отдел" }, ct);

        var userId = Guid.NewGuid();
        await users.SaveAsync(MakeUser(userId, "ivan", UserRole.Employee, departmentId), ct);

        var audit = new AuditLogService(auditLogs, new FixedTimeProvider(Now));
        var service = new UserService(users, departments, audit);

        await service.UpdateUserAsync(userId, new UpdateUserDraft { Role = "Manager" }, Guid.NewGuid(), ct);

        var entry = (await audit.GetEntityHistoryAsync(userId, ct)).Single();
        Assert.NotNull(entry.OldValue);
        Assert.NotNull(entry.NewValue);

        // Ни имени поля, ни самого хеша в old/new нет.
        Assert.DoesNotContain("passwordHash", entry.OldValue!);
        Assert.DoesNotContain("passwordHash", entry.NewValue!);
        Assert.DoesNotContain("hash", entry.OldValue!);
        Assert.DoesNotContain("hash", entry.NewValue!);
    }

    // BR29/BR30: Delete пишется ПОСЛЕ удаления со снапшотом «до» — сущность исчезает,
    // история остаётся читаемой; при отказе удаления живой сущности записи Delete нет.
    [Fact]
    public async Task DeleteUserAsync_WritesDeleteSnapshotAfterEntityIsGone()
    {
        var ct = CancellationToken.None;
        var users = new InMemoryUserRepository();
        var departments = new InMemoryDepartmentRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var departmentId = Guid.NewGuid();
        await departments.SaveAsync(new Department { Id = departmentId, Name = "Отдел" }, ct);

        var adminId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        await users.SaveAsync(MakeUser(adminId, "admin", UserRole.Admin, departmentId), ct);
        await users.SaveAsync(MakeUser(userId, "ivan", UserRole.Employee, departmentId), ct);

        var audit = new AuditLogService(auditLogs, new FixedTimeProvider(Now));
        var service = new UserService(users, departments, audit);

        await service.DeleteUserAsync(userId, adminId, ct);

        Assert.Null(await users.GetByIdAsync(userId, ct));

        var entry = (await audit.GetEntityHistoryAsync(userId, ct)).Single();
        Assert.Equal(AuditAction.Delete, entry.Action);
        Assert.Equal("User", entry.EntityType);
        Assert.Equal(adminId, entry.UserId);
        Assert.Contains("\"login\":\"ivan\"", entry.OldValue ?? string.Empty);
        Assert.DoesNotContain("passwordHash", entry.OldValue ?? string.Empty);
        Assert.Null(entry.NewValue);
    }

    // BR1/BR2/BR3 + BR29/BR30: старт дня — Create; завершение и автозавершение — Update
    // со снапшотами до и после; автор автозавершения — владелец смены.
    [Fact]
    public async Task WorkDayLifecycle_WritesCreateAndUpdateSnapshots()
    {
        var ct = CancellationToken.None;
        var workDays = new InMemoryWorkDayRepository();
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var employeeId = Guid.NewGuid();

        // Проверка BR23.1 читает вызывающего и цель; закрытия периода в этой фикстуре нет.
        var users = new InMemoryUserRepository();
        await users.SaveAsync(MakeUser(employeeId, "ivan", UserRole.Employee, Guid.NewGuid()), ct);

        var audit = new AuditLogService(auditLogs, new FixedTimeProvider(Now));
        var service = new WorkTimeService(workDays, breaks, absences, audit, new PeriodClosureService(new InMemoryPeriodClosureRepository(), audit, users));

        var day = await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);

        var created = (await audit.GetEntityHistoryAsync(day.Id, ct)).Single();
        Assert.Equal(AuditAction.Create, created.Action);
        Assert.Equal("WorkDay", created.EntityType);
        Assert.Null(created.OldValue);
        Assert.Contains("\"status\":\"Active\"", created.NewValue ?? string.Empty);

        await service.FinishWorkDayAsync(employeeId, day.Id, TimeSpan.FromHours(17), ct);

        var finished = (await audit.GetEntityHistoryAsync(day.Id, ct)).Single(e => e.Action == AuditAction.Update);
        Assert.Contains("\"endTime\":null", finished.OldValue ?? string.Empty);
        Assert.Contains("\"status\":\"Active\"", finished.OldValue ?? string.Empty);
        Assert.Contains("\"endTime\":\"17:00", finished.NewValue ?? string.Empty);
        Assert.Contains("\"status\":\"Finished\"", finished.NewValue ?? string.Empty);

        var autoDay = await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 11), TimeSpan.FromHours(9), ct);
        await service.AutoFinishWorkDayAsync(employeeId, autoDay.Id, ct);

        var autoFinished = (await audit.GetEntityHistoryAsync(autoDay.Id, ct)).Single(e => e.Action == AuditAction.Update);
        Assert.Equal(employeeId, autoFinished.UserId);
        Assert.Contains("\"endTime\":null", autoFinished.OldValue ?? string.Empty);
        Assert.Contains("\"status\":\"AutoFinished\"", autoFinished.NewValue ?? string.Empty);
    }

    [Fact]
    public async Task PurgeExpiredAsync_RemovesOlderEntriesAndKeepsFresh()
    {
        var ct = CancellationToken.None;
        var auditLogs = new InMemoryAuditLogRepository();
        var time = new FixedTimeProvider(Now);
        var audit = new AuditLogService(auditLogs, time);
        var actorId = Guid.NewGuid();

        var oldEntity = Guid.NewGuid();
        var freshEntity = Guid.NewGuid();

        time.SetUtcNow(Now.AddDays(-400));
        await audit.WriteCreateAsync(actorId, "User", oldEntity, new { login = "old" }, ct);

        time.SetUtcNow(Now.AddDays(-300));
        await audit.WriteCreateAsync(actorId, "User", freshEntity, new { login = "fresh" }, ct);

        time.SetUtcNow(Now);
        var removed = await audit.PurgeExpiredAsync(365, ct);

        Assert.Equal(1, removed);
        Assert.Empty(await audit.GetEntityHistoryAsync(oldEntity, ct));
        Assert.Single(await audit.GetEntityHistoryAsync(freshEntity, ct));
    }
}
