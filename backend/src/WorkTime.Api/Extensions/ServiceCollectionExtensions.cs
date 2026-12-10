// Разводка контейнера: репозитории и сервисы — по одному экземпляру на скоуп запроса, чтобы
// сервис не резолвил репозиторий чужой области; синглтоны — в BuilderExtensions и ActivityTrackingExtensions.
using Microsoft.Extensions.Options;
using WorkTime.Api.Configuration;
using WorkTime.Api.Middleware;
using WorkTime.Api.Security;
using WorkTime.Application.Common;
using WorkTime.Application.Interfaces;
using WorkTime.Application.Services;
using WorkTime.Infrastructure.Persistence;
using WorkTime.Infrastructure.Persistence.Backup;
using WorkTime.Infrastructure.Persistence.Repositories;

namespace WorkTime.Api.Extensions;

/// <summary>Регистрация репозиториев и бизнес-сервисов контейнера — все в скоупе запроса.</summary>
public static class ServiceCollectionExtensions
{
    // BR36: срок жизни проверочного кода по умолчанию, если WorkTime:Captcha:TtlMinutes не задан.
    private const int DefaultCaptchaTtlMinutes = 5;

    /// <summary>Регистрирует девять EF-репозиториев поверх ApplicationDbContext; интерфейс остаётся в скоупе запроса (аудит 6.1).</summary>
    /// <param name="services">Контейнер описаний сервисов.</param>
    /// <returns>Коллекция описаний сервисов с девятью EF-репозиториями поверх ApplicationDbContext.</returns>
    public static IServiceCollection AddWorkTimeRepositories(this IServiceCollection services)
    {
        services.AddScoped<IUserRepository, EfUserRepository>();
        services.AddScoped<IDepartmentRepository, EfDepartmentRepository>();
        services.AddScoped<IWorkDayRepository, EfWorkDayRepository>();
        services.AddScoped<IBreakRepository, EfBreakRepository>();
        services.AddScoped<IReportRepository, EfReportRepository>();
        services.AddScoped<ICommentRepository, EfCommentRepository>();
        services.AddScoped<IAbsenceRepository, EfAbsenceRepository>();
        services.AddScoped<IAuditLogRepository, EfAuditLogRepository>();
        services.AddScoped<IPeriodClosureRepository, EfPeriodClosureRepository>();

        return services;
    }

    /// <summary>Регистрирует бизнес-сервисы, TokenService и контекст запроса; все — в скоупе запроса, как в исходной композиции.</summary>
    /// <param name="services">Контейнер описаний сервисов.</param>
    /// <returns>Коллекция описаний сервисов с бизнес-сервисами, TokenService и контекстом запроса.</returns>
    public static IServiceCollection AddWorkTimeServices(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<WorkTimeService>();
        services.AddScoped<BreakService>();
        services.AddScoped<ReportService>();
        services.AddScoped<ReportSearchService>();
        services.AddScoped<AttendanceSummaryService>();
        services.AddScoped<AbsenceService>();
        services.AddScoped<UserService>();
        services.AddScoped<DepartmentService>();

        // AuditLogService оборачивает IAuditLogRepository (чтение BR30, записи BR23/BR31);
        // PeriodClosureService владеет правилами закрытия периода и пишет записи через него.
        services.AddScoped<AuditLogService>();
        services.AddScoped<PeriodClosureService>();

        // TokenService выпускает JWT успешного входа; читает тот же синглтон настроек.
        services.AddScoped<TokenService>();

        // BR36: хранилище проверочного кода — синглтон в памяти: код переживает запрос и
        // гасится при любой проверке; срок жизни из WorkTime:Captcha:TtlMinutes (5 минут).
        services.AddSingleton<ICaptchaStore>(provider => new CaptchaStore(
            provider.GetRequiredService<TimeProvider>(),
            TimeSpan.FromMinutes(Math.Max(1, provider.GetRequiredService<IConfiguration>()
                .GetValue("WorkTime:Captcha:TtlMinutes", DefaultCaptchaTtlMinutes)))));

        // Контроллерам нужен контекст запроса (его сигнал остановки и клейма) без неявных
        // параметров фреймворка, поэтому доступ к нему зарегистрирован как сервис.
        services.AddHttpContextAccessor();
        services.AddScoped<RequestContextProvider>();

        // ActorContext: значение кладёт ActorResolutionMiddleware в скоуп запроса, фабрика
        // отдаёт его контроллеру; свойства заполняются при создании, а не правкой экземпляра.
        services.AddScoped<ActorContext>(provider =>
        {
            var httpContext = provider.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var resolved = httpContext != null ? httpContext.Items[ActorResolutionMiddleware.ContextKey] as ActorContext : null;
            if (resolved == null)
            {
                throw new InvalidOperationException("Вызывающий запроса не разрешён: ActorResolutionMiddleware не выполнен.");
            }

            return resolved;
        });

        // BR33: копия базы — в скоупе запроса, потому что реализация держит ApplicationDbContext
        // (фоновая служба резолвит его через CreateScope на тик); каталог копий берётся из WorkTime:Backup.
        services.AddScoped<IDatabaseBackup>(provider => new MySqlDatabaseBackup(
            provider.GetRequiredService<ApplicationDbContext>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IOptions<BackupSettings>>().Value.ResolveBackupDirectory(
                provider.GetRequiredService<IHostEnvironment>())));

        return services;
    }
}
