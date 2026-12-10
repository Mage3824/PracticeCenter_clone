// xUnit-тесты для PeriodClosureService (src/WorkTime.Application/Services/PeriodClosureService.cs):
// покрытие логики, перенесённой из AdminController: BR23.1 (закрытие периода), BR23.2 (вскрытие с причиной), BR29/BR30.
using WorkTime.Application.Services;
namespace WorkTime.Tests.UnitTests.Services;

public class PeriodClosureServiceTests
{
    [Fact]
    public async Task ClosePeriodAsync_OpenPeriod_SetsClosedAndLogsAudit()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), new InMemoryUserRepository());

        var actorId = Guid.NewGuid();
        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure
            {
                Id = closureId,
                DepartmentId = Guid.NewGuid(),
                Year = 2024,
                Month = 3,
                IsClosed = false,
            },
            ct);

        // Действие
        var closed = await service.ClosePeriodAsync(closureId, actorId, ct);

        // Проверка
        Assert.True(closed.IsClosed);
        Assert.Equal(actorId, closed.ClosedBy);
        Assert.True(closed.ClosedAt != null);

        var stored = await periodClosures.GetByIdAsync(closureId, ct);
        Assert.True(stored != null && stored.IsClosed);

        var history = new List<AuditLog>(await auditLogs.GetHistoryForEntityAsync(closureId, ct));
        Assert.Single(history);
        Assert.True(history[0].Action == AuditAction.Update);
        Assert.Equal("PeriodClosure", history[0].EntityType);
        Assert.Equal(actorId, history[0].UserId);
        // 4.1: old/new — JSON-снапшот состояния периода вместо текстовой сводки (BR23.1).
        Assert.Contains("\"isClosed\":true", (history[0].NewValue ?? string.Empty));
        Assert.Contains("\"isClosed\":false", (history[0].OldValue ?? string.Empty));
    }

    [Fact]
    public async Task ReopenPeriodAsync_ClosedPeriod_StoresReasonAndLogsEmergencyCorrection()
    {
        // Подготовка
        var ct = CancellationToken.None;

        var periodClosures = new InMemoryPeriodClosureRepository();
        var auditLogs = new InMemoryAuditLogRepository();
        var service = new PeriodClosureService(periodClosures, new AuditLogService(auditLogs, TimeProvider.System), new InMemoryUserRepository());

        var actorId = Guid.NewGuid();
        var closureId = Guid.NewGuid();
        await periodClosures.SaveAsync(
            new PeriodClosure
            {
                Id = closureId,
                DepartmentId = Guid.NewGuid(),
                Year = 2024,
                Month = 3,
                IsClosed = true,
                ClosedAt = DateTime.UtcNow,
                ClosedBy = actorId,
            },
            ct);

        // Действие
        var reopened = await service.ReopenPeriodAsync(closureId, "act #42", actorId, ct);

        // Проверка
        Assert.False(reopened.IsClosed);
        Assert.Equal("act #42", reopened.ReopenReason);
        Assert.Equal(actorId, reopened.ReopenedByUserId);

        var history = new List<AuditLog>(await auditLogs.GetHistoryForEntityAsync(closureId, ct));
        Assert.Single(history);
        // 4.2: BR23.2 — поле действия журнала при вскрытии закрытого периода, а не Update.
        Assert.Equal(AuditAction.EmergencyAdjustment, history[0].Action);
        Assert.Contains("Экстренная корректировка", history[0].NewValue ?? string.Empty);
        Assert.Contains("act #42", history[0].NewValue ?? string.Empty);

        // Пустая причина — 400 раньше, чем проверка существования периода.
        var ex = await Assert.ThrowsAsync<ArgumentException>(async () =>
            await service.ReopenPeriodAsync(Guid.NewGuid(), " ", Guid.NewGuid(), ct));
        Assert.Equal("FIELD_MISSING", ex.ParamName);
    }
}
