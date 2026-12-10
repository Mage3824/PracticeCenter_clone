namespace WorkTime.Domain.Exceptions;
/// <summary>
/// Нарушено бизнес-правило (BRxx). Исключение бросают сервисы Application, а слой Api
/// преобразует его в соответствующий HTTP-ответ.
/// </summary>
/// <returns></returns>
public class BusinessRuleException : Exception
{

    /// <summary>
    /// Создаёт нарушение одного бизнес-правила.
    /// </summary>
    /// <param name="code">Идентификатор правила, к которому относится сообщение (BRxx).</param>
    /// <param name="message">Читаемая причина, показываемая пользователю.</param>
    /// <returns></returns>
    public BusinessRuleException(string code, string message) : base(message)
    {
        this.Code = code;
    }

    /// <summary>Идентификатор правила, передаваемый вызывающему, например «BR23.1».</summary>
    /// <returns></returns>
    public string Code { get; set; }
}
