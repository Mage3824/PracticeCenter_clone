namespace WorkTime.Domain.Exceptions;
/// <summary>
/// Сущность, которую запросил вызывающий, не существует (путь 404).
/// </summary>
/// <returns></returns>
public class EntityNotFoundException : Exception
{

    /// <summary>
    /// Создаёт ошибку «не найдено» с указанием запрошенной сущности.
    /// </summary>
    /// <param name="entityId">Искомый идентификатор.</param>
    /// <param name="entityType">Название искомого типа сущности.</param>
    /// <returns></returns>
    public EntityNotFoundException(Guid entityId, string entityType)
        : base($"Не найдено: сущность типа «{entityType}» с идентификатором «{entityId}».")
    {
        this.EntityId = entityId;
        this.EntityType = entityType;
    }

    /// <summary>Искомый идентификатор.</summary>
    /// <returns></returns>
    public Guid EntityId { get; set; }

    /// <summary>Название искомого типа сущности.</summary>
    /// <returns></returns>
    public string EntityType { get; set; }
}
