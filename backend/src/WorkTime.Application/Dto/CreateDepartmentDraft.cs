namespace WorkTime.Application.Dto;
/// <summary>
/// Поля нового подразделения из тела запроса административного API.
/// </summary>
public class CreateDepartmentDraft
{
    /// <summary>Имя подразделения; null или пустое — ошибка FIELD_MISSING, а не значение по умолчанию.</summary>
    public string? Name { get; set; }

    /// <summary>Родительский узел дерева; null создаёт подразделение верхнего уровня.</summary>
    public Guid? ParentId { get; set; }
}
