// BR36: контракт CAPTCHA для Application-слоя — сам рисунок генерирует слой Api, хранилище работает с текстом вопроса.
namespace WorkTime.Application.Common;

/// <summary>
/// Хранилище одноразовых вопросов CAPTCHA (BR36): выдаёт вопрос и проверяет ответ на него.
/// Вопрос гасится при любой проверке — верной или нет, — поэтому повторная проверка отвергается.
/// </summary>
public interface ICaptchaStore
{
    /// <summary>Выдаёт новый одноразовый вопрос CAPTCHA.</summary>
    /// <param name="cancellationToken">Отменяет операцию хранилища.</param>
    /// <returns>Идентификатор вопроса и открытый текст ожидаемого ответа (рисунок создаёт слой Api).</returns>
    Task<(Guid Id, string ChallengeText)> IssueAsync(CancellationToken cancellationToken);

    /// <summary>Проверяет ответ на вопрос и гасит его независимо от результата.</summary>
    /// <param name="id">Идентификатор вопроса из предыдущего ответа; пустой Guid отвергается.</param>
    /// <param name="answer">Ответ пользователя; если ответ не задан, проверка отвергается.</param>
    /// <param name="cancellationToken">Отменяет операцию хранилища.</param>
    /// <returns>Возвращает true только если вопрос не просрочен и ответ совпадает.</returns>
    Task<bool> ValidateAsync(Guid id, string? answer, CancellationToken cancellationToken);
}
