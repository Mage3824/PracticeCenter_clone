using WorkTime.Domain.Entities;

namespace WorkTime.Api.Contracts.Mapping;

/// <summary>Перевод административных сущностей в wire-формы; скаляры форматуруются тем же WireFormats.</summary>
public static class ManagementWireConversion
{
    /// <summary>Учётная запись в wire-форму: хеш пароля на провод никогда не выходит.</summary>
    /// <param name="user">Доменная учётная запись.</param>
    /// <returns>Проводная форма учётной записи без хеша пароля.</returns>
    public static UserWire FromUser(User user)
    {
        var wire = new UserWire();
        wire.Id = user.Id;
        wire.Login = user.Login;
        wire.FullName = user.FullName;
        wire.Role = user.Role.ToString();
        wire.DepartmentId = user.DepartmentId;
        wire.IsActive = user.IsActive;
        wire.FailedLoginAttempts = user.FailedLoginAttempts;
        wire.LockedUntil = WireFormats.FormatTimestamp(user.LockedUntil);
        wire.Locked = user.Locked;
        return wire;
    }

    /// <summary>Учётные записи списком в wire-форму.</summary>
    /// <param name="users">Доменные учётные записи.</param>
    /// <returns>Массив проводных форм учётных записей без хешей паролей.</returns>
    public static UserWire[] FromUsers(IEnumerable<User> users)
    {
        var result = new List<UserWire>();
        foreach (var user in users)
        {
            result.Add(FromUser(user));
        }

        return result.ToArray();
    }

    /// <summary>Подразделение в wire-форму.</summary>
    /// <param name="department">Доменное подразделение.</param>
    /// <returns>Проводная форма подразделения.</returns>
    public static DepartmentWire FromDepartment(Department department)
    {
        var wire = new DepartmentWire();
        wire.Id = department.Id;
        wire.Name = department.Name;
        wire.ParentId = WireFormats.FormatGuid(department.ParentId);
        return wire;
    }

    /// <summary>Подразделения списком в wire-форму.</summary>
    /// <param name="departments">Доменные подразделения.</param>
    /// <returns>Массив проводных форм подразделений.</returns>
    public static DepartmentWire[] FromDepartments(IEnumerable<Department> departments)
    {
        var result = new List<DepartmentWire>();
        foreach (var department in departments)
        {
            result.Add(FromDepartment(department));
        }

        return result.ToArray();
    }

    /// <summary>Комментарий в wire-форму.</summary>
    /// <param name="comment">Доменный комментарий.</param>
    /// <returns>Проводная форма комментария.</returns>
    public static CommentWire FromComment(Comment comment)
    {
        var wire = new CommentWire();
        wire.Id = comment.Id;
        wire.ReportId = comment.ReportId;
        wire.ManagerId = comment.ManagerId;
        wire.Text = comment.Text;
        wire.CreatedAt = WireFormats.FormatTimestamp(comment.CreatedAt);
        return wire;
    }

    /// <summary>Комментарии списком в wire-форму.</summary>
    /// <param name="comments">Доменные комментарии.</param>
    /// <returns>Массив проводных форм комментариев.</returns>
    public static CommentWire[] FromComments(IEnumerable<Comment> comments)
    {
        var result = new List<CommentWire>();
        foreach (var comment in comments)
        {
            result.Add(FromComment(comment));
        }

        return result.ToArray();
    }

    /// <summary>Расчётный период в wire-форму.</summary>
    /// <param name="closure">Доменный расчётный период.</param>
    /// <returns>Проводная форма расчётного периода.</returns>
    public static PeriodClosureWire FromPeriodClosure(PeriodClosure closure)
    {
        var wire = new PeriodClosureWire();
        wire.Id = closure.Id;
        wire.DepartmentId = closure.DepartmentId;
        wire.Year = closure.Year;
        wire.Month = closure.Month;
        wire.IsClosed = closure.IsClosed;
        wire.ClosedAt = WireFormats.FormatTimestamp(closure.ClosedAt);
        wire.ClosedBy = WireFormats.FormatGuid(closure.ClosedBy);
        wire.ReopenReason = closure.ReopenReason;
        wire.ReopenedByUserId = WireFormats.FormatGuid(closure.ReopenedByUserId);
        return wire;
    }
}
