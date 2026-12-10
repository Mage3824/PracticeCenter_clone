-- ============================================================================
-- Физический контракт БД (MySQL 8.0) — версия v2.
-- Маппится на домен src/WorkTime.Domain (Entities.cs, Enums.cs) через
-- EF Core 9.0.23 + Pomelo 9.0.0 + Sqlite 9.0.23 (TFM net10.0).
-- Часы хранятся в UTC (DATETIME без зоны); время суток — колонки TIME.
-- Имена таблиц/колонок — snake_case. Порядок таблиц совместим с FK-зависимостями
-- (departments/users объявлены раньше ссылающихся на них таблиц).
-- ============================================================================

-- ----------------------------------------------------------------------------
-- ИЗМЕНЕНИЯ v2 против v1 (одна строка на дельту + причина; ревьюить диффом)
-- ----------------------------------------------------------------------------
-- [D01] PK/FK: INT/BIGINT AUTO_INCREMENT -> CHAR(36) ascii_bin; AUTO_INCREMENT убран везде — PK генерирует приложение Guid.NewGuid() (В1-A, §3.1).
-- [D02] audit_logs.record_id BIGINT -> entity_id CHAR(36) — Guid не сужается обратимо в BIGINT; история читается по полному Guid (В2-A, §3.6).
-- [D03] users.role ENUM переписан под C#-имена ('Admin','Manager','Employee') DEFAULT 'Employee' — конвертеров имён не будет (В3-C, §3.2a).
-- [D04] absences.type ENUM переписан под C#-имена ('Sick','Leave','DayOff','Absence') (В3-C, §3.2b).
-- [D05] work_shifts.status ENUM переписан под C#-имена ('Active','Finished','AutoFinished') DEFAULT 'Active' (В3-C/В4-B, §3.2c).
-- [D06] audit_logs.action_type ENUM: значение 'Insert' -> 'Create' под C# AuditAction; ДОБАВЛЕНО значение 'EmergencyAdjustment' под BR23.2 («Emergency correction») — члена AuditAction.EmergencyAdjustment в Enums.cs нет, домен обязан его добавить (см. раздел «ТРЕБОВАНИЯ К EF-КОНФИГУРАЦИЯМ И ДОМЕНУ» в конце файла).
-- [D07] work_shifts.is_auto_closed УДАЛЕН — смысл теперь несёт status='AutoFinished' (В4-B, §3.2c).
-- [D08] work_shifts.start_time/end_time: DATETIME -> TIME — время суток, не полная дата-время (В12-B, §3.3).
-- [D09] shift_breaks.start_time/end_time: DATETIME -> TIME (В12-B, §3.3).
-- [D10] users.full_name VARCHAR(300) NOT NULL добавлена — прямо под settable User.FullName (В5-C, §3.4).
-- [D11] users.first_name/last_name/middle_name: NOT NULL -> NULL, legacy, НЕ маппятся EF (В5-C, §3.4).
-- [D12] users.lockout_end -> locked_until — snake_case под User.LockedUntil (п.5, §3.3).
-- [D13] users.locked BOOLEAN DEFAULT FALSE добавлена — под User.Locked (блокировка до конца дня, §3.11.7).
-- [D14] accounting_periods.department_id CHAR(36) NOT NULL + FK + UNIQUE(department_id,year_num,month_num) — под PeriodClosure.DepartmentId (В8-A, §3.9).
-- [D15] accounting_periods.reopen_reason TEXT NULL добавлена — под PeriodClosure.ReopenReason (§4).
-- [D16] accounting_periods.reopened_by_user_id CHAR(36) NULL + FK добавлена — под PeriodClosure.ReopenedByUserId (§4).
-- [D17] absences.created_by: NOT NULL -> NULL — под Absence.CreatedByUserId Guid? (легаси-записи) (В9-A, §3.5).
-- [D18] absences.created_by -> created_by_user_id — snake_case под Absence.CreatedByUserId (п.5).
-- [D19] absences.comment УДАЛЕН — нет свойства Absence; BR25 текст не хранится (§3.11.3, §4).
-- [D20] work_shifts.counted_in_reports BOOLEAN DEFAULT TRUE добавлена — под WorkDay.CountedInReports (EF-конвенция требует колонку, §3.11.8).
-- [D21] work_shifts.is_break_limit_exceeded BOOLEAN DEFAULT FALSE добавлена — под WorkDay.IsBreakLimitExceeded (§3.11.8).
-- [D22] shift_breaks.counted_in_reports BOOLEAN DEFAULT TRUE добавлена — под Break.CountedInReports (§4).
-- [D23] shift_breaks.work_shift_id -> work_day_id — snake_case под Break.WorkDayId (п.5).
-- [D24] work_shifts.manager_comment УДАЛЕН — Comment теперь отдельная таблица comments (1↔N) (В6-A, §3.11.4).
-- [D25] work_shifts.report_text УДАЛЕН — двойное хранение Report.Text без источника истины; свойства WorkDay.ReportText нет и код его не читает; отчёт хранится в таблице reports (D37).
-- [D26] НОВАЯ ТАБЛИЦА comments — поля ровно по Comment (Entities.cs:143-159) (В6-A, §2.8). report_id получил FK на reports(id): таблица reports добавлена (D37).
-- [D27] audit_logs.entity_name -> entity_type — snake_case под AuditLog.EntityType (п.5).
-- [D28] audit_logs.changed_by -> user_id — snake_case под AuditLog.UserId (п.5).
-- [D29] audit_logs.old_value_json/new_value_json: JSON -> old_value/new_value TEXT — домен пишет текстовые сводки, не JSON (В10-B, §3.7).
-- [D30] audit_logs.created_at -> timestamp — snake_case под AuditLog.Timestamp (§3.3); DEFAULT CURRENT_TIMESTAMP допустим (EF пишет колонку сам).
-- [D31] audit_logs.act_number/reason УДАЛЕНЫ — нет свойств AuditLog; BR23.2 теперь в accounting_periods.reopen_reason (§4).
-- [D32] system_notifications: PK/FK INT/BIGINT -> CHAR(36); таблица оставлена, используется вне EF (этап N) (В7-C, §2.9).
-- [D33] row_version BIGINT NOT NULL DEFAULT 0 добавлен в users, accounting_periods, absences, work_shifts, shift_breaks, reports — список RowVersion В13-A + reports (D37). Инкремент — приложением, не БД (портативность SQLite-тестов).
-- [D34] UNIQUE с именами: uq_users_login, uq_users_email (были inline), uq_work_shifts_user_date(user_id,work_date), uq_accounting_periods_dept_month(year_num,month_num,department_id) — порядок колонок приведён к фактическому индексу и к списку Lead (В14-A, §3.10).
-- [D35] uq_absences_user_date(user_id,absence_date) добавлен — вне списка п.10 Lead, по В13-A/В14-A (гонка AbsenceService.cs:79-103).
-- [D36] departments.office_location ОСТАВЛЕН legacy NULL — нет Department.OfficeLocation, не маппится EF (не дельта по типу; добавлен комментарий).
-- [D37] НОВАЯ ТАБЛИЦА reports — сущность Report (Entities.cs:122-138) в v2 не имела таблицы: Id, WorkDayId, Text, CreatedAt, UpdatedAt не где было хранить (нарушение п.1). work_day_id UNIQUE = «не более одного отчёта на день» (Entities.cs:127).
-- [D38] users.email NOT NULL -> NULL — свойства User.Email нет; EF обязан писать NOT NULL-колонку без DEFAULT, вставка падала (нарушение п.2). UNIQUE uq_users_email сохранён: MySQL допускает несколько NULL в UNIQUE.
-- [D39] shift_breaks.duration_minutes NOT NULL -> NULL — Break.Duration есть TimeSpan? (Entities.cs:113); EF пишет NULL для открытого перерыва, NOT NULL падал в strict-режиме (нарушение п.1 по NULL-ability).
-- [D40] Убраны ссылки на несуществующие в этом файле «риски R1/R2»: R1 закрыт D38, R2 закрыт D37.
-- [D41] FK детей СМЕНЫ получают ON DELETE CASCADE: fk_breaks_shift (shift_breaks→work_shifts), fk_reports_work_day (reports→work_shifts), fk_comments_report (comments→reports) — решение Lead: дети смены удаляются вместе со сменой (эталон InMemory детей НЕ каскадирует: DevRepositories.WorkTime.cs:186-190 и DevRepositories.Reports.cs:66-70 удаляют только саму запись — каскад является осознанным изменением поведения против эталона, а не паритетом). Все остальные FK остаются RESTRICT (MySQL default при отсутствии ON DELETE): история (audit_logs) и справочники/люди (users, departments, accounting_periods, absences) не удаляются вместе с родителями (BR29/BR30). Цепочка work_shifts←reports←comments даёт два уровня каскада — MySQL InnoDB её допускает (документированный лимит вложенности каскадов — 15 уровней, см. MySQL 8.0 refman §1.6.2.3 «FOREIGN KEY Constraint Differences»; два уровня допустимы, запрет рекурсии относится к self-referential ON UPDATE, а не к ON DELETE), циклов нет; SQLite цепочку тоже допускает. Проверка: dotnet ef dbcontext script + probe на SQLite (см. .dsh-switchman/phase4-repositories.md, раздел 4b).

-- ----------------------------------------------------------------------------
-- Таблица отделов (иерархия через parent_id). Department: Id, Name, ParentId.
-- ----------------------------------------------------------------------------
CREATE TABLE departments (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    name VARCHAR(150) NOT NULL,
    parent_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NULL,
    -- office_location: legacy v1, нет свойства Department.OfficeLocation, EF не маппит.
    office_location VARCHAR(150) NULL,
    -- created_at: нет Department.CreatedAt — EF не пишет, DEFAULT держит metadata.
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_departments_parent FOREIGN KEY (parent_id) REFERENCES departments(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Таблица сотрудников. User: Id, Login, PasswordHash, FullName, Role,
-- DepartmentId, IsActive, FailedLoginAttempts, LockedUntil, Locked.
-- ----------------------------------------------------------------------------
CREATE TABLE users (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    department_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    login VARCHAR(100) NOT NULL,
    -- email: колонка оставлена по требованию п.10 (UNIQUE uq_users_email), но свойства
    -- User.Email НЕТ -> колонка NULL, иначе EF обязан писать NOT NULL без DEFAULT и
    -- вставка падает (D38). Несколько NULL в UNIQUE MySQL допускает.
    email VARCHAR(150) NULL,
    password_hash VARCHAR(255) NOT NULL,
    full_name VARCHAR(300) NOT NULL,
    -- first_name/last_name/middle_name: legacy v1, НЕ маппятся EF (User.FullName
    -- — единое settable поле, разбор в конкатенацию неоднозначен, §3.4).
    first_name VARCHAR(100) NULL,
    last_name VARCHAR(100) NULL,
    middle_name VARCHAR(100) NULL,
    role ENUM('Admin','Manager','Employee') NOT NULL DEFAULT 'Employee',
    is_active BOOLEAN NOT NULL DEFAULT TRUE,
    failed_login_attempts INT NOT NULL DEFAULT 0,
    locked_until DATETIME NULL,
    locked BOOLEAN NOT NULL DEFAULT FALSE,
    -- created_at/updated_at: нет User.CreatedAt/UpdatedAt — EF не управляет,
    -- DEFAULT/ON UPDATE держат metadata.
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    -- row_version: increments приложением (EF concurrency token), не БД;
    -- портативность для SQLite-тестов.
    row_version BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_users_login UNIQUE (login),
    CONSTRAINT uq_users_email UNIQUE (email),
    CONSTRAINT fk_users_department FOREIGN KEY (department_id) REFERENCES departments(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Таблица расчётных периодов (закрытие месяца по отделу).
-- PeriodClosure: Id, DepartmentId, Year, Month, IsClosed, ClosedAt, ClosedBy,
-- ReopenReason, ReopenedByUserId. year_num/month_num — snake_case-канон: YEAR/MONTH
-- в MySQL 8.0 НЕ зарезервированы, но коллизировали бы с YEAR()/MONTH().
-- ----------------------------------------------------------------------------
CREATE TABLE accounting_periods (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    department_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    year_num INT NOT NULL,
    month_num INT NOT NULL,
    is_closed BOOLEAN NOT NULL DEFAULT FALSE,
    closed_at DATETIME NULL,
    closed_by CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NULL,
    reopen_reason TEXT NULL,
    reopened_by_user_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NULL,
    -- row_version: increments приложением, не БД (портативность SQLite-тестов).
    row_version BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_accounting_periods_dept_month UNIQUE (year_num, month_num, department_id),
    CONSTRAINT fk_period_department FOREIGN KEY (department_id) REFERENCES departments(id),
    CONSTRAINT fk_period_closed_by FOREIGN KEY (closed_by) REFERENCES users(id),
    CONSTRAINT fk_period_reopened_by FOREIGN KEY (reopened_by_user_id) REFERENCES users(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Таблица отсутствий (больничные, отпуска, отгулы). Absence: Id, UserId, Date,
-- Reason, CreatedByUserId. absence_date/type — snake_case-канон (date — keyword).
-- ----------------------------------------------------------------------------
CREATE TABLE absences (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    user_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    absence_date DATE NOT NULL,
    type ENUM('Sick','Leave','DayOff','Absence') NOT NULL,
    -- created_by_user_id NULL: легаси-записи без автора допускаются (Entities.cs:181).
    created_by_user_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NULL,
    -- created_at: нет Absence.CreatedAt — EF не пишет, DEFAULT держит metadata.
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    -- row_version: increments приложением, не БД (портативность SQLite-тестов).
    row_version BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_absences_user_date UNIQUE (user_id, absence_date),
    CONSTRAINT fk_absences_user FOREIGN KEY (user_id) REFERENCES users(id),
    CONSTRAINT fk_absences_creator FOREIGN KEY (created_by_user_id) REFERENCES users(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Таблица рабочих смен (один рабочий день на сотрудника). WorkDay: Id, UserId,
-- Date, StartTime, EndTime, Status, CountedInReports, IsBreakLimitExceeded.
-- work_date — snake_case-канон (date — keyword). Часы суток — TIME (UTC-смысл
-- не несёт; границы дня владеет приложение). net_work_minutes — производный,
-- EF не маппит (нет свойства WorkDay), DEFAULT держит кэш приложения.
-- ----------------------------------------------------------------------------
CREATE TABLE work_shifts (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    user_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    work_date DATE NOT NULL,
    start_time TIME NOT NULL,
    end_time TIME NULL,
    status ENUM('Active','Finished','AutoFinished') NOT NULL DEFAULT 'Active',
    counted_in_reports BOOLEAN NOT NULL DEFAULT TRUE,
    is_break_limit_exceeded BOOLEAN NOT NULL DEFAULT FALSE,
    -- net_work_minutes: производный TimeSpan (WorkTimeService), EF не маппит.
    net_work_minutes INT NOT NULL DEFAULT 0,
    -- created_at/updated_at: нет WorkDay.CreatedAt/UpdatedAt — EF не управляет.
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    -- row_version: increments приложением, не БД (портативность SQLite-тестов).
    row_version BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_work_shifts_user_date UNIQUE (user_id, work_date),
    CONSTRAINT fk_shifts_user FOREIGN KEY (user_id) REFERENCES users(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Таблица перерывов смены. Break: Id, WorkDayId, StartTime, EndTime, Duration,
-- CountedInReports. duration_minutes INT NULL DEFAULT 0 под TimeSpan? Duration
-- (Entities.cs:113): открытый перерыв = end_time IS NULL; NULL и 0 оба означают
-- «не закрыт» (легаси v1 хранил 0), различие читается по end_time IS NULL (D39).
-- ----------------------------------------------------------------------------
CREATE TABLE shift_breaks (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    work_day_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    start_time TIME NOT NULL,
    end_time TIME NULL,
    duration_minutes INT NULL DEFAULT 0,
    counted_in_reports BOOLEAN NOT NULL DEFAULT TRUE,
    -- row_version: increments приложением, не БД (портативность SQLite-тестов).
    row_version BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT fk_breaks_shift FOREIGN KEY (work_day_id) REFERENCES work_shifts(id)
        ON DELETE CASCADE -- [D41] перерывы — дети смены
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Таблица текстовых отчётов закрытых дней. Report: Id, WorkDayId, Text,
-- CreatedAt, UpdatedAt (Entities.cs:122-138). Не более одного отчёта на день
-- (Entities.cs:127) -> UNIQUE work_day_id.
-- ----------------------------------------------------------------------------
CREATE TABLE reports (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    work_day_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    text TEXT NOT NULL,
    -- created_at/updated_at: CreatedAt пишет EF; UpdatedAt NULL до первой правки (BR12).
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    updated_at DATETIME NULL,
    -- row_version: increments приложением, не БД (портативность SQLite-тестов).
    row_version BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT uq_reports_work_day UNIQUE (work_day_id),
    CONSTRAINT fk_reports_work_day FOREIGN KEY (work_day_id) REFERENCES work_shifts(id)
        ON DELETE CASCADE -- [D41] отчёт — ребёнок смены
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Новая таблица комментариев менеджера к отчёту. Comment: Id, ReportId,
-- ManagerId, Text, CreatedAt (Entities.cs:143-159).
-- report_id -> reports(id): Report.Id присваивается приложением
-- (ReportService.cs:124, Guid.NewGuid()) и теперь физически существует (D37).
-- manager_id -> users(id).
-- ----------------------------------------------------------------------------
CREATE TABLE comments (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    -- report_id: ссылается на Report.Id; FK не поставлен — таблицы reports нет.
    report_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    manager_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    text TEXT NOT NULL,
    -- created_at: Comment.CreatedAt пишет EF (DateTime.UtcNow, ReportService.cs:396);
    -- DEFAULT допустим как metadata.
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_comments_manager FOREIGN KEY (manager_id) REFERENCES users(id),
    CONSTRAINT fk_comments_report FOREIGN KEY (report_id) REFERENCES reports(id)
        ON DELETE CASCADE -- [D41] комментарии — дети отчёта (внучки смены: цепочка из двух уровней)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Таблица журнала аудита. AuditLog: Id, UserId, Action, EntityType, EntityId,
-- OldValue, NewValue, Timestamp. old_value/new_value — TEXT (домен пишет
-- текстовые сводки, не JSON, §3.7). append-only -> row_version не нужен.
-- ----------------------------------------------------------------------------
CREATE TABLE audit_logs (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    user_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    entity_type VARCHAR(100) NOT NULL,
    entity_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    action_type ENUM('Create','Update','Delete','EmergencyAdjustment') NOT NULL,
    old_value TEXT NULL,
    new_value TEXT NULL,
    -- timestamp: AuditLog.Timestamp пишет EF (DateTime.UtcNow); DEFAULT допустим.
    timestamp DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_audit_user FOREIGN KEY (user_id) REFERENCES users(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- Таблица системных уведомлений (превышение лимита перерывов и др.).
-- Используется вне EF, этап N: сущности C# нет (В7-C). PK/FK приведены к
-- CHAR(36) для единого контракта ключей.
-- ----------------------------------------------------------------------------
CREATE TABLE system_notifications (
    id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL PRIMARY KEY,
    manager_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    employee_id CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    message VARCHAR(255) NOT NULL,
    is_read BOOLEAN NOT NULL DEFAULT FALSE,
    -- created_at: нет сущности — DEFAULT держит metadata.
    created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_notif_manager FOREIGN KEY (manager_id) REFERENCES users(id),
    CONSTRAINT fk_notif_employee FOREIGN KEY (employee_id) REFERENCES users(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- ----------------------------------------------------------------------------
-- ТРЕБОВАНИЯ К EF-КОНФИГУРАЦИЯМ И ДОМЕНУ (обязательно учесть при маппинге)
-- [EF1] Имена колонок, не совпадающие с именами свойств (нужен явный маппинг):
--       WorkDay.Date->work_date, Absence.Date->absence_date, Absence.Reason->type,
--       PeriodClosure.Year->year_num, PeriodClosure.Month->month_num,
--       AuditLog.Action->action_type, AuditLog.Timestamp->timestamp,
--       Break.Duration->duration_minutes.
-- [EF2] DATE вместо DATETIME: work_date, absence_date -> HasColumnType("date"),
--       временную часть значения обнулять при записи.
-- [EF3] TIME вместо DATETIME: work_shifts.start_time/end_time и
--       shift_breaks.start_time/end_time -> TimeSpan/TimeSpan? (время суток).
-- [EF4] Длительность: Break.Duration -> INT минут (duration_minutes), конвертер
--       минут<->TimeSpan обязателен; NULL = перерыв не закрыт.
-- [EF5] TEXT: reports.text, comments.text, audit_logs.old_value/new_value ->
--       HasColumnType("text"), иначе Pomelo даст VARCHAR(255) и обрежет тексты.
-- [EF6] ENUM: значения — точные имена членов C# enum, конвертеров имён не делать.
--       Домен обязан добавить члена AuditAction.EmergencyAdjustment (BR23.2);
--       без него это значение ENUM остаётся неиспользуемым.
-- [EF7] NULL-колонки под nullable-свойства: locked_until, parent_id, end_time,
--       duration_minutes, updated_at, created_by_user_id, closed_at, closed_by,
--       reopen_reason, reopened_by_user_id, old_value, new_value.
-- [EF8] Колонки без свойства C# — EF их НЕ маппит (INSERT идёт через DEFAULT/NULL):
--       users.email, users.first_name/last_name/middle_name, users.created_at/updated_at,
--       departments.office_location/created_at, work_shifts.created_at/updated_at,
--       work_shifts.net_work_minutes, absences.created_at, comments.created_at,
--       reports.created_at, audit_logs.timestamp, system_notifications.*, все row_version.
-- [EF9] row_version — concurrency token: инкремент приложением, не БД (SQLite-тесты).
-- [EF10] CURRENT_TIMESTAMP на created_at/timestamp даёт серверное локальное время,
--       а домен пишет UTC: значения задавать явно при вставке.
-- [EF11] Guid -> CHAR(36) ascii_bin в формате ToString("D") (с дефисами, регистр не важен).
-- [EF12] system_notifications — сущности C# нет (этап N), вне EF. is_read — не
--       зарезервированное имя (зарезервировано READ, а не IS_READ): бэктики не нужны.
-- ----------------------------------------------------------------------------
