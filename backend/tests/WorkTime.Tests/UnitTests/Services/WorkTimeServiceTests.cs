// xUnit-тесты WorkTimeService (src/WorkTime.Application/Services/WorkTimeService.cs):
// покрытые правила BR1-BR4 + BR11, BR5, BR7, BR27; каждый [Fact] строит свой мир на фазе Подготовка.

using WorkTime.Application.Common;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class WorkTimeServiceTests
{
    [Fact]
    public async Task StartWorkDay_SecondOpenDayThrowsBusinessRuleException()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();

        var departmentId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();

        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure { Id = closureId, DepartmentId = departmentId, Year = 2024, Month = 3, IsClosed = false },
            ct);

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

        var service = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // У сотрудника уже есть один открытый день в активном периоде (2024-03).
        await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);

        // Действие и проверка: BR1 — второй вызов StartWorkDayAsync, пока один день открыт.
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(10), ct));

        Assert.Equal("BR1", ex.Code);
    }

    [Fact]
    public async Task FinishWorkDay_NeverStartedDayThrowsBusinessRuleException()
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

        // Запись дня, которую StartWorkDayAsync никогда не открывал: её статус не Active,
        // поэтому проверка BR2 (Status != Active) отвергает повторное закрытие дня.
        var notStartedDayId = Guid.NewGuid();
        await workDays.SaveAsync(
            new WorkDay
            {
                Id = notStartedDayId,
                UserId = employeeId,
                Date = new DateTime(2024, 3, 10),
                StartTime = TimeSpan.Zero,
                EndTime = null,
                Status = WorkDayStatus.Finished,
                CountedInReports = true,
                IsBreakLimitExceeded = false,
            },
            ct);

        var service = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // Действие и проверка
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.FinishWorkDayAsync(employeeId, notStartedDayId, TimeSpan.FromHours(17), ct));

        Assert.Equal("BR2", ex.Code);
    }

    [Fact]
    public async Task FinishWorkDay_DayAlreadyFinishedThrowsBusinessRuleException()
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

        var service = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        var workDay = await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);
        await service.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(17), ct);

        // Действие и проверка: BR2 — день закрыт (EndTime задан, Status Finished), поэтому
        // заканчивать больше нечего.
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(18), ct));

        Assert.Equal("BR2", ex.Code);
    }

    [Fact]
    public async Task FinishWorkDay_WorkDayEntityDoesNotExistThrowsEntityNotFoundException()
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

        var service = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // В репозитории нет ни одной сущности WorkDay, поэтому закрытию нечего читать обратно:
        // сервис сообщает об отсутствующей сущности, а не о нарушении бизнес-правила.
        var unknownWorkDayId = Guid.NewGuid();

        // Действие и проверка
        var ex = await Assert.ThrowsAsync<EntityNotFoundException>(async () =>
            await service.FinishWorkDayAsync(employeeId, unknownWorkDayId, TimeSpan.FromHours(17), ct));

        Assert.Equal(unknownWorkDayId, ex.EntityId);
        Assert.Equal("WorkDay", ex.EntityType);
    }

    [Fact]
    public async Task FinishWorkDay_CountedBreakIsSubtractedFromWorkedTime()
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

        // Рабочий день 09:00 - 17:00 с одним засчитанным перерывом 12:00 - 13:00.
        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);
        var workBreak = await breakService.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(12), ct);
        await breakService.FinishBreakAsync(workBreak.Id, TimeSpan.FromHours(13), employeeId, ct);

        // Действие
        var finished = await workTimeService.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(17), ct);
        var daily = await reportService.GetDailyReportAsync(employeeId, workDay.Id, ct);

        // Проверка: BR4 + BR11 — интервал дня (17:00 - 09:00) минус один засчитанный перерыв.
        Assert.Equal(TimeSpan.FromHours(17), finished.EndTime);
        Assert.True(finished.CountedInReports);
        Assert.NotNull(daily);
        Assert.Single(daily.Breaks);
        Assert.Equal(TimeSpan.FromHours(7), daily.TotalHours);
    }

    [Fact]
    public async Task FinishWorkDay_LessThanFifteenMinutesSetsCountedInReportsToFalse()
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

        var service = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        var workDay = await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);

        // Действие: BR5 — десятиминутный день не должен бросать, он только исключён из отчётов.
        var result = await service.FinishWorkDayAsync(
            employeeId,
            workDay.Id,
            TimeSpan.FromHours(9) + TimeSpan.FromMinutes(10),
            ct);

        // Проверка
        Assert.False(result.CountedInReports);
        Assert.Equal(TimeSpan.FromHours(9) + TimeSpan.FromMinutes(10), result.EndTime);
        Assert.True(result.Status == WorkDayStatus.Finished);
    }

    [Fact]
    public async Task StartWorkDay_AbsenceForThisDateThrowsBusinessRuleException()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(periodClosures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(periodClosures);
        var auditLogs = new InMemoryAuditLogRepository();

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

        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure { Id = closureId, DepartmentId = departmentId, Year = 2024, Month = 3, IsClosed = false },
            ct);

        // Менеджер ставит статус отсутствия этому сотруднику на 2024-03-10 (BR25).
        var absenceService = new AbsenceService(users, absences, periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(new InMemoryAuditLogRepository(), TimeProvider.System), users));
        await absenceService.UpsertAbsenceAsync(new ActorContext { Id = managerId, Role = UserRole.Manager, DepartmentId = departmentId }, employeeId, new DateTime(2024, 3, 10), AbsenceReason.Sick, ct);

        var service = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // Действие и проверка: BR27 — вызов StartWorkDayAsync заблокирован, пока на дату стоит отсутствие.
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(async () =>
            await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct));

        Assert.Equal("BR27", ex.Code);
    }

    [Fact]
    public async Task AutoFinishWorkDay_ClosesOpenShiftAndWritesAutoFinishLog()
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

        var service = new WorkTimeService(workDays, breaks, absences, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // Открытая смена, которую никто не закрыл вручную. Закрытие периода здесь намеренно
        // не подключено: BR1/BR3 должны держаться без него (это же доказывает старую утечку).
        var workDay = await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);

        // Действие: BR3 — система закрывает смену в 23:59:59 и логирует, что сделала это.
        var finished = await service.AutoFinishWorkDayAsync(employeeId, workDay.Id, ct);

        // Проверка: день закрыт системой, а не сотрудником.
        Assert.True(finished.Status == WorkDayStatus.AutoFinished);
        Assert.Equal(TimeSpan.FromHours(23) + TimeSpan.FromMinutes(59) + TimeSpan.FromSeconds(59), finished.EndTime);
        Assert.True(finished.CountedInReports);

        // BR3: журнал событий должен содержать запись автозавершения об этом же дне.
        var history = await auditLogs.GetHistoryForEntityAsync(workDay.Id, ct);
        var entries = new List<AuditLog>(history);
        // 4.1: StartWorkDayAsync тоже пишет журнал (Create "WorkDay"), поэтому берём запись
        // автозавершения — Update того же дня (BR3, BR29/BR30).
        var entry = entries.Single(e => e.Action == AuditAction.Update);
        Assert.Equal(workDay.Id, entry.EntityId);
        Assert.Equal("WorkDay", entry.EntityType);
        Assert.True(entry.Action == AuditAction.Update);
        Assert.NotNull(entry.NewValue);
        // 4.1: old/new — JSON-снапшот вместо текстовой сводки «Автозавершение» (BR29/BR30).
        Assert.Contains("\"status\":\"AutoFinished\"", (entry.NewValue ?? string.Empty));
        Assert.Contains("\"endTime\":null", (entry.OldValue ?? string.Empty));

        // BR29: журнал называет того, кто вызвал автозавершение.
        Assert.Equal(employeeId, entry.UserId);
    }

    [Fact]
    public async Task FinishWorkDay_AutoClosesStillOpenBreak()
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
        var breakService = new BreakService(breaks, workDays, new AuditLogService(auditLogs, TimeProvider.System), new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), users));

        // Рабочий день 09:00 - ... с перерывом, начатым в 12:00 и никогда не завершённым.
        var workDay = await workTimeService.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 10), TimeSpan.FromHours(9), ct);
        var openBreak = await breakService.StartBreakAsync(employeeId, workDay.Id, TimeSpan.FromHours(12), ct);

        // Действие: BR7 — день закрывается, пока перерыв ещё открыт.
        var finished = await workTimeService.FinishWorkDayAsync(employeeId, workDay.Id, TimeSpan.FromHours(16), ct);

        // Проверка: перерыв закрыт в момент дня и читается обратно в этом состоянии
        // из репозитория (сотрудник никогда не вызывал завершения перерыва).
        var storedBreak = await breaks.GetByIdAsync(openBreak.Id, ct);
        Assert.NotNull(storedBreak);
        Assert.Equal(TimeSpan.FromHours(16), storedBreak?.EndTime);
        Assert.Equal(TimeSpan.FromHours(4), storedBreak?.Duration);
        Assert.True(storedBreak?.CountedInReports == true);

        // Семь часов работы минус четыре часа авто-закрытых перерывов всё ещё засчитываются.
        Assert.True(finished.CountedInReports);
        Assert.Equal(TimeSpan.FromHours(16), finished.EndTime);
    }
}
