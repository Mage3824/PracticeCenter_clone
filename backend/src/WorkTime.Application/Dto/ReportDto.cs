
namespace WorkTime.Application.Dto;
/// <summary>
/// Текстовый отчёт завершённого рабочего дня в форме для фронтенда (BR12, BR14).
/// </summary>
/// <returns></returns>
public class ReportDto
{
    /// <summary>Идентификатор отчёта.</summary>
    /// <returns>GUID отчёта.</returns>
    public Guid Id { get; set; }

    /// <summary>Завершённый день, который описывает этот отчёт.</summary>
    /// <returns>GUID завершённого рабочего дня.</returns>
    public Guid WorkDayId { get; set; }

    /// <summary>Текст отчёта, написанный сотрудником.</summary>
    /// <returns>Текст отчёта для показа во фронтенде.</returns>
    public string Text { get; set; } = string.Empty;

    /// <summary>Момент первой записи отчёта.</summary>
    /// <returns>Дата и время первой записи отчёта.</returns>
    public DateTime CreatedAt { get; set; }

    // BR12/BR30: заполняется только после правки (сотрудником до окончания дня либо
    // администратором после него).
    /// <summary>Момент последней правки; null, пока текст никто не правил (BR12, BR30).</summary>
    /// <returns>Дата и время последней правки или null, пока правок не было.</returns>
    public DateTime? UpdatedAt { get; set; }
}
