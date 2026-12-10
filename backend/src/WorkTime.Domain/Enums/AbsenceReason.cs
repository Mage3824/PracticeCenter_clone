namespace WorkTime.Domain.Enums;
/// <summary>
/// Почему календарный день нерабочий для сотрудника (BR25, BR27).
/// </summary>
public enum AbsenceReason
{
    /// <summary>Болезнь.</summary>
    Sick,

    /// <summary>Отпуск или отгул.</summary>
    Leave,

    /// <summary>Плановый нерабочий день.</summary>
    DayOff,

    /// <summary>Отсутствие без документированной причины.</summary>
    Absence,
}
