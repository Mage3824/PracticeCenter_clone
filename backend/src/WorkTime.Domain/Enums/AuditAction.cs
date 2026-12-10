namespace WorkTime.Domain.Enums;
/// <summary>
/// Вид изменения, фиксируемого в журнале событий (BR29, BR30).
/// </summary>
public enum AuditAction
{
    /// <summary>Сущность создана.</summary>
    Create,

    /// <summary>Сущность изменена.</summary>
    Update,

    /// <summary>Сущность удалена.</summary>
    Delete,

    /// <summary>Правка данных внутри закрытого периода по BR23.2 («Экстренная корректировка»).</summary>
    EmergencyAdjustment,
}
