// xUnit-тесты ReportService (src/WorkTime.Application/Services/ReportService.cs).
// Покрытые правила: BR12, BR14, BR15, BR16 + BR5, BR21, BR4 + BR11, BR26.

using WorkTime.Application.Common;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class ReportServiceTests
{
    [Fact]
    public async Task CreateOrUpdateReport_EmployeeAfterDayFinishedThrowsBusinessRuleException()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();
        var reports = new InMemoryReportRepository();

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
        var service = new ReportService(reports, workDays, breaks, periodClosures, users, absences, new InMemoryCommentRepository(reports), new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // Сотрудник отрабатывает день и закрывает его, затем пишет свой отчёт, пока он
        // ему доступен для редактирования.
        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);
        await workTimeService.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(17), ct);
        await service.CreateOrUpdateReportAsync(employeeId, workDay.Id, "My own report", ct);

        // Действие и проверка: BR12 — день закончен, поэтому сотрудник больше не может редактировать.
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.CreateOrUpdateReportAsync(employeeId, workDay.Id, "Trying to change it", ct));

        Assert.Equal("BR12", ex.Code);
    }

    [Fact]
    public async Task CreateOrUpdateReport_AdministratorStillEditsClosedDayReport()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();
        var reports = new InMemoryReportRepository();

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
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var service = new ReportService(reports, workDays, breaks, periodClosures, users, absences, new InMemoryCommentRepository(reports), new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);
        await workTimeService.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(17), ct);
        await service.CreateOrUpdateReportAsync(employeeId, workDay.Id, "Employee text", ct);

        // Действие: администратор меняет отчёт закрытого дня.
        var updated = await service.CreateOrUpdateReportAsync(adminId, workDay.Id, "Corrected by administrator", ct);

        // Проверка: BR12 — после окончания дня редактировать может только администратор.
        Assert.Equal("Corrected by administrator", updated.Text);
        Assert.True(updated.UpdatedAt != null);
        Assert.Equal(workDay.Id, updated.WorkDayId);
    }

    [Fact]
    public async Task CreateOrUpdateReport_ManagerAfterDayFinishedThrowsBusinessRuleException()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();
        var reports = new InMemoryReportRepository();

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
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var service = new ReportService(reports, workDays, breaks, periodClosures, users, absences, new InMemoryCommentRepository(reports), new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);
        await workTimeService.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(17), ct);
        await service.CreateOrUpdateReportAsync(employeeId, workDay.Id, "Employee text", ct);

        // Действие и проверка: BR12 — менеджер может комментировать, но не редактировать отчёт закрытого дня.
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.CreateOrUpdateReportAsync(managerId, workDay.Id, "Manager tries to edit", ct));

        Assert.Equal("BR12", ex.Code);
    }

    [Fact]
    public async Task GetDailyReport_TotalsSubtractCountedBreaksOnly()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();
        var reports = new InMemoryReportRepository();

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
        var breakService = new BreakService(breaks, workDays, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var service = new ReportService(reports, workDays, breaks, periodClosures, users, absences, new InMemoryCommentRepository(reports), new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // День 08:00 - 16:00 (8 часов) с одним засчитанным перерывом (12:00 - 13:00) и одним
        // перерывом, который BR8 исключает из итогов (14:00 - 14:02).
        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(8), ct);

        var countedBreak = await breakService.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(12), ct);
        await breakService.FinishBreakAsync(countedBreak.Id, TimeSpan.FromHours(13), employeeId, ct);

        var shortBreak = await breakService.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(14), ct);
        await breakService.FinishBreakAsync(shortBreak.Id, TimeSpan.FromHours(14) + TimeSpan.FromMinutes(2), employeeId, ct);

        await workTimeService.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(16), ct);

        // Действие
        var daily = await service.GetDailyReportAsync(employeeId, workDay.Id, ct);

        // Проверка: BR14 — отчёт построен для завершённого дня, оба перерыва перечислены,
        // но вычитается только засчитанный (8 ч минус 1 ч).
        Assert.NotNull(daily);
        Assert.Equal(TimeSpan.FromHours(8), daily.StartTime);
        Assert.Equal(TimeSpan.FromHours(16), daily.EndTime);
        Assert.Equal(2, daily.Breaks.Count);
        Assert.Equal(TimeSpan.FromHours(7), daily.TotalHours);
    }

    [Fact]
    public async Task GetMonthlyReport_SkipsIncompleteDaysAndDaysUnderFifteenMinutes()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();
        var reports = new InMemoryReportRepository();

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

        // Активное закрытие периода соответствует календарному месяцу 2024-03.
        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure { Id = closureId, DepartmentId = departmentId, Year = 2024, Month = 3, IsClosed = false },
            ct);

        var service = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var reportService = new ReportService(reports, workDays, breaks, periodClosures, users, absences, new InMemoryCommentRepository(reports), new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // 2024-03-01: обычный восьмичасовой день — должен быть засчитан.
        var fullDay = await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 1), TimeSpan.FromHours(8), ct);
        await service.FinishWorkDayAsync(employeeId, fullDay.Id, TimeSpan.FromHours(16), ct);

        // 2024-03-02: десятиминутный день — BR5 исключает его из итогов.
        var tooShortDay = await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 2), TimeSpan.FromHours(9), ct);
        await service.FinishWorkDayAsync(employeeId, tooShortDay.Id, TimeSpan.FromHours(9) + TimeSpan.FromMinutes(10), ct);

        // 2024-03-05: день, который начали, но не завершили — BR15 исключает его.
        await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 5), TimeSpan.FromHours(10), ct);

        // Действие
        var monthly = await reportService.GetMonthlyReportAsync(Guid.Empty, departmentId, ct);

        // Проверка: BR16 — одна строка на каждого активного сотрудника отдела (определяет репозиторий),
        // содержащая только засчитанный день.
        Assert.Single(monthly);
        var row = monthly[0];
        Assert.Equal("Ivan Petrov", row.EmployeeName);
        Assert.Equal(TimeSpan.FromHours(8), row.TotalHours);
        Assert.Single(row.HoursByDay);

        Assert.False(row.HoursByDay.ContainsKey(new DateTime(2024, 3, 2)));
        Assert.False(row.HoursByDay.ContainsKey(new DateTime(2024, 3, 5)));
    }

    [Fact]
    public async Task GetDailyReport_EmployeeAsksForAnotherEmployeeReportThrowsBusinessRuleException()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();
        var reports = new InMemoryReportRepository();

        var departmentId = Guid.NewGuid();

        // Коллега владеет рабочим днём, который запрашивается.
        var colleagueId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = colleagueId,
                Login = "kollega",
                // BR34: фикстура хранит хеш PasswordHasher, открытый пароль не записывается.
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Kollega Ivanov",
                Role = UserRole.Employee,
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

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var reportService = new ReportService(reports, workDays, breaks, periodClosures, users, absences, new InMemoryCommentRepository(reports), new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // Коллега работает и закрывает свой собственный день.
        var colleagueDay = await workTimeService.StartWorkDayAsync(colleagueId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);
        await workTimeService.FinishWorkDayAsync(colleagueId, colleagueDay.Id, TimeSpan.FromHours(17), ct);

        // Действие и проверка: BR21 — сотрудник видит только свои отчёты, поэтому чтение
        // дневного отчёта коллеги блокируется вместо утечки данных.
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await reportService.GetDailyReportAsync(employeeId, colleagueDay.Id, ct));

        Assert.Equal("BR21", ex.Code);
    }

    [Fact]
    public async Task GetMonthlyReport_SubtractsCountedBreaksFromEveryDay()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();
        var reports = new InMemoryReportRepository();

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

        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure { Id = closureId, DepartmentId = departmentId, Year = 2024, Month = 3, IsClosed = false },
            ct);

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var breakService = new BreakService(breaks, workDays, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var reportService = new ReportService(reports, workDays, breaks, periodClosures, users, absences, new InMemoryCommentRepository(reports), new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // 2024-03-01: восьмичасовой день (08:00 - 16:00) с одним засчитанным перерывом 12:00 - 13:00.
        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 1), TimeSpan.FromHours(8), ct);
        var workBreak = await breakService.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(12), ct);
        await breakService.FinishBreakAsync(workBreak.Id, TimeSpan.FromHours(13), employeeId, ct);
        await workTimeService.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(16), ct);

        // Действие
        var monthly = await reportService.GetMonthlyReportAsync(Guid.Empty, departmentId, ct);

        // Проверка: BR4 + BR11 — месячная таблица использует ту же формулу, что и дневной отчёт,
        // поэтому засчитанный перерыв вычитается (8 ч минус 1 ч).
        Assert.Single(monthly);
        var row = monthly[0];
        Assert.Equal(TimeSpan.FromHours(7), row.TotalHours);
        Assert.Equal(TimeSpan.FromHours(7), row.HoursByDay[new DateTime(2024, 3, 1)]);
    }

    [Fact]
    public async Task GetMonthlyReport_ListsAbsenceDaysAndExcludesTheirHours()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();
        var reports = new InMemoryReportRepository();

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

        // Менеджер живёт в другом отделе, поэтому никогда не становится строкой таблицы BR16.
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
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure { Id = closureId, DepartmentId = departmentId, Year = 2024, Month = 3, IsClosed = false },
            ct);

        var workTimeService = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));
        var absenceService = new AbsenceService(users, absences, periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), users));
        var reportService = new ReportService(reports, workDays, breaks, periodClosures, users, absences, new InMemoryCommentRepository(reports), new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // Два завершённых дня: 2024-03-01 (8 ч) и 2024-03-04 (6 ч).
        var firstDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 1), TimeSpan.FromHours(8), ct);
        await workTimeService.FinishWorkDayAsync(employeeId, firstDay.Id, TimeSpan.FromHours(16), ct);

        var secondDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 4), TimeSpan.FromHours(9), ct);
        await workTimeService.FinishWorkDayAsync(employeeId, secondDay.Id, TimeSpan.FromHours(15), ct);

        // BR25: статус пишет администратор.
        var adminId = Guid.NewGuid();
        await users.SaveAsync(
            new User
            {
                Id = adminId,
                Login = "root.admin",
                PasswordHash = PasswordHasher.Hash("secret"),
                FullName = "Root Administrator",
                Role = UserRole.Admin,
                DepartmentId = Guid.NewGuid(),
                IsActive = true,
            },
            ct);

        // BR28: менеджер меняет статус дня 2024-03-04 на AbsenceReason.Leave.
        await absenceService.UpsertAbsenceAsync(new ActorContext { Id = adminId, Role = UserRole.Admin, DepartmentId = Guid.Empty }, employeeId, new DateTime(2024, 3, 4), AbsenceReason.Leave, ct);

        // Действие
        var monthly = await reportService.GetMonthlyReportAsync(Guid.Empty, departmentId, ct);

        // Проверка: BR26 — день отсутствия никогда не считается в часы и несётся в
        // отдельном списке для отдельной колонки таблицы.
        Assert.Single(monthly);
        var row = monthly[0];
        Assert.Equal(TimeSpan.FromHours(8), row.TotalHours);
        Assert.Single(row.HoursByDay);
        Assert.True(row.HoursByDay.ContainsKey(new DateTime(2024, 3, 1)));
        Assert.False(row.HoursByDay.ContainsKey(new DateTime(2024, 3, 4)));
        Assert.Single(row.AbsenceDays);
        Assert.Contains(new DateTime(2024, 3, 4), row.AbsenceDays);
    }
}
