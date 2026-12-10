// BR33: дамп выполняется управляемым кодом через MySqlBackup.NET поверх уже присутствующего
// MySqlConnector — не требует внешних утилит дампа MySQL и Docker на хосте.
using System.Data;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;
using WorkTime.Application.Common;

namespace WorkTime.Infrastructure.Persistence.Backup;

/// <summary>
/// Резервная копия MySQL-базы через MySqlBackup.NET (BR33): дамп всей базы в SQL-файл.
/// </summary>
/// <remarks>
/// Провайдер определяется по соединению контекста: <c>MySqlConnection</c> (MySQL/Pomelo) — дамп,
/// любой другой (SQLite в Testing и Development-без-MySQL) — <c>null</c>, копия не создаётся.
/// Соединение берётся из <see cref="ApplicationDbContext"/>, поэтому контекст с временем
/// жизни Scoped остаётся владельцем соединения; реализация только открывает его при
/// закрытом состоянии и не закрывает.
/// Ошибки провайдера передаются выше — логирует вызывающий.
/// </remarks>
public sealed class MySqlDatabaseBackup : IDatabaseBackup
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _time;
    private readonly DirectoryInfo _directory;

    /// <summary>Создаёт копировщика базы для заданного каталога копий.</summary>
    /// <param name="db">Контекст EF: источник соединения и имя базы для дампа.</param>
    /// <param name="time">Серверное время: из него берётся метка имени файла копии.</param>
    /// <param name="directory">Каталог копий (абсолютный путь); создаётся при необходимости.</param>
    /// <returns></returns>
    public MySqlDatabaseBackup(ApplicationDbContext db, TimeProvider time, DirectoryInfo directory)
    {
        _db = db;
        _time = time;
        _directory = directory;
    }

    /// <summary>
    /// Дамп всей базы в SQL-файл каталога копий через MySqlBackup.NET.
    /// </summary>
    /// <param name="cancellationToken">Отменяет операцию до обращения к провайдеру.</param>
    /// <returns>
    /// Полный путь созданной копии; <c>null</c> — соединение не MySQL (например SQLite), копия не создаётся.
    /// </returns>
    public async Task<string?> BackupAsync(CancellationToken cancellationToken)
    {
        var connection = _db.Database.GetDbConnection();

        if (connection is not MySqlConnection mysqlConnection)
        {
            return null;
        }

        Directory.CreateDirectory(_directory.FullName);

        var fileName = $"worktime-backup-{_time.GetUtcNow().LocalDateTime:yyyyMMdd-HHmmss}.sql";
        var filePath = Path.GetFullPath(Path.Combine(_directory.FullName, fileName));

        if (mysqlConnection.State != ConnectionState.Open)
        {
            await mysqlConnection.OpenAsync(cancellationToken);
        }

        using var command = mysqlConnection.CreateCommand();
        using var backup = new MySqlBackup(command);

        backup.ExportToFile(filePath);

        return filePath;
    }
}
