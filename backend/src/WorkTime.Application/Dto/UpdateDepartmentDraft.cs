namespace WorkTime.Application.Dto;
/// <summary>
/// Частичная правка подразделения: поле, пропущенное запросом, сохраняет прежнее значение.
/// </summary>
/// <returns></returns>
public class UpdateDepartmentDraft
{
    /// <summary>Новое имя подразделения; null означает «оставить имя как есть».</summary>
    /// <returns>Новое имя подразделения или null, когда имя остаётся прежним.</returns>
    public string? Name { get; set; }

    /// <summary>Новый родительский узел; null означает «оставить положение в дереве как есть».</summary>
    /// <returns>GUID родительского узла или null, когда положение в дереве остаётся прежним.</returns>
    public Guid? ParentId { get; set; }
}
