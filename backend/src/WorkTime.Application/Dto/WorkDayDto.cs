// Через этот тип логика репозиториев и сервисов недостижима: DTO держит только
// скалярные значения и не ссылается на домен.

using WorkTime.Domain.Enums;
namespace WorkTime.Application.Dto;
/// <summary>
/// Рабочий день в форме DTO — плоское зеркало доменной сущности для фронтенда.
/// </summary>
public class WorkDayDto
{
    /// <summary>Идентификатор дня.</summary>
    /// <returns>GUID идентификатора рабочего дня.</returns>
    public Guid Id { get; set; }

    /// <summary>Владелец дня.</summary>
    /// <returns>GUID идентификатора пользователя-владельца.</returns>
    public Guid UserId { get; set; }

    /// <summary>Календарная дата дня.</summary>
    /// <returns>Дата рабочего дня.</returns>
    public DateTime Date { get; set; }

    /// <summary>Момент, когда сотрудник открыл смену.</summary>
    /// <returns>Время начала смены внутри суток.</returns>
    public TimeSpan StartTime { get; set; }

    /// <summary>Время окончания смены; не задано, пока день открыт (BR2, BR15).</summary>
    /// <returns>Время окончания смены или пустое значение, пока день открыт.</returns>
    public TimeSpan? EndTime { get; set; }

    /// <summary>Состояние дня: открыт, закрыт сотрудником или закрыт системой.</summary>
    /// <returns>Значение состояния дня из WorkDayStatus.</returns>
    public WorkDayStatus Status { get; set; }

    /// <summary>Учёт дня в отчётах; не учитывается, если отработано менее 15 минут (BR5).</summary>
    /// <returns>Значение флага учёта дня в отчётах.</returns>
    public bool CountedInReports { get; set; } = true;

    /// <summary>Флаг превышения лимита перерывов: суммарные перерывы дня больше 4 часов; это уведомление, не отказ (BR9).</summary>
    /// <returns>Значение флага превышения лимита перерывов.</returns>
    public bool IsBreakLimitExceeded { get; set; }
}
