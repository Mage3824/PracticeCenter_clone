// xUnit-тесты ограничителя BR23.1 (PeriodClosureService.EnsureEditableAsync) и маркера BR23.2:
// закрытый период блокирует правку смен, перерывов, отчётов и отсутствий, администратор пишет экстренную корректировку.
using WorkTime.Application.Common;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class PeriodClosureGuardTests
{
    private const int ClosureYear = 2024;
    private const int ClosureMonth = 3;

    private static readonly DateTime DayInsidePeriod = new DateTime(ClosureYear, ClosureMonth, 15);

    private static async Task SeedUserAsync(
        InMemoryUserRepository users,
        Guid id,
        string login,
        UserRole role,
        Guid departmentId,
        CancellationToken ct)
    {
        await users.SaveAsync(
            new User
            {
                Id = id,
                Login = login,
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = login,
                Role = role,
                DepartmentId = departmentId,
                IsActive = true,
            },
            ct);
    }

    private static async Task SeedClosureAsync(
        InMemoryPeriodClosureRepository closures,
        Guid departmentId,
        bool isClosed,
        CancellationToken ct)
    {
        await closures.SaveAsync(
            new PeriodClosure
            {
                Id = Guid.NewGuid(),
                DepartmentId = departmentId,
                Year = ClosureYear,
                Month = ClosureMonth,
                IsClosed = isClosed,
            },
            ct);
    }

    private static PeriodClosureService Guard(
        InMemoryPeriodClosureRepository closures,
        InMemoryAuditLogRepository auditLogs,
        InMemoryUserRepository users)
    {
        return new PeriodClosureService(closures, new AuditLogService(auditLogs, TimeProvider.System), users);
    }

    // Единственная запись журнала этой сущности с EmergencyAdjustment (BR23.2).
    private static async Task<AuditLog> EmergencyEntryAsync(
        InMemoryAuditLogRepository auditLogs,
        Guid entityId,
        CancellationToken ct)
    {
        var history = new List<AuditLog>(await auditLogs.GetHistoryForEntityAsync(entityId, ct));
        return history.Single(entry => entry.Action == AuditAction.EmergencyAdjustment);
    }

    [Fact]
    public async Task EnsureEditableAsync_ClosedPeriod_ManagerThrowsBR23_1()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var departmentId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await SeedUserAsync(users, managerId, "maria", UserRole.Manager, departmentId, ct);
        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var service = Guard(closures, new InMemoryAuditLogRepository(), users);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            async () => await service.EnsureEditableAsync(managerId, employeeId, DayInsidePeriod, ct));
        Assert.Equal("BR23.1", ex.Code);
    }

    [Fact]
    public async Task EnsureEditableAsync_ClosedPeriod_AdminReturnsTrue()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var departmentId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await SeedUserAsync(users, adminId, "admin", UserRole.Admin, departmentId, ct);
        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var service = Guard(closures, new InMemoryAuditLogRepository(), users);

        Assert.True(await service.EnsureEditableAsync(adminId, employeeId, DayInsidePeriod, ct));
    }

    [Fact]
    public async Task EnsureEditableAsync_OpenOrMissingPeriod_ReturnsFalse()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);

        // Закрытия нет совсем.
        var service = Guard(closures, new InMemoryAuditLogRepository(), users);
        Assert.False(await service.EnsureEditableAsync(employeeId, employeeId, DayInsidePeriod, ct));

        // Закрытие есть, но период открыт.
        await SeedClosureAsync(closures, departmentId, false, ct);
        Assert.False(await service.EnsureEditableAsync(employeeId, employeeId, DayInsidePeriod, ct));
    }

    [Fact]
    public async Task EnsureEditableAsync_UnknownTargetUser_ThrowsNotFound()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var employeeId = Guid.NewGuid();

        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, Guid.NewGuid(), ct);

        var service = Guard(closures, new InMemoryAuditLogRepository(), users);

        var ex = await Assert.ThrowsAsync<EntityNotFoundException>(
            async () => await service.EnsureEditableAsync(employeeId, Guid.NewGuid(), DayInsidePeriod, ct));
        Assert.Equal("User", ex.EntityType);
    }

    [Fact]
    public async Task StartWorkDay_ClosedPeriod_EmployeeThrowsBR23_1()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var service = new WorkTimeService(workDays, breaks, absences, audit, Guard(closures, auditLogs, users));

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            async () => await service.StartWorkDayAsync(employeeId, DayInsidePeriod, TimeSpan.FromHours(9), ct));
        Assert.Equal("BR23.1", ex.Code);

        Assert.Empty(new List<AuditLog>(await auditLogs.GetHistoryForEntityAsync(employeeId, ct)));
    }

    [Fact]
    public async Task FinishWorkDay_ClosedPeriod_AdminWritesEmergencyAdjustment()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        await SeedUserAsync(users, adminId, "admin", UserRole.Admin, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var service = new WorkTimeService(workDays, breaks, absences, audit, Guard(closures, auditLogs, users));

        // Смена открыта, пока период ещё открыт; закрытие — позже.
        var day = await service.StartWorkDayAsync(adminId, DayInsidePeriod, TimeSpan.FromHours(9), ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var finished = await service.FinishWorkDayAsync(adminId, day.Id, TimeSpan.FromHours(17), ct);
        Assert.True(finished.EndTime.HasValue);

        var emergency = await EmergencyEntryAsync(auditLogs, day.Id, ct);
        Assert.Contains("Экстренная корректировка: период закрыт (BR23.2)", emergency.NewValue ?? string.Empty);
    }

    [Fact]
    public async Task StartBreak_ClosedPeriod_AdminWritesEmergencyAdjustment()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        await SeedUserAsync(users, adminId, "admin", UserRole.Admin, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var guard = Guard(closures, auditLogs, users);
        var workTimeService = new WorkTimeService(workDays, breaks, absences, audit, guard);
        var breakService = new BreakService(breaks, workDays, audit, guard);

        var day = await workTimeService.StartWorkDayAsync(adminId, DayInsidePeriod, TimeSpan.FromHours(9), ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var workBreak = await breakService.StartBreakAsync(adminId, day.Id, TimeSpan.FromHours(12), ct);

        var emergency = await EmergencyEntryAsync(auditLogs, workBreak.Id, ct);
        Assert.Contains("Экстренная корректировка: период закрыт (BR23.2)", emergency.NewValue ?? string.Empty);
    }

    [Fact]
    public async Task CreateOrUpdateReport_ClosedPeriod_ManagerThrowsBR23_1_AdminWritesEmergencyAdjustment()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var reports = new InMemoryReportRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var comments = new InMemoryCommentRepository(reports);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);
        await SeedUserAsync(users, managerId, "maria", UserRole.Manager, departmentId, ct);
        await SeedUserAsync(users, adminId, "admin", UserRole.Admin, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var guard = Guard(closures, auditLogs, users);
        var workTimeService = new WorkTimeService(workDays, breaks, absences, audit, guard);
        var reportService = new ReportService(
            reports,
            workDays,
            breaks,
            closures,
            users,
            absences,
            comments,
            audit,
            guard);

        var day = await workTimeService.StartWorkDayAsync(employeeId, DayInsidePeriod, TimeSpan.FromHours(9), ct);
        await workTimeService.FinishWorkDayAsync(employeeId, day.Id, TimeSpan.FromHours(17), ct);
        var report = await reportService.CreateOrUpdateReportAsync(employeeId, day.Id, "draft", ct);

        await SeedClosureAsync(closures, departmentId, true, ct);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            async () => await reportService.CreateOrUpdateReportAsync(managerId, day.Id, "late edit", ct));
        Assert.Equal("BR23.1", ex.Code);

        var edited = await reportService.CreateOrUpdateReportAsync(adminId, day.Id, "admin correction", ct);
        Assert.Equal("admin correction", edited.Text);

        var emergency = await EmergencyEntryAsync(auditLogs, report.Id, ct);
        Assert.Contains("Экстренная корректировка: период закрыт (BR23.2)", emergency.NewValue ?? string.Empty);
    }

    [Fact]
    public async Task SetAbsence_ClosedPeriod_ManagerThrowsBR23_1_AdminWritesEmergencyAdjustment()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);
        await SeedUserAsync(users, managerId, "maria", UserRole.Manager, departmentId, ct);
        await SeedUserAsync(users, adminId, "admin", UserRole.Admin, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var service = new AbsenceService(users, absences, closures, audit, Guard(closures, auditLogs, users));

        await SeedClosureAsync(closures, departmentId, true, ct);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            async () => await service.UpsertAbsenceAsync(new ActorContext { Id = managerId, Role = UserRole.Manager, DepartmentId = departmentId }, employeeId, DayInsidePeriod, AbsenceReason.DayOff, ct));
        Assert.Equal("BR23.1", ex.Code);

        var absence = await service.UpsertAbsenceAsync(new ActorContext { Id = adminId, Role = UserRole.Admin, DepartmentId = departmentId }, employeeId, DayInsidePeriod, AbsenceReason.DayOff, ct);

        var emergency = await EmergencyEntryAsync(auditLogs, absence.Id, ct);
        Assert.Contains("Экстренная корректировка: период закрыт (BR23.2)", emergency.NewValue ?? string.Empty);
    }

    [Fact]
    public async Task SetAbsence_NoClosure_WritesOrdinaryCreate()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var managerId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var departmentId = Guid.NewGuid();

        await SeedUserAsync(users, managerId, "maria", UserRole.Manager, departmentId, ct);
        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var service = new AbsenceService(users, absences, closures, audit, Guard(closures, auditLogs, users));

        var absence = await service.UpsertAbsenceAsync(new ActorContext { Id = managerId, Role = UserRole.Manager, DepartmentId = departmentId }, employeeId, DayInsidePeriod, AbsenceReason.DayOff, ct);

        var history = new List<AuditLog>(await auditLogs.GetHistoryForEntityAsync(absence.Id, ct));
        Assert.Single(history);
        Assert.Equal(AuditAction.Create, history[0].Action);
        Assert.DoesNotContain("Экстренная корректировка", history[0].NewValue ?? string.Empty);
    }

    // BR23.1 на перерывах и автозавершении смены + бюджет чтений ограничителя (цель и вызывающий
    // переиспользуются, если вызывающий их уже загрузил).

    [Fact]
    public async Task StartBreak_ClosedPeriod_EmployeeThrowsBR23_1()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var guard = Guard(closures, auditLogs, users);
        var workTimeService = new WorkTimeService(workDays, breaks, absences, audit, guard);
        var breakService = new BreakService(breaks, workDays, audit, guard);

        var day = await workTimeService.StartWorkDayAsync(employeeId, DayInsidePeriod, TimeSpan.FromHours(9), ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            async () => await breakService.StartBreakAsync(employeeId, day.Id, TimeSpan.FromHours(12), ct));
        Assert.Equal("BR23.1", ex.Code);

        // Перерыв не создан: закрытый период отвергает мутацию до записи.
        Assert.Empty(await breaks.GetByWorkDayIdAsync(day.Id, ct));
    }

    [Fact]
    public async Task FinishBreak_ClosedPeriod_EmployeeThrowsBR23_1_BreakStaysOpen()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var guard = Guard(closures, auditLogs, users);
        var workTimeService = new WorkTimeService(workDays, breaks, absences, audit, guard);
        var breakService = new BreakService(breaks, workDays, audit, guard);

        var day = await workTimeService.StartWorkDayAsync(employeeId, DayInsidePeriod, TimeSpan.FromHours(9), ct);
        var workBreak = await breakService.StartBreakAsync(employeeId, day.Id, TimeSpan.FromHours(12), ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            async () => await breakService.FinishBreakAsync(workBreak.Id, TimeSpan.FromHours(13), employeeId, ct));
        Assert.Equal("BR23.1", ex.Code);

        var open = new List<Break>((await breaks.GetUnfinishedForEmployeeAsync(employeeId, ct)).Values);
        Assert.Single(open);
        Assert.Equal(workBreak.Id, open[0].Id);
        Assert.Null(open[0].EndTime);
    }

    [Fact]
    public async Task AutoFinishWorkDay_ClosedPeriod_EmployeeThrowsBR23_1_DayStaysActive()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        await SeedUserAsync(users, employeeId, "ivan", UserRole.Employee, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var guard = Guard(closures, auditLogs, users);
        var service = new WorkTimeService(workDays, breaks, absences, audit, guard);

        var day = await service.StartWorkDayAsync(employeeId, DayInsidePeriod, TimeSpan.FromHours(9), ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            async () => await service.AutoFinishWorkDayAsync(employeeId, day.Id, ct));
        Assert.Equal("BR23.1", ex.Code);

        var stored = await workDays.GetByIdAsync(day.Id, ct);
        Assert.Equal(WorkDayStatus.Active, stored!.Status);
        Assert.Null(stored.EndTime);
    }

    [Fact]
    public async Task AutoFinishWorkDay_ClosedPeriod_AdminWritesEmergencyAdjustment()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        await SeedUserAsync(users, adminId, "admin", UserRole.Admin, departmentId, ct);

        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var guard = Guard(closures, auditLogs, users);
        var service = new WorkTimeService(workDays, breaks, absences, audit, guard);

        var day = await service.StartWorkDayAsync(adminId, DayInsidePeriod, TimeSpan.FromHours(9), ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var auto = await service.AutoFinishWorkDayAsync(adminId, day.Id, ct);
        Assert.Equal(WorkDayStatus.AutoFinished, auto.Status);

        var emergency = await EmergencyEntryAsync(auditLogs, day.Id, ct);
        Assert.Contains("Экстренная корректировка: период закрыт (BR23.2)", emergency.NewValue ?? string.Empty);
    }

    [Fact]
    public async Task SetAbsence_ClosedPeriod_GuardReusesLoadedActorAndTarget()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var inner = new InMemoryUserRepository();
        var departmentId = Guid.NewGuid();
        var managerId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        await SeedUserAsync(inner, managerId, "maria2", UserRole.Manager, departmentId, ct);
        await SeedUserAsync(inner, employeeId, "ivan", UserRole.Employee, departmentId, ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var users = new CountingUserRepository(inner);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();
        var audit = new AuditLogService(auditLogs, TimeProvider.System);

        var service = new AbsenceService(
            users,
            absences,
            closures,
            audit,
            new PeriodClosureService(closures, audit, users));

        var ex = await Assert.ThrowsAsync<BusinessRuleException>(
            async () => await service.UpsertAbsenceAsync(new ActorContext { Id = managerId, Role = UserRole.Manager, DepartmentId = departmentId }, employeeId, DayInsidePeriod, AbsenceReason.DayOff, ct));
        Assert.Equal("BR23.1", ex.Code);

        // Бюджет чтений: вызывающий приходит контекстом и не читается вовсе, цель — один раз;
        // ограничитель переиспользует контекст и цель.
        Assert.Equal(1, users.Reads);
    }

    [Fact]
    public async Task CreateOrUpdateReport_ClosedPeriod_GuardReusesLoadedActor()
    {
        var ct = CancellationToken.None;

        var closures = new InMemoryPeriodClosureRepository();
        var inner = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var reports = new InMemoryReportRepository();
        var comments = new InMemoryCommentRepository(reports);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var adminId = Guid.NewGuid();

        await SeedUserAsync(inner, employeeId, "ivan", UserRole.Employee, departmentId, ct);
        await SeedUserAsync(inner, adminId, "admin", UserRole.Admin, departmentId, ct);

        var users = new CountingUserRepository(inner);
        var audit = new AuditLogService(auditLogs, TimeProvider.System);
        var guard = new PeriodClosureService(closures, audit, users);
        var workTimeService = new WorkTimeService(workDays, breaks, absences, audit, guard);
        var reportService = new ReportService(
            reports,
            workDays,
            breaks,
            closures,
            users,
            absences,
            comments,
            audit,
            guard);

        var day = await workTimeService.StartWorkDayAsync(employeeId, DayInsidePeriod, TimeSpan.FromHours(9), ct);
        await workTimeService.FinishWorkDayAsync(employeeId, day.Id, TimeSpan.FromHours(17), ct);
        var report = await reportService.CreateOrUpdateReportAsync(employeeId, day.Id, "draft", ct);
        await SeedClosureAsync(closures, departmentId, true, ct);

        var readsBefore = users.Reads;
        var edited = await reportService.CreateOrUpdateReportAsync(adminId, day.Id, "admin correction", ct);
        Assert.Equal("admin correction", edited.Text);

        // Вызывающий (администратор) уже загружен гейтом BR21 — ограничитель читает только цель правки.
        Assert.Equal(readsBefore + 2, users.Reads);

        var emergency = await EmergencyEntryAsync(auditLogs, report.Id, ct);
        Assert.Contains("Экстренная корректировка: период закрыт (BR23.2)", emergency.NewValue ?? string.Empty);
    }
}
