
using WorkTime.Application.Dto;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Enums;
namespace WorkTime.Application.Services;
/// <summary>Единственный источник правды о присутствии, отработанном времени и итогах перерывов (внутренняя задача №3).</summary>
public sealed class AttendanceSummaryService
{
    private readonly IUserRepository _users;
    private readonly IWorkDayRepository _days;
    private readonly IBreakRepository _breaks;
    private readonly IAbsenceRepository _absences;

    /// <summary>
    /// Сервис сводки посещаемости за день.
    /// </summary>
    /// <param name="users">Репозиторий учётных записей.</param>
    /// <param name="days">Репозиторий рабочих дней.</param>
    /// <param name="breaks">Репозиторий перерывов.</param>
    /// <param name="absences">Репозиторий статусов отсутствия.</param>
    /// <returns></returns>
    public AttendanceSummaryService(IUserRepository users, IWorkDayRepository days,
        IBreakRepository breaks, IAbsenceRepository absences)
    {
        _users = users;
        _days = days;
        _breaks = breaks;
        _absences = absences;
    }

    /// <summary>
    /// Строки посещаемости за день для подразделения.
    /// </summary>
    /// <param name="day">Календарная дата свода.</param>
    /// <param name="departmentId">Подразделение, чьи сотрудники попадают в сводку; Guid.Empty — без фильтра.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Строки посещаемости по сотрудникам подразделения.</returns>
    public async Task<List<AttendanceRowDto>> GetSummaryAsync(
        DateTime day, Guid departmentId, CancellationToken cancellationToken)
    {
        day = day.Date;
        var users = await _users.GetActiveEmployeesInDepartmentAsync(departmentId, cancellationToken);
        var absences = (await _absences.GetByDateRangeAsync(day, day, cancellationToken)).ToList();
        var rows = new List<AttendanceRowDto>();
        foreach (var user in users.OrderBy(u => u.FullName))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var days = await _days.GetForEmployeeInPeriodAsync(user.Id, day, day, cancellationToken);
            var workDay = days.OrderByDescending(d => d.StartTime).FirstOrDefault();
            var absence = absences.FirstOrDefault(a => a.UserId == user.Id);
            var result = new AttendanceRowDto
            {
                EmployeeId = user.Id,
                EmployeeName = user.FullName,
                DepartmentId = user.DepartmentId,
                Role = user.Role.ToString(),
                Date = day.ToString("yyyy-MM-dd"),
                WorkDayId = workDay?.Id,
                StartTime = workDay?.StartTime.ToString(@"hh\:mm"),
                EndTime = workDay?.EndTime?.ToString(@"hh\:mm"),
                BreakLimitExceeded = workDay?.IsBreakLimitExceeded ?? false,
                Status = absence != null ? "absent" : workDay == null ? "notStarted" :
                    workDay.Status == WorkDayStatus.Active ? "working" : "finished",
                AbsenceReason = absence?.Reason.ToString()
            };
            if (workDay != null)
            {
                var relatedBreaks = await _breaks.GetByWorkDayIdAsync(workDay.Id, cancellationToken);
                // «Сейчас» берётся из UTC: смена открывается по DateTime.UtcNow (WorkTimeService.cs:63),
                // иначе вечером по московскому времени сводка не считает текущую смену сегодняшней.
                var now = day == DateTime.UtcNow.Date ? DateTime.UtcNow.TimeOfDay : workDay.StartTime;
                var end = workDay.EndTime ?? now;
                var counted = TimeSpan.Zero;
                foreach (var part in relatedBreaks)
                {
                    result.BreakCount++;
                    var partEnd = part.EndTime ?? end;
                    var duration = partEnd - part.StartTime;
                    if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
                    result.BreakMinutes += (int)Math.Floor(duration.TotalMinutes);
                    // BR8: завершённый перерыв короче 5 минут не вычитается.
                    // Активный перерыв вычитается из живого таймера отработанного времени.
                    if (part.EndTime == null || part.CountedInReports)
                        counted += duration;
                    if (part.EndTime == null && workDay.Status == WorkDayStatus.Active && absence == null)
                        result.Status = "onBreak";
                }
                var worked = end - workDay.StartTime - counted;
                result.WorkedMinutes = (int)Math.Max(0, Math.Floor(worked.TotalMinutes));
            }
            rows.Add(result);
        }
        return rows;
    }
}
