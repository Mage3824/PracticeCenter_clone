// Только для тестов: не входит в поставку. Реализация IAuditLogRepository на словарях в памяти.
// Записи адресуются своим Id и читаются обратно по сущности, которую они изменили (BR30).
using WorkTime.Application.Interfaces;

namespace WorkTime.Tests.UnitTests.Fakes;

public class InMemoryAuditLogRepository : IAuditLogRepository
{
    private readonly Dictionary<Guid, AuditLog> _auditLogs = new();

    public Task<AuditLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        _auditLogs.TryGetValue(id, out var auditLog);
        return Task.FromResult(auditLog);
    }

    // Запрашиваемые Id берутся из ключей "ids"; отсутствующие Id в результат не попадают.
    public Task<Dictionary<Guid, AuditLog>> GetAllByIdsAsync(Dictionary<Guid, Guid> ids, CancellationToken cancellationToken)
    {
        var result = new Dictionary<Guid, AuditLog>();

        foreach (var id in ids.Keys)
        {
            _auditLogs.TryGetValue(id, out var auditLog);
            if (auditLog != null)
            {
                result[auditLog.Id] = auditLog;
            }
        }

        return Task.FromResult(result);
    }

    // BR30/BR29: записи об одной сущности, чтобы сервис мог доказать, что действие
    // записано в журнал (BR3 «автозавершение»), не получая Id записей.
    public async Task<IEnumerable<AuditLog>> GetHistoryForEntityAsync(Guid entityId, CancellationToken cancellationToken)
    {
        var result = new List<AuditLog>();

        foreach (var entry in _auditLogs)
        {
            if (entry.Value.EntityId == entityId)
            {
                result.Add(entry.Value);
            }
        }

        return result;
    }

    public Task SaveAsync(AuditLog auditLog, CancellationToken cancellationToken)
    {
        _auditLogs[auditLog.Id] = auditLog;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        _auditLogs.Remove(id);
        return Task.CompletedTask;
    }

    // BR29: удаляет записи старше cutoffUtc и возвращает их число.
    public Task<int> DeleteOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken)
    {
        var expired = new List<Guid>();

        foreach (var entry in _auditLogs)
        {
            if (entry.Value.Timestamp < cutoffUtc)
            {
                expired.Add(entry.Key);
            }
        }

        foreach (var id in expired)
        {
            _auditLogs.Remove(id);
        }

        return Task.FromResult(expired.Count);
    }}
