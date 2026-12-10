
namespace WorkTime.Domain.Rules;
/// <summary>
/// Бизнес-константы, общие для сервисов и валидаторов; они держат числовые пороги правил
/// (BR5, BR8, BR9, BR35, BR36) вместо разбросанных литералов.
/// </summary>
public static class WorkTimeRules
{

    /// <summary>Неудачные попытки за день, после которых учётная запись блокируется до конца дня (BR35).</summary>
    public const int MaxFailedAttempts = 10;

    /// <summary>Неверные пароли, после которых каждая следующая попытка требует капчу (BR36).</summary>
    public const int CaptchaThreshold = 2;

    /// <summary>Минимальное отработанное время, при котором день вообще попадает в отчёты (BR5).</summary>
    public static readonly TimeSpan MinDayDuration = TimeSpan.FromMinutes(15);

    /// <summary>Перерыв короче этого времени не считается и не сохраняется в отчётах (BR8).</summary>
    public static readonly TimeSpan MinBreakDuration = TimeSpan.FromMinutes(5);

    /// <summary>Лимит суммарного времени перерывов за день; превышение помечает день, а не отвергает перерыв (BR9).</summary>
    public static readonly TimeSpan MaxBreakDuration = TimeSpan.FromHours(4);
}
