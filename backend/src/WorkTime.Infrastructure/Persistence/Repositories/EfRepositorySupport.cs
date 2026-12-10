using Microsoft.EntityFrameworkCore;
using WorkTime.Domain.Exceptions;

namespace WorkTime.Infrastructure.Persistence.Repositories;

/// <summary>
/// Общая механика EF-репозиториев: определение нарушения уникальности у разных провайдеров
/// (SQLite и MySQL/Pomelo дают разные тексты) и перевод его в <see cref="BusinessRuleException"/>.
/// </summary>
/// <remarks>
/// Эталон на InMemory уникальность не обеспечивает вовсе: проверку делает сервис («прочитал, потом
/// записал»), а в БД колонки имеют UNIQUE-индексы (см. .dsh-switchman/repo-contract.md, п. 2.2).
/// Поэтому гонка двух вставок ловится здесь и превращается в ту же доменную ошибку, что бросает
/// сервис, чтобы поведение для вызывающего кода осталось прежним.
/// </remarks>
internal static class EfRepositorySupport
{
    /// <summary>
    /// Признаки нарушения уникальности: тексты ошибок SQLite и MySQL/Pomelo и имена уникальных
    /// индексов контракта («uq_»), которые встречаются в обоих текстах.
    /// </summary>
    private static readonly string[] UniqueMarkers =
    [
        "UNIQUE constraint failed",
        "Duplicate entry",
        "unique constraint",
        "uq_",
    ];

    /// <summary>
    /// Маркеры ошибки нарушения внешнего ключа у обоих провайдеров.
    /// </summary>
    private static readonly string[] ForeignKeyMarkers =
    [
        "foreign key constraint fails",        // MySQL / Pomelo (MySqlConnector), ошибки 1217/1451/1452
        "FOREIGN KEY constraint failed",       // SQLite (Microsoft.Data.Sqlite)
        "Cannot delete or update a parent row", // MySQL: текст до маркера FK
    ];

    /// <summary>
    /// Текст исключения и всей цепочки <see cref="Exception.InnerException"/>: провайдер кладёт
    /// сообщение в inner, а <see cref="DbUpdateException"/> держит его вложенным.
    /// </summary>
    /// <param name="exception">Исключение, чью цепочку собираем.</param>
    /// <returns>Все сообщения цепочки, соединённые переводом строки.</returns>
    internal static string GetExceptionChainText(Exception exception)
    {
        var builder = new System.Text.StringBuilder();

        for (var current = exception; current is not null; current = current.InnerException)
        {
            builder.Append(current.Message).Append('\n');
        }

        return builder.ToString();
    }

    /// <summary>
    /// Нарушение уникальности (провайдер-независимо: по тексту цепочки исключений).
    /// </summary>
    /// <param name="exception">Исключение, возвращённое <c>SaveChangesAsync</c>.</param>
    /// <returns>Истина, когда ошибка вызвана UNIQUE-индексом.</returns>
    internal static bool IsUniqueViolation(DbUpdateException exception)
    {
        var text = GetExceptionChainText(exception);

        foreach (var marker in UniqueMarkers)
        {
            if (text.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Проверка «Id присвоен приложением»: эталон Guid не генерирует (_dict[entity.Id] = entity),
    /// поэтому пустой Guid у EF дал бы нарушение PK вместо понятной ошибки.
    /// </summary>
    /// <param name="id">Идентификатор, который сервис обязан прислать заполненным.</param>
    /// <param name="entityName">Имя сущности для текста ошибки.</param>
    /// <param name="reference">Строка эталона, чью семантику воспроизводим.</param>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException">Id равен <see cref="Guid.Empty"/>.</exception>
    internal static void RequireAssignedId(Guid id, string entityName, string reference)
    {
        if (id == Guid.Empty)
        {
            throw new InvalidOperationException(
                $"{entityName}: Id не присвоен (Guid.Empty). PK генерирует приложение — сервис обязан прислать Guid "
                + $"до сохранения (как в эталоне: {reference}).");
        }
    }

    /// <summary>
    /// Перевод нарушения UNIQUE в <see cref="BusinessRuleException"/> по коду нужного индекса.
    /// </summary>
    /// <param name="exception">Исключение от <c>SaveChangesAsync</c>.</param>
    /// <param name="rules">Правила «маркер → код → сообщение» для этого репозитория.</param>
    /// <returns>Доменная ошибка, либо <c>null</c>, если UNIQUE ни при чём (тогда оригинал идёт выше).</returns>
    internal static BusinessRuleException? TranslateUniqueViolation(
        DbUpdateException exception,
        IReadOnlyList<UniqueRule> rules)
    {
        if (!IsUniqueViolation(exception))
        {
            return null;
        }

        var text = GetExceptionChainText(exception);

        foreach (var rule in rules)
        {
            if (text.Contains(rule.Marker, StringComparison.OrdinalIgnoreCase))
            {
                return new BusinessRuleException(rule.Code, rule.Message);
            }
        }

        // Уникальность есть, а индекса в правилах нет: код-заглушка, чтобы не выдавать 500.
        return new BusinessRuleException(
            "UNIQUE_CONFLICT",
            "Запись нарушает уникальное ограничение хранилища.");
    }


    /// <summary>
    /// Истина, если в цепочке исключений есть ошибка внешнего ключа (RESTRICT-родитель).
    /// </summary>
    /// <param name="exception">Исключение, поднятое ExecuteDeleteAsync.</param>
    /// <returns>Истина для FK-нарушения MySQL или SQLite.</returns>
    internal static bool IsForeignKeyViolation(Exception exception)
    {
        var text = GetExceptionChainText(exception);

        foreach (var marker in ForeignKeyMarkers)
        {
            if (text.Contains(marker, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Один <c>DELETE</c> без <c>SELECT</c> и без следа в <c>ChangeTracker</c>.
    /// </summary>
    /// <typeparam name="TEntity">Тип удаляемой сущности.</typeparam>
    /// <param name="query">Запись, отобранная по критерию удаления.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    internal static async Task ExecuteDeleteAsync<TEntity>(IQueryable<TEntity> query, CancellationToken cancellationToken)
        where TEntity : class
    {
        try
        {
            await query.ExecuteDeleteAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        // Только FK-нарушение (RESTRICT-родитель) переводится в 409 DELETE_BLOCKED_BY_REFERENCES,
        // прочие сбои хранилища (сеть, таймаут, блокировка) поднимаются как есть.
        catch (Exception exception) when (IsForeignKeyViolation(exception))
        {
            throw new BusinessRuleException(
                "DELETE_BLOCKED_BY_REFERENCES",
                "Удаление заблокировано: другая запись всё ещё ссылается на эту — сначала удалите ссылки.");
        }
    }
}
