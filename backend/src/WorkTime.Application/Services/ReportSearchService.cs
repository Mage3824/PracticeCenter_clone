

using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Exceptions;
namespace WorkTime.Application.Services;
/// <summary>
/// Поиск по текстам отчётов в видимой зоне запросившего.
/// </summary>
public class ReportSearchService
{
    private readonly IReportRepository _reports;
    private readonly IWorkDayRepository _workDays;
    private readonly IUserRepository _users;

    /// <summary>
    /// Сервис поиска по текстам отчётов.
    /// </summary>
    /// <param name="reports">Репозиторий отчётов.</param>
    /// <param name="workDays">Репозиторий рабочих дней.</param>
    /// <param name="users">Репозиторий учётных записей.</param>
    /// <returns>Экземпляр сервиса с внедрёнными репозиториями.</returns>
    public ReportSearchService(
        IReportRepository reports,
        IWorkDayRepository workDays,
        IUserRepository users)
    {
        _reports = reports;
        _workDays = workDays;
        _users = users;
    }

    /// <summary>
    /// Поиск отчётов по тексту в диапазоне дат в пределах видимой зоны.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса: его идентификатор, роль и подразделение определяют видимую зону.</param>
    /// <param name="text">Текст запроса; пустой — без фильтра по тексту.</param>
    /// <param name="employeeId">Фильтр по сотруднику; null — без фильтра.</param>
    /// <param name="departmentId">Фильтр по подразделению; null — без фильтра.</param>
    /// <param name="from">Начало диапазона дат; null — без нижней границы.</param>
    /// <param name="to">Конец диапазона дат; null — без верхней границы.</param>
    /// <param name="cancellationToken">Отменяет операцию.</param>
    /// <returns>Строки найденных отчётов в пределах видимой зоны запросившего.</returns>
    /// <remarks>Вызывающий приходит контекстом, разрешённым ActorResolutionMiddleware: его учётная запись не читается; читаются только дни и сотрудники-цели найденных отчётов.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Сотрудник запросил чужие отчёты или чужой отдел (BR21).</exception>
    public async Task<List<ReportSearchItem>> SearchAsync(
        ActorContext caller,
        string? text,
        Guid? employeeId,
        Guid? departmentId,
        DateTime? from,
        DateTime? to,
        CancellationToken cancellationToken)
    {
        // Сотрудник может искать только свои отчёты
        if (caller.Role == UserRole.Employee)
        {
            if (employeeId.HasValue &&
                employeeId.Value != caller.Id)
            {
                throw new BusinessRuleException(
                    "BR21",
                    "Нельзя просматривать чужие отчёты.");
            }

            if (departmentId.HasValue &&
                departmentId.Value != caller.DepartmentId)
            {
                throw new BusinessRuleException(
                    "BR21",
                    "Нет доступа к отчётам этого отдела.");
            }

            employeeId = caller.Id;
        }

        var result = new List<ReportSearchItem>();

        var reports = await _reports.GetAllAsync(
            cancellationToken);

        foreach (var report in reports)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!string.IsNullOrWhiteSpace(text) &&
                !report.Text.Contains(
                    text.Trim(),
                    StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var workDay = await _workDays.GetByIdAsync(
                report.WorkDayId, cancellationToken);

            if (workDay == null)
                continue;

            if (employeeId.HasValue &&
                workDay.UserId != employeeId.Value)
            {
                continue;
            }

            if (from.HasValue &&
                workDay.Date.Date < from.Value.Date)
            {
                continue;
            }

            if (to.HasValue &&
                workDay.Date.Date > to.Value.Date)
            {
                continue;
            }

            var employee = await _users.GetByIdAsync(
                workDay.UserId, cancellationToken);

            if (employee == null)
                continue;

            if (departmentId.HasValue &&
                employee.DepartmentId != departmentId.Value)
            {
                continue;
            }

            result.Add(new ReportSearchItem
            {
                Id = report.Id,
                WorkDayId = report.WorkDayId,
                EmployeeId = employee.Id,
                EmployeeName = employee.FullName,
                DepartmentId = employee.DepartmentId,
                Date = workDay.Date.Date,
                Text = report.Text,
                CreatedAt = report.CreatedAt
            });
        }

        return result
            .OrderByDescending(r => r.Date)
            .ThenBy(r => r.EmployeeName)
            .ToList();
    }
}
