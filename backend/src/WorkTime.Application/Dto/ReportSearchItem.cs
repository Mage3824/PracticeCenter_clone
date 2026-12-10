
namespace WorkTime.Application.Dto;
/// <summary>
/// Строка результата поиска по текстам отчётов.
/// </summary>
/// <returns></returns>
public class ReportSearchItem
{
    /// <summary>
    /// Идентификатор отчёта.
    /// </summary>
    /// <returns>GUID найденного отчёта.</returns>
    public Guid Id { get; set; }

    /// <summary>
    /// Идентификатор рабочего дня отчёта.
    /// </summary>
    /// <returns>GUID рабочего дня, за который написан отчёт.</returns>
    public Guid WorkDayId { get; set; }

    /// <summary>
    /// Идентификатор сотрудника отчёта.
    /// </summary>
    /// <returns>GUID сотрудника, написавшего отчёт.</returns>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// Отображаемое имя сотрудника.
    /// </summary>
    /// <returns>Текст имени для показа в интерфейсе; пустая строка, если имя не заполнено.</returns>
    public string EmployeeName { get; set; } = string.Empty;

    /// <summary>
    /// Идентификатор подразделения сотрудника.
    /// </summary>
    /// <returns>GUID подразделения сотрудника.</returns>
    public Guid DepartmentId { get; set; }

    /// <summary>
    /// Календарная дата рабочего дня.
    /// </summary>
    /// <returns>Дата рабочего дня, к которому относится отчёт.</returns>
    public DateTime Date { get; set; }

    /// <summary>
    /// Текст отчёта.
    /// </summary>
    /// <returns>Найденный текст отчёта для показа во фронтенде.</returns>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Момент первой записи отчёта.
    /// </summary>
    /// <returns>Дата и время первой записи отчёта.</returns>
    public DateTime CreatedAt { get; set; }
}
