
using WorkTime.Domain.Enums;
namespace WorkTime.Application.Dto;
/// <summary>
/// Статус отсутствия сотрудника за один календарный день в форме для фронтенда (BR25, BR26, BR27).
/// </summary>
/// <returns></returns>
public class AbsenceDto
{
    /// <summary>Идентификатор записи статуса.</summary>
    /// <returns>GUID записи статуса.</returns>
    public Guid Id { get; set; }

    /// <summary>Сотрудник, чей день помечен нерабочим.</summary>
    /// <returns>GUID сотрудника из записи статуса.</returns>
    public Guid UserId { get; set; }

    /// <summary>Календарная дата, которую покрывает статус.</summary>
    /// <returns>Календарная дата записи статуса.</returns>
    public DateTime Date { get; set; }

    /// <summary>Причина, по которой день нерабочий.</summary>
    /// <returns>Значение причины из AbsenceReason.</returns>
    public AbsenceReason Reason { get; set; }

    // BR25: статус ставит администратор или руководитель.
    /// <summary>Автор статуса, указан в подсказке BR27; null для унаследованных записей.</summary>
    /// <returns>GUID автора статуса; null, когда автор неизвестен.</returns>
    public Guid? CreatedByUserId { get; set; }
}
