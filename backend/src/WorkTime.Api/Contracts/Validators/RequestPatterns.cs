namespace WorkTime.Api.Contracts.Validators;

/// <summary>Синтаксические регулярки: проверяют форму, которую присылает клиент, и никогда — бизнес-правило.</summary>
public static class RequestPatterns
{
    /// <summary>Форма календарной даты «YYYY-MM-DD».</summary>
    internal const string DatePattern = @"^\d{4}-\d{2}-\d{2}$";

    /// <summary>Форма времени суток «HH:mm» в 24-часовом диапазоне.</summary>
    internal const string TimeOfDayPattern = @"^([01]\d|2[0-3]):[0-5]\d$";

    /// <summary>Текст подсказки для неверной даты.</summary>
    internal const string DateErrorMessage = "Поле должно быть датой в форме YYYY-MM-DD.";

    /// <summary>Текст подсказки для неверного времени суток.</summary>
    internal const string TimeOfDayErrorMessage = "Поле должно быть временем суток в форме HH:mm.";
}
