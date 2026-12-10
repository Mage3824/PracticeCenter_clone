namespace WorkTime.Application.Dto;
/// <summary>
/// Поля нового аккаунта, передаваемые в UserService.CreateUserAsync из тела запроса административного эндпоинта.
/// </summary>
/// <returns></returns>
public class CreateUserDraft
{
    /// <summary>Логин нового аккаунта; обязателен и уникален.</summary>
    /// <returns>Текст логина; null, если значение не заполнено.</returns>
    public string? Login { get; set; }

    /// <summary>Отображаемое имя в строках отчётов и списках.</summary>
    /// <returns>Текст отображаемого имени; null, если значение не заполнено.</returns>
    public string? FullName { get; set; }

    /// <summary>Открытый пароль, хешируется сразу и никогда не сохраняется (BR34).</summary>
    /// <returns>Текст открытого пароля из запроса; null, если значение не заполнено.</returns>
    public string? Password { get; set; }

    /// <summary>Имя роли как в Enums.cs; порядковый номер перечисления недопустим.</summary>
    /// <returns>Текст токена роли из UserRole; null, если значение не заполнено.</returns>
    public string? Role { get; set; }

    /// <summary>Подразделение, в которое помещён аккаунт.</summary>
    /// <returns>GUID подразделения; null, если значение не заполнено.</returns>
    public Guid? DepartmentId { get; set; }
}
