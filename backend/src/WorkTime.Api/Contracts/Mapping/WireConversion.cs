using WorkTime.Application.Dto;
using WorkTime.Domain.Entities;

namespace WorkTime.Api.Contracts.Mapping;

/// <summary>Перевод DTO и доменных сущностей в проводные формы: только переименование и форматирование того, что решил Application-слой.</summary>
public class WireConversion
{
    /// <summary>Результат входа в проводную форму; токен и срок добавляются только при успешном входе, задача капчи — только когда её выдал сервис.</summary>
    /// <param name="result">Результат входа из Application-слоя.</param>
    /// <param name="accessToken">Выданный токен; пустой при неуспешном входе.</param>
    /// <param name="expiresIn">Срок жизни токена в секундах.</param>
    /// <param name="captchaId">Идентификатор выданной задачи капчи (BR36); отсутствует, когда задача не выдана.</param>
    /// <param name="captchaImage">Векторное изображение выданной задачи капчи (BR36); отсутствует, когда задача не выдана.</param>
    /// <returns>Проводная форма ответа входа; токен и срок заполняются только при успехе.</returns>
    public static LoginWire FromAuthResult(
        AuthResult result,
        string? accessToken,
        long expiresIn,
        string? captchaId,
        string? captchaImage)
    {
        var wire = new LoginWire();
        wire.IsSuccess = result.IsSuccess;
        wire.RequiresCaptcha = result.RequiresCaptcha;
        wire.IsLocked = result.IsLocked;
        wire.Message = result.Message;
        wire.LockedUntil = WireFormats.FormatTimestamp(result.LockedUntil);
        wire.CaptchaId = captchaId;
        wire.CaptchaImage = captchaImage;

        if (result.IsSuccess)
        {
            wire.AccessToken = accessToken;
            wire.ExpiresIn = expiresIn;
        }

        return wire;
    }

    /// <summary>Доменный рабочий день в проводную форму: те же поля, DTO существует только для взгляда фронтенда.</summary>
    /// <param name="workDay">Доменный рабочий день.</param>
    /// <returns>Проводная форма рабочего дня с теми же полями.</returns>
    public static WorkDayWire FromWorkDay(WorkDay workDay)
    {
        var wire = new WorkDayWire();
        wire.Id = workDay.Id;
        wire.UserId = workDay.UserId;
        wire.Date = WireFormats.FormatDate(workDay.Date);
        wire.StartTime = WireFormats.FormatTimeOfDay(workDay.StartTime);
        wire.EndTime = WireFormats.FormatTimeOfDay(workDay.EndTime);
        wire.Status = workDay.Status.ToString();
        wire.CountedInReports = workDay.CountedInReports;
        wire.IsBreakLimitExceeded = workDay.IsBreakLimitExceeded;
        return wire;
    }

    /// <summary>Доменный перерыв в проводную форму.</summary>
    /// <param name="workBreak">Доменный перерыв.</param>
    /// <returns>Проводная форма перерыва.</returns>
    public static BreakWire FromBreak(Break workBreak)
    {
        var wire = new BreakWire();
        wire.Id = workBreak.Id;
        wire.WorkDayId = workBreak.WorkDayId;
        wire.StartTime = WireFormats.FormatTimeOfDay(workBreak.StartTime);
        wire.EndTime = WireFormats.FormatTimeOfDay(workBreak.EndTime);
        wire.DurationMinutes = WireFormats.GetMinutesOfDuration(workBreak.Duration);
        wire.CountedInReports = workBreak.CountedInReports;
        return wire;
    }

    /// <summary>Доменный текст отчёта в проводную форму.</summary>
    /// <param name="report">Доменный текст отчёта.</param>
    /// <returns>Проводная форма отчёта.</returns>
    public static ReportWire FromReport(Report report)
    {
        var wire = new ReportWire();
        wire.Id = report.Id;
        wire.WorkDayId = report.WorkDayId;
        wire.Text = report.Text;
        wire.CreatedAt = WireFormats.FormatTimestamp(report.CreatedAt);
        wire.UpdatedAt = WireFormats.FormatTimestamp(report.UpdatedAt);
        return wire;
    }

    /// <summary>Доменный статус отсутствия в проводную форму.</summary>
    /// <param name="absence">Доменный статус отсутствия.</param>
    /// <returns>Проводная форма статуса отсутствия.</returns>
    public static AbsenceWire FromAbsence(Absence absence)
    {
        var wire = new AbsenceWire();
        wire.Id = absence.Id;
        wire.UserId = absence.UserId;
        wire.Date = WireFormats.FormatDate(absence.Date);
        wire.Reason = absence.Reason.ToString();
        wire.CreatedByUserId = WireFormats.FormatGuid(absence.CreatedByUserId);
        return wire;
    }

    private static AuditLogWire FromAuditLog(AuditLog auditLog)
    {
        var wire = new AuditLogWire();
        wire.Id = auditLog.Id;
        wire.UserId = auditLog.UserId;
        wire.Action = auditLog.Action.ToString();
        wire.EntityType = auditLog.EntityType;
        wire.EntityId = auditLog.EntityId;
        wire.OldValue = auditLog.OldValue;
        wire.NewValue = auditLog.NewValue;
        wire.Timestamp = WireFormats.FormatTimestamp(auditLog.Timestamp);
        return wire;
    }

    /// <summary>Записи журнала событий списком в проводную форму.</summary>
    /// <param name="logs">Доменные записи журнала событий.</param>
    /// <returns>Массив проводных форм записей журнала событий.</returns>
    public static AuditLogWire[] FromAuditLogs(IEnumerable<AuditLog> logs)
    {
        var result = new List<AuditLogWire>();
        foreach (var log in logs)
        {
            result.Add(FromAuditLog(log));
        }

        return result.ToArray();
    }

    /// <summary>Дневный свод из Application-слоя в проводную форму.</summary>
    /// <param name="report">Дневный свод из Application-слоя.</param>
    /// <returns>Проводная форма дневного свода.</returns>
    public static DailyReportWire FromDailyReport(DailyReport report)
    {
        var wire = new DailyReportWire();
        wire.StartTime = WireFormats.FormatTimeOfDay(report.StartTime);
        wire.EndTime = WireFormats.FormatTimeOfDay(report.EndTime);
        wire.TotalMinutes = WireFormats.GetMinutesOfSpan(report.TotalHours);

        foreach (var reportBreak in report.Breaks)
        {
            var breakWire = new ReportBreakWire();
            breakWire.StartTime = WireFormats.FormatTimeOfDay(reportBreak.StartTime);
            breakWire.EndTime = WireFormats.FormatTimeOfDay(reportBreak.EndTime);
            wire.Breaks.Add(breakWire);
        }

        return wire;
    }

    /// <summary>Месячные сводки списком в проводную форму; разреженные дни остаются разреженными (BR15, BR26, BR5).</summary>
    /// <param name="reports">Месячные сводки из Application-слоя.</param>
    /// <returns>Массив проводных форм месячных сводок в том же порядке.</returns>
    public static MonthlyReportWire[] FromMonthlyReports(IEnumerable<MonthlyReport> reports)
    {
        var result = new List<MonthlyReportWire>();

        foreach (var report in reports)
        {
            var wire = new MonthlyReportWire();
            wire.EmployeeName = report.EmployeeName;
            wire.TotalMinutes = WireFormats.GetMinutesOfSpan(report.TotalHours);

            foreach (var entry in report.HoursByDay)
            {
                wire.HoursByDay[WireFormats.FormatDate(entry.Key)] = WireFormats.GetMinutesOfSpan(entry.Value);
            }

            foreach (var day in report.AbsenceDays)
            {
                wire.AbsenceDays.Add(WireFormats.FormatDate(day));
            }

            result.Add(wire);
        }

        return result.ToArray();
    }
}
