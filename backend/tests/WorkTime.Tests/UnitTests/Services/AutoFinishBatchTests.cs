// xUnit-тесты фонового BR3: батч автозавершения открытых смен (WorkTimeService.AutoFinishOpenDaysAsync)
// и фоновой службы Api (AutoFinishWorkDayService.RunOnceAsync); каждый [Fact] строит свой мир с репозиториями в памяти.
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WorkTime.Api.Background;
using WorkTime.Api.Configuration;
using WorkTime.Application.Common;
using WorkTime.Application.Interfaces;
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class AutoFinishBatchTests
{
    // «Сейчас» серверного времени: 20 марта 2024, середина дня. Смена этого дня закрываться не должна.
    private static readonly DateTime NowUtc = new DateTime(2024, 3, 20, 12, 0, 0);

    // Расчётный период, который тесты закрывают (BR23.1): март 2024 того же подразделения.
    private const int ClosureYear = 2024;
    private const int ClosureMonth = 3;

    private static readonly TimeSpan EndOfCalendarDay =
        TimeSpan.FromHours(23) + TimeSpan.FromMinutes(59) + TimeSpan.FromSeconds(59);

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

    // Мир BR3: репозитории, журнал и ограничитель закрытых периодов; время журнала — FixedTimeProvider (детерминированные метки).
    private static WorkTimeService BuildService(
        InMemoryWorkDayRepository workDays,
        InMemoryBreakRepository breaks,
        InMemoryAbsenceRepository absences,
        InMemoryAuditLogRepository auditLogs,
        InMemoryPeriodClosureRepository closures,
        InMemoryUserRepository users,
        TimeProvider time)
    {
        var audit = new AuditLogService(auditLogs, time);
        var guard = new PeriodClosureService(closures, audit, users);
        return new WorkTimeService(workDays, breaks, absences, audit, guard);
    }

    private static World NewWorld()
    {
        var closures = new InMemoryPeriodClosureRepository();
        var users = new InMemoryUserRepository();
        var workDays = new InMemoryWorkDayRepository(closures);
        var breaks = new InMemoryBreakRepository(workDays);
        var absences = new InMemoryAbsenceRepository(closures);
        var auditLogs = new InMemoryAuditLogRepository();
        var time = new FixedTimeProvider(new DateTimeOffset(NowUtc, TimeSpan.Zero));

        return new World(closures, users, workDays, breaks, absences, auditLogs, time);
    }

    // Двойник: выборка открытых смен старше границы бросает, остальные вопросы делегируют двойнику-памяти.
    private sealed class ThrowingWorkDayRepository : IWorkDayRepository
    {
        private readonly InMemoryWorkDayRepository _inner;

        public ThrowingWorkDayRepository(InMemoryWorkDayRepository inner)
        {
            _inner = inner;
        }

        public Task<IEnumerable<WorkDay>> GetActiveBeforeAsync(DateTime dateUtc, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("Хранилище смен недоступно.");
        }

        public Task<WorkDay?> GetByIdAsync(Guid id, CancellationToken cancellationToken) => _inner.GetByIdAsync(id, cancellationToken);

        public Task<Dictionary<Guid, WorkDay>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken) => _inner.GetAllByIdsAsync(ids, cancellationToken);

        public Task<IEnumerable<WorkDay>> GetFinishedDaysForPeriodAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken) => _inner.GetFinishedDaysForPeriodAsync(startDate, endDate, cancellationToken);

        public Task<IEnumerable<WorkDay>> GetForEmployeeInPeriodAsync(Guid employeeId, DateTime startDate, DateTime endDate, CancellationToken cancellationToken) => _inner.GetForEmployeeInPeriodAsync(employeeId, startDate, endDate, cancellationToken);

        public Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeAsync(Guid employeeId, Guid periodClosureId, CancellationToken cancellationToken) => _inner.GetActiveForEmployeeAsync(employeeId, periodClosureId, cancellationToken);

        public Task<Dictionary<Guid, WorkDay>> GetActiveForEmployeeOnDateAsync(Guid employeeId, DateTime date, CancellationToken cancellationToken) => _inner.GetActiveForEmployeeOnDateAsync(employeeId, date, cancellationToken);

        public Task SaveAsync(WorkDay workDay, CancellationToken cancellationToken) => _inner.SaveAsync(workDay, cancellationToken);

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken) => _inner.DeleteAsync(id, cancellationToken);
    }

    // Фикстура мира одного теста: репозитории и время, которые тестируемый код получает из контейнера зависимостей.
    private sealed class World(
        InMemoryPeriodClosureRepository closures,
        InMemoryUserRepository users,
        InMemoryWorkDayRepository workDays,
        InMemoryBreakRepository breaks,
        InMemoryAbsenceRepository absences,
        InMemoryAuditLogRepository auditLogs,
        FixedTimeProvider time)
    {
        public InMemoryPeriodClosureRepository Closures { get; } = closures;
        public InMemoryUserRepository Users { get; } = users;
        public InMemoryWorkDayRepository WorkDays { get; } = workDays;
        public InMemoryBreakRepository Breaks { get; } = breaks;
        public InMemoryAbsenceRepository Absences { get; } = absences;
        public InMemoryAuditLogRepository AuditLogs { get; } = auditLogs;
        public FixedTimeProvider Time { get; } = time;

        // Контейнер как у хоста: WorkTimeService с областью запроса поверх репозиториев в памяти.
        public ServiceProvider BuildProvider(IWorkDayRepository repository)
        {
            var services = new ServiceCollection();
            services.AddSingleton<TimeProvider>(Time);
            services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
            services.AddSingleton<IPeriodClosureRepository>(Closures);
            services.AddSingleton<IUserRepository>(Users);
            services.AddSingleton(repository);
            services.AddSingleton<IBreakRepository>(Breaks);
            services.AddSingleton<IAbsenceRepository>(Absences);
            services.AddSingleton<IAuditLogRepository>(AuditLogs);
            services.AddScoped<AuditLogService>();
            services.AddScoped<PeriodClosureService>();
            services.AddScoped<WorkTimeService>();

            return services.BuildServiceProvider();
        }

        public AutoFinishWorkDayService BackgroundService(IServiceScopeFactory scopeFactory)
        {
            return new AutoFinishWorkDayService(
                scopeFactory,
                Options.Create(new AutoFinishSettings { Enabled = true, IntervalMinutes = 5 }),
                Time,
                NullLogger<AutoFinishWorkDayService>.Instance);
        }
    }

    [Fact]
    public async Task AutoFinishOpenDays_ClosesPastDayShiftsAndKeepsCurrentDayOpen()
    {
        // Подготовка
        var ct = CancellationToken.None;
        var world = NewWorld();
        var employeeId = Guid.NewGuid();
        await SeedUserAsync(world.Users, employeeId, "ivan", UserRole.Employee, Guid.NewGuid(), ct);

        var service = BuildService(world.WorkDays, world.Breaks, world.Absences, world.AuditLogs, world.Closures, world.Users, world.Time);

        // Открытая смена прошлого календарного дня и открытая смена текущего дня (BR1 — разные даты).
        var past = await service.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 18), TimeSpan.FromHours(9), ct);
        var today = await service.StartWorkDayAsync(employeeId, NowUtc.Date, TimeSpan.FromHours(9), ct);

        // Действие: фоновый BR3 закрывает всё, что старше календарного дня «сейчас».
        var closed = await service.AutoFinishOpenDaysAsync(NowUtc, ct);

        // Проверка: закрыта только смена прошлой даты.
        Assert.Equal(1, closed);

        var pastDay = (await world.WorkDays.GetByIdAsync(past.Id, ct))!;
        Assert.Equal(WorkDayStatus.AutoFinished, pastDay.Status);
        Assert.Equal(EndOfCalendarDay, pastDay.EndTime);
        Assert.True(pastDay.CountedInReports);

        var todayDay = (await world.WorkDays.GetByIdAsync(today.Id, ct))!;
        Assert.Equal(WorkDayStatus.Active, todayDay.Status);
        Assert.Null(todayDay.EndTime);

        // BR3 + BR29/BR30: журнал пишет автозавершение этого дня; автор записи — владелец смены.
        var entries = new List<AuditLog>(await world.AuditLogs.GetHistoryForEntityAsync(past.Id, ct));
        var entry = entries.Single(e => e.Action == AuditAction.Update);
        Assert.Equal(past.Id, entry.EntityId);
        Assert.Equal("WorkDay", entry.EntityType);
        Assert.Contains("\"status\":\"AutoFinished\"", entry.NewValue ?? string.Empty);
        Assert.Contains("\"endTime\":null", entry.OldValue ?? string.Empty);
        Assert.Equal(employeeId, entry.UserId);
    }

    [Fact]
    public async Task AutoFinishOpenDays_SkipsShiftInsideClosedPeriodAndClosesOthers()
    {
        // Подготовка: сотрудник закрытого подразделения и сотрудник открытого подразделения.
        var ct = CancellationToken.None;
        var world = NewWorld();
        var closedDepartmentId = Guid.NewGuid();
        var openDepartmentId = Guid.NewGuid();
        var blockedId = Guid.NewGuid();
        var normalId = Guid.NewGuid();

        await SeedUserAsync(world.Users, blockedId, "blocked", UserRole.Employee, closedDepartmentId, ct);
        await SeedUserAsync(world.Users, normalId, "normal", UserRole.Employee, openDepartmentId, ct);

        var service = BuildService(world.WorkDays, world.Breaks, world.Absences, world.AuditLogs, world.Closures, world.Users, world.Time);

        var blockedDay = await service.StartWorkDayAsync(blockedId, new DateTime(2024, 3, 18), TimeSpan.FromHours(9), ct);
        var normalDay = await service.StartWorkDayAsync(normalId, new DateTime(2024, 3, 17), TimeSpan.FromHours(9), ct);
        await SeedClosureAsync(world.Closures, closedDepartmentId, true, ct);

        // Действие: BR23.1 на одной смене не роняет батч — остальные закрываются.
        var closed = await service.AutoFinishOpenDaysAsync(NowUtc, ct);

        // Проверка: одна смена пропущена, одна закрыта.
        Assert.Equal(1, closed);

        var blocked = (await world.WorkDays.GetByIdAsync(blockedDay.Id, ct))!;
        Assert.Equal(WorkDayStatus.Active, blocked.Status);
        Assert.Null(blocked.EndTime);

        var normal = (await world.WorkDays.GetByIdAsync(normalDay.Id, ct))!;
        Assert.Equal(WorkDayStatus.AutoFinished, normal.Status);
        Assert.Equal(EndOfCalendarDay, normal.EndTime);

        // Пропущенная смена не получила записи автозавершения (только Create из StartWorkDayAsync).
        var blockedEntries = new List<AuditLog>(await world.AuditLogs.GetHistoryForEntityAsync(blockedDay.Id, ct));
        Assert.DoesNotContain(blockedEntries, e => e.Action == AuditAction.Update);
    }

    [Fact]
    public async Task AutoFinishOpenDays_NoShiftsOlderThanTodayReturnsZero()
    {
        // Подготовка: единственная открытая смена — текущего дня.
        var ct = CancellationToken.None;
        var world = NewWorld();
        var employeeId = Guid.NewGuid();
        await SeedUserAsync(world.Users, employeeId, "ivan", UserRole.Employee, Guid.NewGuid(), ct);

        var service = BuildService(world.WorkDays, world.Breaks, world.Absences, world.AuditLogs, world.Closures, world.Users, world.Time);
        var today = await service.StartWorkDayAsync(employeeId, NowUtc.Date, TimeSpan.FromHours(9), ct);

        // Действие и проверка: пустая выборка — ноль закрытых смен, день остался открыт.
        var closed = await service.AutoFinishOpenDaysAsync(NowUtc, ct);

        Assert.Equal(0, closed);
        Assert.Equal(WorkDayStatus.Active, (await world.WorkDays.GetByIdAsync(today.Id, ct))!.Status);
    }

    [Fact]
    public async Task RunOnceAsync_ClosesPastOpenShiftsThroughServiceScope()
    {
        // Подготовка: контейнер с репозиториями в памяти и WorkTimeService с областью запроса, как у хоста.
        var ct = CancellationToken.None;
        var world = NewWorld();
        var employeeId = Guid.NewGuid();
        await SeedUserAsync(world.Users, employeeId, "ivan", UserRole.Employee, Guid.NewGuid(), ct);

        await using var provider = world.BuildProvider(world.WorkDays);

        using (var scope = provider.CreateScope())
        {
            var workTime = scope.ServiceProvider.GetRequiredService<WorkTimeService>();
            await workTime.StartWorkDayAsync(employeeId, new DateTime(2024, 3, 18), TimeSpan.FromHours(9), ct);
            await workTime.StartWorkDayAsync(employeeId, NowUtc.Date, TimeSpan.FromHours(9), ct);
        }

        var background = world.BackgroundService(provider.GetRequiredService<IServiceScopeFactory>());

        // Действие: один тик службы без таймера хоста.
        var closed = await background.RunOnceAsync(ct);

        // Проверка: закрыта смена прошлой даты, текущий день остался открыт.
        Assert.Equal(1, closed);

        Assert.Empty(await world.WorkDays.GetActiveForEmployeeOnDateAsync(employeeId, new DateTime(2024, 3, 18), ct));

        var todayActive = await world.WorkDays.GetActiveForEmployeeOnDateAsync(employeeId, NowUtc.Date, ct);
        Assert.Single(todayActive);
        Assert.Equal(WorkDayStatus.Active, todayActive.Values.Single().Status);

        // Закрытая смена — в отчётном окне месяца и с записью автозавершения, автор записи — владелец (BR3, BR29).
        var finished = (await world.WorkDays.GetFinishedDaysForPeriodAsync(new DateTime(2024, 3, 1), new DateTime(2024, 3, 31), ct)).Single();
        Assert.Equal(WorkDayStatus.AutoFinished, finished.Status);
        Assert.Equal(EndOfCalendarDay, finished.EndTime);

        var entries = new List<AuditLog>(await world.AuditLogs.GetHistoryForEntityAsync(finished.Id, ct));
        Assert.Contains(entries, e => e.Action == AuditAction.Update && e.UserId == employeeId);
    }

    [Fact]
    public async Task RunOnceAsync_RepositoryFailureYieldsNoCountAndDoesNotThrow()
    {
        // Подготовка: репозиторий смен бросает на выборке — служба не должна ронять тик.
        var ct = CancellationToken.None;
        var world = NewWorld();
        var employeeId = Guid.NewGuid();
        await SeedUserAsync(world.Users, employeeId, "ivan", UserRole.Employee, Guid.NewGuid(), ct);

        await using var provider = world.BuildProvider(new ThrowingWorkDayRepository(world.WorkDays));

        using (var scope = provider.CreateScope())
        {
            var workTime = scope.ServiceProvider.GetRequiredService<WorkTimeService>();
            await workTime.StartWorkDayAsync(employeeId, NowUtc.Date, TimeSpan.FromHours(9), ct);
        }

        var background = world.BackgroundService(provider.GetRequiredService<IServiceScopeFactory>());

        // Действие и проверка: тик не бросает и не выдаёт счётчик (проваленный тик не читается
        // как успешный), открытая смена осталась открытой.
        var closed = await background.RunOnceAsync(ct);

        Assert.Null(closed);

        var active = await world.WorkDays.GetActiveForEmployeeOnDateAsync(employeeId, NowUtc.Date, ct);
        Assert.Single(active);
        Assert.Equal(WorkDayStatus.Active, active.Values.Single().Status);
    }
}
