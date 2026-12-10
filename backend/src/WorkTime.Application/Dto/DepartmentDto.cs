
namespace WorkTime.Application.Dto;
/// <summary>
/// Узел подразделения в форме для фронтенда; форма дерева важна, потому что расчётные
/// периоды настраиваются по подразделениям (BR23.1).
/// </summary>
/// <returns></returns>
public class DepartmentDto
{
    /// <summary>Идентификатор подразделения.</summary>
    /// <returns>GUID подразделения.</returns>
    public Guid Id { get; set; }

    /// <summary>Имя, показываемое в дереве.</summary>
    /// <returns>Текст имени подразделения для дерева.</returns>
    public string Name { get; set; } = string.Empty;

    /// <summary>Родительский узел; null для подразделения верхнего уровня.</summary>
    /// <returns>GUID родительского узла или null для подразделения верхнего уровня.</returns>
    public Guid? ParentId { get; set; }
}
