// Сервис получает от репозиториев всё нужное — перерывы дня по id смены, завершённые дни периода,
// отсутствия за диапазон дат, — поэтому ни один метод не принимает списки id.
using WorkTime.Application.Common;
using WorkTime.Application.Dto;
using WorkTime.Application.Interfaces;
using WorkTime.Domain.Entities;
using WorkTime.Domain.Enums;
using WorkTime.Domain.Exceptions;
namespace WorkTime.Application.Services;

/// <summary>
/// Отчёты: создание и правка текстового отчёта дня (BR12), дневная сводка (BR14), месячная
/// таблица «сотрудник × дни» (BR16) и комментарии руководителей (BR13); Employee чужой день не видит.
/// </summary>
public class ReportService
{
    private readonly IReportRepository _reports;

    private readonly IWorkDayRepository _workDays;

    // BR8/BR11: дневной отчёт перечисляет перерывы дня и вычитает засчитанные.
    private readonly IBreakRepository _breaks;

    // Месячному отчёту нужны календарный месяц закрытия периода и отображаемые имена
    // сотрудников (строки BR16).
    private readonly IPeriodClosureRepository _periodClosures;

    private readonly IUserRepository _users;

    // BR26: дни отсутствия исключаются из часов и показываются отдельной колонкой.
    private readonly IAbsenceRepository _absences;

    // BR13: комментарии руководителя к отчёту за день хранятся здесь.
    private readonly ICommentRepository _comments;

    // BR29/BR30: журнал пишется единым сервисом AuditLogService.
    private readonly AuditLogService _auditLogs;

    // BR23.1: единая проверка закрытого расчётного периода — вызывается до любой правки данных.
    private readonly PeriodClosureService _periodGuard;

    /// <summary>
    /// Строит сервис поверх хранилищ отчётов, дней, перерывов, закрытий, пользователей, отсутствий и комментариев.
    /// </summary>
    /// <param name="reports">Хранилище отчётов.</param>
    /// <param name="workDays">Хранилище дней: завершённые дни периода и владелец дня.</param>
    /// <param name="breaks">Хранилище перерывов: вычитание засчитанных перерывов (BR4, BR11).</param>
    /// <param name="periodClosures">Хранилище закрытий, фиксирующее календарный месяц отчёта.</param>
    /// <param name="users">Хранилище аккаунтов: имена строк BR16 и ролевая проверка.</param>
    /// <param name="absences">Хранилище отсутствий, питающее колонку BR26.</param>
    /// <param name="comments">Хранилище комментариев (BR13).</param>
    /// <param name="auditLogs">Журнал событий: единый сервис записи (BR29, BR30).</param>
    /// <param name="periodGuard">Проверка BR23.1: правка данных внутри закрытого периода запрещена не администратору.</param>
    /// <returns></returns>
    public ReportService(
        IReportRepository reports,
        IWorkDayRepository workDays,
        IBreakRepository breaks,
        IPeriodClosureRepository periodClosures,
        IUserRepository users,
        IAbsenceRepository absences,
        ICommentRepository comments,
        AuditLogService auditLogs,
        PeriodClosureService periodGuard)
    {
        _reports = reports;
        _workDays = workDays;
        _breaks = breaks;
        _periodClosures = periodClosures;
        _users = users;
        _absences = absences;
        _comments = comments;
        _auditLogs = auditLogs;
        _periodGuard = periodGuard;
    }

    // Отчёт дня ищется через IReportRepository.GetForWorkDayAsync — вызывающему не нужен его id;
    // editorId остаётся ради ролевого гейта BR21/BR22.
    /// <summary>
    /// Создаёт отчёт завершённого дня или заменяет его текст (BR12, BR14).
    /// </summary>
    /// <param name="editorId">Кто редактирует; Employee затрагивает только свой отчёт (BR21, BR22).</param>
    /// <param name="workDayId">День, который описывает отчёт; отчёт определяется из дня.</param>
    /// <param name="text">Текст отчёта.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <param name="editor">Разрешённый вызывающий текущего запроса; при прямом вызове сервиса без контекста роль правящего читается из хранилища.</param>
    /// <returns>Сохранённый отчёт.</returns>
    /// <remarks>Незавершённый день бросает BusinessRuleException BR14; после окончания дня правки доступны только администратору (BR12).</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">Смена ещё не завершена или её период уже закрыт.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день или сотрудник не найдены.</exception>
    public async Task<Report> CreateOrUpdateReportAsync(
        Guid editorId,
        Guid workDayId,
        string text,
        CancellationToken cancellationToken,
        ActorContext? editor = null)
    {
        var workDay = await _workDays.GetByIdAsync(workDayId, cancellationToken);
        if (workDay == null)
        {
            throw new EntityNotFoundException(workDayId, "WorkDay");
        }

        // Редактора передаёт контроллер, когда уже прочитал его из токена: повторного чтения строки users нет.
        // Строка users правящего перечитывается только при прямом вызове сервиса без контекста.
        if (editor == null)
        {
            var storedEditor = await _users.GetByIdAsync(editorId, cancellationToken);
            if (storedEditor == null)
            {
                throw new EntityNotFoundException(editorId, "User");
            }

            editor = ActorContext.FromUser(storedEditor);
        }

        // BR21/BR22: сотрудник касается только своего отчёта.
        if (workDay.UserId != editorId && editor.Role != UserRole.Admin && editor.Role != UserRole.Manager)
        {
            throw new BusinessRuleException("BR21", "Редактировать можно только собственный отчёт.");
        }

        // BR23.1: закрытый период подразделения владельца дня блокирует правку отчёта раньше BR12 —
        // закрытый период сильнее; вызывающий уже загружен гейтом BR21, его роль не читается повторно.
        var isEmergency = await _periodGuard.EnsureEditableAsync(
            editorId,
            workDay.UserId,
            workDay.Date,
            cancellationToken,
            actor: editor);

        var existing = await _reports.GetForWorkDayAsync(workDayId, cancellationToken);

        if (existing == null)
        {
            // BR14: дневной отчёт существует только когда рабочий день завершён.
            if (workDay.EndTime == null || workDay.Status == WorkDayStatus.Active)
            {
                throw new BusinessRuleException(
                    "BR14",
                    "Дневной отчёт создаётся только после завершения рабочего дня.");
            }

            var created = new Report
            {
                Id = Guid.NewGuid(),
                WorkDayId = workDayId,
                Text = text,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = null,
            };

            await _reports.SaveAsync(created, cancellationToken);

            // BR14 + BR29/BR30: создание дневного отчёта фиксируется в журнале.
            await _auditLogs.WriteCreateAsync(editorId, "Report", created.Id, ReportSnapshot(created), cancellationToken, isEmergency: isEmergency);
            return created;
        }

        var dayIsClosed = workDay.EndTime != null && workDay.Status != WorkDayStatus.Active;
        if (dayIsClosed && editor.Role != UserRole.Admin)
        {
            // BR12: после окончания рабочего дня правит только администратор.
            throw new BusinessRuleException(
                "BR12",
                "После завершения рабочего дня редактирование отчёта закрыто: изменить его может только администратор.");
        }

        // Снапшот ДО правки текста (BR29/BR30).
        var before = ReportSnapshot(existing);

        existing.Text = text;
        existing.UpdatedAt = DateTime.UtcNow;

        await _reports.SaveAsync(existing, cancellationToken);

        // BR12/BR22 + BR29/BR30: правка отчёта — JSON до и после.
        await _auditLogs.WriteUpdateAsync(editorId, "Report", existing.Id, before, ReportSnapshot(existing), cancellationToken, isEmergency: isEmergency);
        return existing;
    }

    // Роль currentUserId разрешается через IUserRepository, поэтому Employee видит только свой день,
    // руководитель и администратор — любой (BR19/BR22); перерывы приходят из IBreakRepository.
    /// <summary>
    /// Дневная сводка одного завершённого дня: интервал, список перерывов и итог (BR14, BR21).
    /// </summary>
    /// <param name="currentUserId">Кто запрашивает; Employee видит только свой день.</param>
    /// <param name="workDayId">День для сводки.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <param name="current">Разрешённый вызывающий текущего запроса; при прямом вызове сервиса без контекста роль читающего читается из хранилища.</param>
    /// <returns>Сводка или null, если день неполный (BR15).</returns>
    /// <remarks>Чужой день сотрудника бросает BusinessRuleException BR21 вместо утечки данных.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.BusinessRuleException">День ещё не закрыт в отчёт.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день не найден.</exception>
    public async Task<DailyReport?> GetDailyReportAsync(
        Guid currentUserId,
        Guid workDayId,
        CancellationToken cancellationToken,
        ActorContext? current = null)
    {
        var workDay = await _workDays.GetByIdAsync(workDayId, cancellationToken);
        if (workDay == null)
        {
            throw new EntityNotFoundException(workDayId, "WorkDay");
        }

        // Читающего передаёт контроллер, когда уже прочитал его из токена: повторного чтения строки users нет.
        // Строка users читающего перечитывается только при прямом вызове сервиса без контекста.
        if (current == null)
        {
            var storedCurrent = await _users.GetByIdAsync(currentUserId, cancellationToken);
            if (storedCurrent == null)
            {
                throw new EntityNotFoundException(currentUserId, "User");
            }

            current = ActorContext.FromUser(storedCurrent);
        }

        var currentUser = current;

        // BR21: сотрудник видит только свои отчёты. Чтение дня другого сотрудника блокируется
        // вместо молча возвращённых данных.
        if (currentUser.Role == UserRole.Employee && workDay.UserId != currentUserId)
        {
            throw new BusinessRuleException(
                "BR21",
                "Видеть можно только собственный отчёт.");
        }

        // BR15: незавершённый день (нет времени окончания) отчёт не строит.
        if (workDay.EndTime == null || workDay.Status == WorkDayStatus.Active)
        {
            return null;
        }

        var daily = new DailyReport
        {
            StartTime = workDay.StartTime,
            EndTime = workDay.EndTime,
            Breaks = new List<ReportBreak>(),
            TotalHours = TimeSpan.Zero,
        };

        var worked = (workDay.EndTime ?? TimeSpan.Zero) - workDay.StartTime;

        var dayBreaks = await _breaks.GetByWorkDayIdAsync(workDayId, cancellationToken);

        foreach (var workBreak in dayBreaks)
        {
            var reportBreak = new ReportBreak
            {
                StartTime = workBreak.StartTime,
                EndTime = workBreak.EndTime,
            };

            daily.Breaks.Add(reportBreak);

            // BR8/BR11: из отработанного времени вычитаются только засчитанные перерывы.
            if (workBreak.CountedInReports && workBreak.EndTime != null)
            {
                var duration = workBreak.Duration ?? (workBreak.EndTime.Value - workBreak.StartTime);
                worked -= duration;
            }
        }

        daily.TotalHours = worked;
        return daily;
    }

    // Строки выбирает репозиторий: departmentId — активные сотрудники отдела, Guid.Empty — все
    // активные; окно берётся из periodClosureId либо из активного закрытия departmentId.
    /// <summary>
    /// Месячная таблица «сотрудник × дни» с колонкой итога (BR16, BR15, BR26, BR5, BR4/BR11).
    /// </summary>
    /// <param name="periodClosureId">Закрытие, фиксирующее месяц; Guid.Empty разрешает активное закрытие departmentId.</param>
    /// <param name="departmentId">Строки этого подразделения; Guid.Empty означает всех активных пользователей системы.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <returns>По одной строке на сотрудника: часы по календарным дням, итог за месяц и дни отсутствия отдельной колонкой.</returns>
    /// <remarks>Дни берутся из запроса завершённых дней, поэтому неполные не попадают (BR15); короткие дни отбрасываются (BR5).</remarks>
    public async Task<List<MonthlyReport>> GetMonthlyReportAsync(
        Guid periodClosureId,
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        var closure = await FindClosureForAsync(periodClosureId, departmentId, cancellationToken);
        if (closure == null)
        {
            return new List<MonthlyReport>();
        }

        var periodStart = FirstCalendarDayOfMonth(closure.Year, closure.Month);
        var periodEnd = LastCalendarDayOfMonth(closure.Year, closure.Month);

        // BR15: запрос возвращает только завершённые дни, поэтому незавершённые не попадают.
        var daysOfPeriod = await _workDays.GetFinishedDaysForPeriodAsync(periodStart, periodEnd, cancellationToken);

        // BR26: отсутствия окна отчётов приходят из репозитория как диапазон дат.
        var absencesOfPeriod = await _absences.GetByDateRangeAsync(periodStart, periodEnd, cancellationToken);

        // Строки BR16: активных пользователей выбирает репозиторий, а не вызывающий.
        var employees = await _users.GetActiveEmployeesInDepartmentAsync(departmentId, cancellationToken);

        var result = new List<MonthlyReport>();

        foreach (var employee in employees)
        {
            var monthly = new MonthlyReport
            {
                EmployeeName = employee.FullName,
                HoursByDay = new Dictionary<DateTime, TimeSpan>(),
                TotalHours = TimeSpan.Zero,
            };

            // BR26: дни со статусом «Отсутствует» перечисляются отдельно, чтобы фронтенд
            // нарисовал свою колонку; только различные календарные даты.
            foreach (var absence in absencesOfPeriod)
            {
                if (absence.UserId != employee.Id)
                {
                    continue;
                }

                var absenceDayKey = absence.Date.Date;
                if (!monthly.AbsenceDays.Contains(absenceDayKey))
                {
                    monthly.AbsenceDays.Add(absenceDayKey);
                }
            }

            foreach (var workDay in daysOfPeriod)
            {
                if (workDay.UserId != employee.Id)
                {
                    continue;
                }

                // BR5: дни короче 15 минут не считаются.
                if (!workDay.CountedInReports)
                {
                    continue;
                }

                // BR26: день отсутствия показывается в своей колонке, никогда как часы.
                if (HasAbsenceOn(absencesOfPeriod, employee.Id, workDay.Date))
                {
                    continue;
                }

                // BR4 + BR11: отработанное время = длительность дня минус его засчитанные
                // перерывы — та же формула, что в дневном отчёте, с перерывами из репозитория.
                var span = (workDay.EndTime ?? TimeSpan.Zero) - workDay.StartTime;
                var breakTime = await SumCountedBreakTimeAsync(workDay.Id, cancellationToken);
                var worked = span - breakTime;

                var dayKey = workDay.Date.Date;

                if (monthly.HoursByDay.ContainsKey(dayKey))
                {
                    monthly.HoursByDay[dayKey] = monthly.HoursByDay[dayKey] + worked;
                }
                else
                {
                    monthly.HoursByDay[dayKey] = worked;
                }

                monthly.TotalHours = monthly.TotalHours + worked;
            }

            result.Add(monthly);
        }

        return result;
    }

    // Аудит 3.3: BR21 закрывал только сотрудника, руководитель читал любой workDayId. Api-слой
    // спрашивает этот предикат до вызова сервиса и отдаёт 403, поэтому для сотрудника BR21 остаётся 409.
    /// <summary>
    /// Право вызывающего читать дневной свод рабочего дня: администратор — любой день,
    /// руководитель — только день сотрудника своего подразделения, сотрудник — только свой день.
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="workDayId">Рабочий день, свод которого читают.</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>true — чтение разрешено; false — день вне области видимости вызывающего.</returns>
    /// <remarks>Неизвестный день и неизвестный владелец дня бросают EntityNotFoundException (404), поэтому отказ области видимости не выдаёт существование чужого id. Неизвестная роль права чтения не имеет.</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день, который нужно прочитать, не найден.</exception>
    public async Task<bool> CanReadWorkDayAsync(
        ActorContext caller,
        Guid workDayId,
        CancellationToken cancellationToken)
    {
        var workDay = await _workDays.GetByIdAsync(workDayId, cancellationToken)
            ?? throw new EntityNotFoundException(workDayId, "WorkDay");

        // Администратор покрывает всю систему — владелец дня не читается.
        if (caller.Role == UserRole.Admin)
        {
            return true;
        }

        var owner = await _users.GetByIdAsync(workDay.UserId, cancellationToken)
            ?? throw new EntityNotFoundException(workDay.UserId, "User");

        // Сотрудник читает только свой день (BR21).
        if (caller.Role == UserRole.Employee)
        {
            return workDay.UserId == caller.Id;
        }

        // Руководитель — только день сотрудника своего подразделения.
        if (caller.Role == UserRole.Manager)
        {
            return IsInManagerScope(caller, owner);
        }

        return false;
    }

    // Аудит 3.3: окно задавал клиент, поэтому чужие departmentId и periodClosureId давали
    // руководителю строки BR16 чужих сотрудников; Api-слой подменяет окно на своё подразделение.
    /// <summary>
    /// Право вызывающего читать месячное окно: администратор — любое, руководитель — только окно
    /// своего подразделения (чужой departmentId и чужой periodClosureId дают отказ).
    /// </summary>
    /// <param name="caller">Разрешённый вызывающий текущего запроса.</param>
    /// <param name="periodClosureId">Запрошенное закрытие периода; Guid.Empty означает «не задано».</param>
    /// <param name="departmentId">Запрошенное подразделение; Guid.Empty означает «не задано».</param>
    /// <param name="cancellationToken">Отменяет обращение к хранилищу.</param>
    /// <returns>true — окно в области видимости вызывающего; false — окно чужого подразделения.</returns>
    /// <remarks>Неизвестное закрытие периода бросает EntityNotFoundException (404). Неизвестная роль права чтения месячной сводки не имеет (BR19).</remarks>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Отдел или сотрудник месячного окна не найдены.</exception>
    public async Task<bool> CanReadMonthlyWindowAsync(
        ActorContext caller,
        Guid periodClosureId,
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        if (caller.Role == UserRole.Admin)
        {
            return true;
        }

        // Руководитель и любая неизвестная роль: окно обязано принадлежать подразделению вызывающего.
        if (caller.Role != UserRole.Manager)
        {
            return false;
        }

        if (departmentId != Guid.Empty && departmentId != caller.DepartmentId)
        {
            return false;
        }

        if (periodClosureId != Guid.Empty)
        {
            var closure = await _periodClosures.GetByIdAsync(periodClosureId, cancellationToken)
                ?? throw new EntityNotFoundException(periodClosureId, "PeriodClosure");

            if (closure.DepartmentId != caller.DepartmentId)
            {
                return false;
            }
        }

        return true;
    }

    // Аудит 3.3: единственное место, где сравниваются подразделения вызывающего и владельца дня;
    // «без подразделения» выражено Guid.Empty, поэтому сравнение с default покрывает отсутствующий отдел.
    private static bool IsInManagerScope(ActorContext caller, User target)
    {
        if (caller.DepartmentId == default || target.DepartmentId == default)
        {
            return false;
        }

        return caller.DepartmentId == target.DepartmentId;
    }

    // Разрешает окно календарного месяца: явное закрытие, иначе активное закрытие запрошенного
    // отдела. Нет закрытия и нет способа его разрешить -> null.
    private async Task<PeriodClosure?> FindClosureForAsync(
        Guid periodClosureId,
        Guid departmentId,
        CancellationToken cancellationToken)
    {
        if (periodClosureId != Guid.Empty)
        {
            return await _periodClosures.GetByIdAsync(periodClosureId, cancellationToken);
        }

        if (departmentId != Guid.Empty)
        {
            return await _periodClosures.GetActiveForDepartmentAsync(departmentId, cancellationToken);
        }

        return null;
    }

    // Отчёт читается по id, поэтому несовпадение с рабочим днём отвергается до любой записи;
    // сущность Comment строится здесь, а не у вызывающего.
    /// <summary>
    /// Добавляет комментарий руководителя к отчёту дня (BR13).
    /// </summary>
    /// <param name="reportId">Отчёт, к которому пишут комментарий.</param>
    /// <param name="workDayId">День, к которому должен относиться отчёт.</param>
    /// <param name="managerId">Идентификатор автора комментария.</param>
    /// <param name="text">Текст комментария; пустой отклоняется до любой записи.</param>
    /// <param name="cancellationToken">Отменяет вызовы хранилища.</param>
    /// <param name="manager">Разрешённый вызывающий текущего запроса; при прямом вызове без контекста роль автора читает проверка закрытого периода.</param>
    /// <returns>Сохранённый комментарий.</returns>
    /// <remarks>Отчёт, не совпадающий с днём, отклоняется до любой записи.</remarks>
    /// <exception cref="System.ArgumentException">Текст комментария пуст.</exception>
    /// <exception cref="WorkTime.Domain.Exceptions.EntityNotFoundException">Рабочий день или автор комментария не найдены.</exception>
    public async Task<Comment> AddCommentAsync(
        Guid reportId,
        Guid workDayId,
        Guid managerId,
        string? text,
        CancellationToken cancellationToken,
        ActorContext? manager = null)
    {
        var report = await _reports.GetByIdAsync(reportId, cancellationToken);
        if (report == null)
        {
            throw new EntityNotFoundException(reportId, "Report");
        }

        if (report.WorkDayId != workDayId)
        {
            throw new ArgumentException("Этот отчёт относится к другому рабочему дню.", paramName: "REPORT_WORK_DAY_MISMATCH");
        }

        // BR23.1: закрытый период подразделения владельца дня блокирует комментарий к его отчёту.
        var commentDay = await _workDays.GetByIdAsync(workDayId, cancellationToken);
        if (commentDay == null)
        {
            throw new EntityNotFoundException(workDayId, "WorkDay");
        }

        var isEmergency = await _periodGuard.EnsureEditableAsync(managerId, commentDay.UserId, commentDay.Date, cancellationToken, actor: manager);

        var comment = new Comment
        {
            Id = Guid.NewGuid(),
            ReportId = reportId,
            ManagerId = managerId,
            Text = RequireText(text, "text"),
            CreatedAt = DateTime.UtcNow,
        };

        await _comments.SaveAsync(comment, cancellationToken);

        // BR13 + BR29/BR30: комментарий руководителя — создание в журнале.
        await _auditLogs.WriteCreateAsync(managerId, "Comment", comment.Id, CommentSnapshot(comment), cancellationToken, isEmergency: isEmergency);
        return comment;
    }

    /// <summary>
    /// Комментарии рабочего дня, ключ — id комментария (BR13).
    /// </summary>
    /// <param name="workDayId">День, комментарии которого перечисляются.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Комментарии, ключ — id.</returns>
    public async Task<Dictionary<Guid, Comment>> ListCommentsAsync(
        Guid workDayId,
        CancellationToken cancellationToken)
    {
        return await _comments.GetAllForWorkDayAsync(workDayId, cancellationToken);
    }

    // Хелпер BR4 + BR11: суммарное засчитанное время перерывов одного рабочего дня. Перерывы
    // берутся из IBreakRepository.GetByWorkDayIdAsync, поэтому вызывающий не присылает их id.
    private async Task<TimeSpan> SumCountedBreakTimeAsync(
        Guid workDayId,
        CancellationToken cancellationToken)
    {
        var dayBreaks = await _breaks.GetByWorkDayIdAsync(workDayId, cancellationToken);

        var total = TimeSpan.Zero;
        foreach (var workBreak in dayBreaks)
        {
            if (!workBreak.CountedInReports || workBreak.EndTime == null)
            {
                continue;
            }

            total += workBreak.Duration ?? (workBreak.EndTime.Value - workBreak.StartTime);
        }

        return total;
    }

    // Первый день месяца закрытия — начало окна периода.
    private static DateTime FirstCalendarDayOfMonth(int year, int month)
    {
        return new DateTime(year, month, 1);
    }

    // Последний день месяца закрытия: день перед первым днём следующего месяца.
    private static DateTime LastCalendarDayOfMonth(int year, int month)
    {
        var firstOfNextMonth = month == 12 ? new DateTime(year + 1, 1, 1) : new DateTime(year, month + 1, 1);
        return firstOfNextMonth.AddDays(-1);
    }

    // Хелпер BR26: есть ли у этого сотрудника отсутствие на этот календарный день.
    private static bool HasAbsenceOn(IEnumerable<Absence> absences, Guid employeeId, DateTime date)
    {
        var needle = date.Date;

        foreach (var absence in absences)
        {
            var absenceDay = absence.Date.Date;
            if (absence.UserId == employeeId && absenceDay == needle)
            {
                return true;
            }
        }

        return false;
    }

    // Снапшоты отчёта и комментария для до/после в журнале (BR29/BR30); парсер Api-слоя отсюда не
    // вызывается, поэтому то же сообщение обязательного поля живёт в сервисе (DepartmentService).
    private static object ReportSnapshot(Report report)
    {
        return new
        {
            workDayId = report.WorkDayId,
            text = report.Text,
            createdAt = report.CreatedAt,
            updatedAt = report.UpdatedAt,
        };
    }

    private static object CommentSnapshot(Comment comment)
    {
        return new
        {
            reportId = comment.ReportId,
            managerId = comment.ManagerId,
            text = comment.Text,
            createdAt = comment.CreatedAt,
        };
    }

    private static string RequireText(string? text, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException(
                "Поле «" + fieldName + "» обязательно.",
                paramName: "FIELD_MISSING");
        }

        return text!;
    }
}
