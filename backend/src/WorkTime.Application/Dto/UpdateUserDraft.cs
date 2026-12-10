namespace WorkTime.Application.Dto;
/// <summary>
/// Частичная правка аккаунта: поле, пропущенное запросом, сохраняет прежнее значение.
/// </summary>
public class UpdateUserDraft
{
    /// <summary>Новое имя роли; null означает «оставить роль как есть».</summary>
    public string? Role { get; set; }

    /// <summary>Новое состояние доступа; null означает «оставить доступ как есть» (BR24).</summary>
    public bool? IsActive { get; set; }

    /// <summary>Новое подразделение; null означает «оставить подразделение как есть».</summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>Новое отображаемое имя; null означает «оставить имя как есть».</summary>
    public string? FullName { get; set; }
}
