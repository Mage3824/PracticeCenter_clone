// xUnit-тесты BR33: ретенция копий (BackupRetention) и фоновая служба DatabaseBackupService
// (RunOnceAsync + регистрация по окружению). Каждый [Fact] строит свой временный каталог.
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using WorkTime.Api.Background;
using WorkTime.Api.Configuration;
using WorkTime.Api.Extensions;
using WorkTime.Application.Common;

namespace WorkTime.Tests.UnitTests.Services;

public class DatabaseBackupTests
{
    // Срок хранения копий из секции WorkTime:Backup (30 дней по умолчанию).
    private const int RetentionDays = 30;

    // Расписание бэкапа: 03:00 серверного локального времени.
    private const string ScheduleTime = "03:00";

    // Каталог копий на диске создаётся тестом во временной папке и удаляется в finally.
    private static string CreateBackupDirectory() =>
        Path.Combine(Path.GetTempPath(), "worktime-backup-tests-" + Guid.NewGuid().ToString("N"));

    // Мгновенный момент UTC, который серверными локальными часами читается как заданные часы:
    // сверка расписания идёт по GetUtcNow().LocalDateTime, поэтому тесты задают локальное время.
    private static DateTimeOffset LocalInstant(DateTime localDateTime) =>
        new DateTimeOffset(DateTime.SpecifyKind(localDateTime, DateTimeKind.Unspecified), TimeZoneInfo.Local.GetUtcOffset(localDateTime));

    private static BackupSettings Settings(string path) => new BackupSettings
    {
        Enabled = true,
        Path = path,
        ScheduleTime = ScheduleTime,
        RetentionDays = RetentionDays,
        CheckIntervalMinutes = 5,
    };

    private static void WriteCopy(string directory, string fileName, DateTimeOffset lastWriteUtc)
    {
        var file = Path.Combine(directory, fileName);
        File.WriteAllText(file, "-- копия BR33");
        File.SetLastWriteTimeUtc(file, lastWriteUtc.UtcDateTime);
    }

    private static DatabaseBackupService BuildService(FixedTimeProvider time, IDatabaseBackup backup, BackupSettings settings, string contentRoot)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        services.AddScoped<IDatabaseBackup>(_ => backup);

        // Провайдер живёт до конца теста: IServiceScopeFactory нужна службе на каждый тик.
        var provider = services.BuildServiceProvider();

        return new DatabaseBackupService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(settings),
            time,
            new FakeHostEnvironment("Development", contentRoot),
            NullLogger<DatabaseBackupService>.Instance);
    }

    private static IConfiguration ConfigurationWith(string? backupEnabled)
    {
        var values = new Dictionary<string, string?>();

        if (backupEnabled is not null)
        {
            values[$"{BackupSettings.SectionName}:Enabled"] = backupEnabled;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void PurgeOldCopies_RemovesOldBackupCopiesAndKeepsFreshAndForeignFiles()
    {
        var directory = CreateBackupDirectory();

        try
        {
            Directory.CreateDirectory(directory);

            var now = LocalInstant(new DateTime(2026, 12, 1, 3, 0, 0));
            var time = new FixedTimeProvider(now);

            var oldCopy = Path.Combine(directory, "worktime-backup-20261017-030000.sql");
            var freshCopy = Path.Combine(directory, "worktime-backup-20261126-030000.sql");
            var foreignFile = Path.Combine(directory, "notes.sql");

            WriteCopy(directory, "worktime-backup-20261017-030000.sql", now.AddDays(-45));
            WriteCopy(directory, "worktime-backup-20261126-030000.sql", now.AddDays(-5));
            WriteCopy(directory, "notes.sql", now.AddDays(-45));

            var removed = BackupRetention.PurgeOldCopies(
                new DirectoryInfo(directory),
                time.GetUtcNow() - TimeSpan.FromDays(RetentionDays));

            Assert.Equal(1, removed);
            Assert.False(File.Exists(oldCopy));
            Assert.True(File.Exists(freshCopy));
            Assert.True(File.Exists(foreignFile));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void PurgeOldCopies_MissingDirectoryYieldsZeroRemoved()
    {
        var directory = CreateBackupDirectory();
        var now = LocalInstant(new DateTime(2026, 12, 1, 3, 0, 0));

        var removed = BackupRetention.PurgeOldCopies(
            new DirectoryInfo(directory),
            now - TimeSpan.FromDays(RetentionDays));

        Assert.Equal(0, removed);
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public async Task RunOnceAsync_BeforeSchedule_DumpsNothing()
    {
        var directory = CreateBackupDirectory();

        try
        {
            Directory.CreateDirectory(directory);

            var time = new FixedTimeProvider(LocalInstant(new DateTime(2026, 12, 1, 2, 59, 0)));
            var backup = new FakeDatabaseBackup(Path.Combine(directory, "worktime-backup-20261201-025900.sql"));
            var service = BuildService(time, backup, Settings(directory), directory);

            var path = await service.RunOnceAsync(CancellationToken.None);

            Assert.Null(path);
            Assert.Equal(0, backup.Calls);
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task RunOnceAsync_AfterSchedule_DumpsExactlyOncePerDay()
    {
        var directory = CreateBackupDirectory();
        var copyPath = Path.Combine(directory, "worktime-backup-20261201-030500.sql");

        try
        {
            Directory.CreateDirectory(directory);

            var time = new FixedTimeProvider(LocalInstant(new DateTime(2026, 12, 1, 3, 5, 0)));
            var backup = new FakeDatabaseBackup(copyPath);
            var service = BuildService(time, backup, Settings(directory), directory);

            Assert.Equal(copyPath, await service.RunOnceAsync(CancellationToken.None));
            Assert.Equal(1, backup.Calls);

            Assert.Null(await service.RunOnceAsync(CancellationToken.None));
            Assert.Equal(1, backup.Calls);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task RunOnceAsync_NextDayAfterSchedule_DumpsAgain()
    {
        var directory = CreateBackupDirectory();

        try
        {
            Directory.CreateDirectory(directory);

            var time = new FixedTimeProvider(LocalInstant(new DateTime(2026, 12, 1, 3, 5, 0)));
            var backup = new FakeDatabaseBackup(Path.Combine(directory, "worktime-backup-20261201-030500.sql"));
            var service = BuildService(time, backup, Settings(directory), directory);

            await service.RunOnceAsync(CancellationToken.None);

            time.SetUtcNow(LocalInstant(new DateTime(2026, 12, 2, 3, 5, 0)));

            Assert.NotNull(await service.RunOnceAsync(CancellationToken.None));
            Assert.Equal(2, backup.Calls);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task RunOnceAsync_SqliteNullProviderDoesNotThrowButPurgesOldCopies()
    {
        var directory = CreateBackupDirectory();

        try
        {
            Directory.CreateDirectory(directory);

            var now = LocalInstant(new DateTime(2026, 12, 1, 3, 5, 0));
            var time = new FixedTimeProvider(now);

            var oldCopy = Path.Combine(directory, "worktime-backup-20261017-030500.sql");
            WriteCopy(directory, "worktime-backup-20261017-030500.sql", now.AddDays(-45));

            var backup = new FakeDatabaseBackup(null);
            var service = BuildService(time, backup, Settings(directory), directory);

            Assert.Null(await service.RunOnceAsync(CancellationToken.None));
            Assert.Equal(1, backup.Calls);
            Assert.False(File.Exists(oldCopy));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task RunOnceAsync_BackupFailurePropagatesToCallerForLogging()
    {
        var directory = CreateBackupDirectory();

        try
        {
            Directory.CreateDirectory(directory);

            var time = new FixedTimeProvider(LocalInstant(new DateTime(2026, 12, 1, 3, 5, 0)));
            var backup = new FakeDatabaseBackup(null) { Failure = new InvalidOperationException("MySQL отказал при дампе") };
            var service = BuildService(time, backup, Settings(directory), directory);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunOnceAsync(CancellationToken.None));
            Assert.Equal(1, backup.Calls);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    // Контейнер как у хоста: конфигурация, время, окружение и журнал — фоновые службы резолвятся.
    private static List<IHostedService> ResolveHostedServices(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var services = new ServiceCollection();

        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(LocalInstant(new DateTime(2026, 12, 1, 3, 5, 0))));
        services.AddSingleton<IHostEnvironment>(environment);
        services.AddLogging();
        services.AddWorkTimeBackgroundServices(environment, configuration);

        using var provider = services.BuildServiceProvider();

        return provider.GetServices<IHostedService>().ToList();
    }

    [Fact]
    public void AddWorkTimeBackgroundServices_TestingRegistersNoHostedServices()
    {
        var hosted = ResolveHostedServices(
            new FakeHostEnvironment("Testing", CreateBackupDirectory()),
            ConfigurationWith(null));

        Assert.Empty(hosted);
        Assert.DoesNotContain(hosted, service => service is DatabaseBackupService);
    }

    [Fact]
    public void AddWorkTimeBackgroundServices_OutsideTestingRegistersBackupWhenEnabled()
    {
        var hosted = ResolveHostedServices(
            new FakeHostEnvironment("Development", CreateBackupDirectory()),
            ConfigurationWith("true"));

        Assert.Equal(3, hosted.Count);
        Assert.Contains(hosted, service => service is DatabaseBackupService);
    }

    [Fact]
    public void AddWorkTimeBackgroundServices_DisabledBackupNotRegistered()
    {
        var hosted = ResolveHostedServices(
            new FakeHostEnvironment("Development", CreateBackupDirectory()),
            ConfigurationWith("false"));

        Assert.Equal(2, hosted.Count);
        Assert.DoesNotContain(hosted, service => service is DatabaseBackupService);
    }
}