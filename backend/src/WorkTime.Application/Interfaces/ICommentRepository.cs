using WorkTime.Domain.Entities;
namespace WorkTime.Application.Interfaces;

/// <summary>
/// Хранилище комментариев менеджеров к отчётам (BR13).
/// </summary>
public interface ICommentRepository
{
    /// <summary>
    /// Комментарий по идентификатору или null, если он отсутствует.
    /// </summary>
    /// <param name="id">Идентификатор комментария.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Комментарий или null.</returns>
    Task<Comment?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Комментарии одного рабочего дня, ключ — идентификатор комментария.
    /// </summary>
    /// <param name="workDayId">День, комментарии которого нужны.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns>Комментарии, ключ — идентификатор комментария.</returns>
    Task<Dictionary<Guid, Comment>> GetAllForWorkDayAsync(Guid workDayId, CancellationToken cancellationToken);

    /// <summary>
    /// Сохраняет комментарий.
    /// </summary>
    /// <param name="comment">Комментарий для сохранения.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task SaveAsync(Comment comment, CancellationToken cancellationToken);

    /// <summary>
    /// Окончательное удаление комментария.
    /// </summary>
    /// <param name="id">Идентификатор удаляемого комментария.</param>
    /// <param name="cancellationToken">Отменяет вызов хранилища.</param>
    /// <returns></returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
