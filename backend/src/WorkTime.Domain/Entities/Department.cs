namespace WorkTime.Domain.Entities;

/// <summary>
/// Узел дерева подразделений; по нему группируют таблицы отчётов и расчётные периоды
/// (BR16, BR19, BR23.1).
/// </summary>
public class Department
{
    /// <summary>Идентификатор подразделения.</summary>
    /// <returns>Идентификатор, на который ссылаются учётные записи, закрытия периодов и дочерние подразделения.</returns>
    public Guid Id { get; set; }

    /// <summary>Название подразделения.</summary>
    /// <returns>Название, показываемое в дереве подразделений и в заголовках отчётов.</returns>
    public string Name { get; set; } = string.Empty;

    /// <summary>Родительский узел дерева.</summary>
    /// <returns>Идентификатор родительского узла или null для подразделения верхнего уровня.</returns>
    public Guid? ParentId { get; set; }
}
