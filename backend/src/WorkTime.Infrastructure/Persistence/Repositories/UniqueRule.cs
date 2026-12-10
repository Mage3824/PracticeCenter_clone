namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// Правило перевода нарушения UNIQUE в доменную ошибку: маркер индекса/колонки из текста
/// исключения провайдера, код бизнес-правила и сообщение в том же формате, что у эталона.
/// </summary>
/// <param name="Marker">Подстрока, которую ищем в тексте исключения (имя индекса или «таблица.колонка»).</param>
/// <param name="Code">Код <see cref="WorkTime.Domain.Exceptions.BusinessRuleException.Code"/>, совпадающий с кодом эталонного сервиса.</param>
/// <param name="Message">Человекочитаемое сообщение на русском, как в сервисах Application.</param>
/// <returns></returns>
internal sealed record UniqueRule(string Marker, string Code, string Message);
