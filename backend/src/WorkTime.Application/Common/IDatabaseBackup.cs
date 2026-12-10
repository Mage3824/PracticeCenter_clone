// Контракт — в Application, реализация — в Infrastructure.
namespace WorkTime.Application.Common;

/// <summary>
/// Контракт дампа всей базы в файл (BR33). Application не знает MySQL: здесь только обещание
/// «создай копию и скажи, где она лежит», конкретный провайдер выбирает реализация.
/// </summary>
public interface IDatabaseBackup
{
    /// <summary>Дамп всей базы в файл и путь созданной копии.</summary>
    /// <param name="cancellationToken">Отменяет операцию до обращения к провайдеру.</param>
    /// <returns>
    /// Полный путь созданной копии; <c>null</c> — провайдер не поддерживает дамп файловой базы и
    /// копия не создана. <c>null</c> не является ошибкой: вызывающий пишет её как «не применимо».
    /// </returns>
    /// <remarks>
    /// Ошибки провайдера передаются выше, не глотаются: решение «логировать или падать»
    /// остаётся за вызывающим (фоновая служба пишет их в журнал и продолжает цикл).
    /// </remarks>
    Task<string?> BackupAsync(CancellationToken cancellationToken);
}
