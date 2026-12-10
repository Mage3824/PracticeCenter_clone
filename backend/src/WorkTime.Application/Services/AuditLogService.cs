// Единый модуль записи журнала для Application-слоя поверх IAuditLogRepository: запись идёт из
// UserService/DepartmentService и WorkTimeService, а чтение истории — из Admin-слоя.
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
namespace WorkTime.Application.Services;

/// <summary>
/// Журнал событий Application-слоя: история сущности (BR30), записи Create/Update/Delete
/// (BR23, BR29, BR31), экстренная корректировка закрытого периода (BR23.2) и ретенция записей (BR29).
/// </summary>
public class AuditLogService
{
    // Снапшот читают человек и аудит: camelCase, перечисления по имени, компактный (без пробелов),
    // кириллица без \\u-экранирования (значение лежит в БД как текст, а не как гипертекстовая разметка).
    private static readonly JsonSerializerOptions SnapshotOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // BR23.2: ключ и текст маркера экстренной корректировки внутри снапшота после правки.
    private const string EmergencyKey = "emergencyAdjustment";

    private const string EmergencyMarker = "Экстренная корректировка: период закрыт (BR23.2)";

    private readonly IAuditLogRepository _auditLogs;

    // BR29: единственная абстракция «сейчас» — метка записи и граница ретенции берутся отсюда.
    private readonly TimeProvider _time;

    /// <summary>
    /// Создаёт сервис поверх хранилища записей журнала и абстракции текущего времени.
    /// </summary>
    /// <param name="auditLogs">Хранилище записей журнала.</param>
    /// <param name="time">Абстракция «сейчас»: метка записи и граница ретенции (BR29).</param>
    /// <returns></returns>
    public AuditLogService(IAuditLogRepository auditLogs, TimeProvider time)
    {
        _auditLogs = auditLogs;
        _time = time;
    }

    // Список записей клиент не собирает: вопрос репозитория передаётся как критерий (BR30).
    /// <summary>
    /// История изменений одной сущности: кто, что, до/после, время (BR30).
    /// </summary>
    /// <param name="entityId">Сущность, историю которой читают.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Записи истории этой сущности.</returns>
    public async Task<IEnumerable<AuditLog>> GetEntityHistoryAsync(
        Guid entityId,
        CancellationToken cancellationToken)
    {
        return await _auditLogs.GetHistoryForEntityAsync(entityId, cancellationToken);
    }

    /// <summary>
    /// Пишет изменение в журнал событий с явными OldValue и NewValue (BR23, BR31).
    /// </summary>
    /// <param name="actorId">Автор изменения.</param>
    /// <param name="action">Вид изменения.</param>
    /// <param name="entityType">Название типа изменённой сущности.</param>
    /// <param name="entityId">Сущность изменения.</param>
    /// <param name="oldValue">Состояние до изменения; null для создания.</param>
    /// <param name="newValue">Состояние после изменения; null для удаления.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns></returns>
    public async Task WriteAsync(
        Guid actorId,
        AuditAction action,
        string entityType,
        Guid entityId,
        string? oldValue,
        string? newValue,
        CancellationToken cancellationToken)
    {
        var entry = new AuditLog
        {
            Id = Guid.NewGuid(),
            UserId = actorId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            OldValue = oldValue,
            NewValue = newValue,
            Timestamp = _time.GetUtcNow().UtcDateTime,
        };

        await _auditLogs.SaveAsync(entry, cancellationToken);
    }

    /// <summary>
    /// Пишет создание сущности: OldValue пуст, NewValue — JSON-снапшот состояния после создания (BR29).
    /// </summary>
    /// <param name="actorId">Автор создания.</param>
    /// <param name="entityType">Название типа созданной сущности.</param>
    /// <param name="entityId">Созданная сущность.</param>
    /// <param name="after">Состояние после создания.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <param name="isEmergency">Правка внутри закрытого периода (BR23.2): action — EmergencyAdjustment, в NewValue добавляется маркер.</param>
    /// <returns></returns>
    public async Task WriteCreateAsync(
        Guid actorId,
        string entityType,
        Guid entityId,
        object? after,
        CancellationToken cancellationToken = default,
        bool isEmergency = false)
    {
        await WriteAsync(
            actorId,
            isEmergency ? AuditAction.EmergencyAdjustment : AuditAction.Create,
            entityType,
            entityId,
            null,
            SerializeSnapshot(after, isEmergency),
            cancellationToken);
    }

    /// <summary>
    /// Пишет правку сущности: OldValue и NewValue — JSON-снапшоты состояния до и после (BR29, BR30).
    /// </summary>
    /// <param name="actorId">Автор правки.</param>
    /// <param name="entityType">Название типа изменённой сущности.</param>
    /// <param name="entityId">Изменённая сущность.</param>
    /// <param name="before">Состояние до правки.</param>
    /// <param name="after">Состояние после правки.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <param name="isEmergency">Правка внутри закрытого периода (BR23.2): action — EmergencyAdjustment, в NewValue добавляется маркер.</param>
    /// <returns></returns>
    public async Task WriteUpdateAsync(
        Guid actorId,
        string entityType,
        Guid entityId,
        object? before,
        object? after,
        CancellationToken cancellationToken = default,
        bool isEmergency = false)
    {
        await WriteAsync(
            actorId,
            isEmergency ? AuditAction.EmergencyAdjustment : AuditAction.Update,
            entityType,
            entityId,
            SerializeSnapshot(before),
            SerializeSnapshot(after, isEmergency),
            cancellationToken);
    }

    // Снапшот снимают до удаления, запись — после успешного удаления: при отказе удаления
    // журнал не должен оставить Delete для живой сущности.
    /// <summary>
    /// Пишет удаление сущности: OldValue — JSON-снапшот состояния перед удалением, NewValue пуст (BR29).
    /// </summary>
    /// <param name="actorId">Автор удаления.</param>
    /// <param name="entityType">Название типа удалённой сущности.</param>
    /// <param name="entityId">Удалённая сущность.</param>
    /// <param name="before">Состояние до удаления.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns></returns>
    public async Task WriteDeleteAsync(
        Guid actorId,
        string entityType,
        Guid entityId,
        object? before,
        CancellationToken cancellationToken = default)
    {
        await WriteAsync(
            actorId,
            AuditAction.Delete,
            entityType,
            entityId,
            SerializeSnapshot(before),
            null,
            cancellationToken);
    }

    // Журнал только дополняется: старые записи не правятся, а вычищаются по возрасту (BR29).
    /// <summary>
    /// Удаляет записи журнала старше срока хранения (BR29: 1 год по умолчанию).
    /// </summary>
    /// <param name="retentionDays">Срок хранения в днях.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>Число удалённых записей.</returns>
    public async Task<int> PurgeExpiredAsync(
        int retentionDays,
        CancellationToken cancellationToken = default)
    {
        var cutoffUtc = _time.GetUtcNow().UtcDateTime.AddDays(-retentionDays);
        return await _auditLogs.DeleteOlderThanAsync(cutoffUtc, cancellationToken);
    }

    // Компактный JSON-снапшот состояния для OldValue/NewValue: null при пустом состоянии.
    // При экстренной правке (BR23.2) кладёт строку-маркер, если вызывающий не положил свой текст.
    private static string? SerializeSnapshot(object? state, bool isEmergency = false)
    {
        if (state is null)
        {
            return null;
        }

        if (!isEmergency)
        {
            return JsonSerializer.Serialize(state, SnapshotOptions);
        }

        var snapshot = (JsonObject)JsonSerializer.SerializeToNode(state, SnapshotOptions)!;
        if (!snapshot.ContainsKey(EmergencyKey))
        {
            snapshot[EmergencyKey] = EmergencyMarker;
        }

        return snapshot.ToJsonString(SnapshotOptions);
    }
}
