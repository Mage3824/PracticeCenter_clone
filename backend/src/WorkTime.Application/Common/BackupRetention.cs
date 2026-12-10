// BR33: только прямая работа с файловой системой, без абстракций.
namespace WorkTime.Application.Common;

/// <summary>
/// Ретенция резервных копий базы (BR33): удаляет из каталога дампы старше срока хранения.
/// </summary>
/// <remarks>
/// Провайдера база здесь не касается: возраст берётся из <c>LastWriteTimeUtc</c> файла, а
/// шаблон имён ограничивает чистку нашими копиями (<see cref="BackupFilePattern"/>), поэтому чужие
/// файлы каталога не удаляются.
/// </remarks>
public static class BackupRetention
{
    /// <summary>Имя копии, созданной реализацией дампа; только такие файлы чистятся.</summary>
    public const string BackupFilePattern = "worktime-backup-*.sql";

    /// <summary>Удаляет дампы старше границы и возвращает число удалённых файлов.</summary>
    /// <param name="directory">Каталог копий; несуществующий каталог — ноль удалённых.</param>
    /// <param name="cutoffUtc">Граница возраста (UTC): файл удалён, если его <c>LastWriteTimeUtc</c> не позже границы.</param>
    /// <param name="searchPattern">Шаблон имён файлов-копий; по умолчанию — только дампы BR33.</param>
    /// <returns>Число удалённых файлов.</returns>
    /// <remarks>
    /// Ошибки удаления (файл занят, права) передаются выше: фоновая служба логирует тик и
    /// не роняет цикл.
    /// </remarks>
    public static int PurgeOldCopies(DirectoryInfo directory, DateTimeOffset cutoffUtc, string searchPattern = BackupFilePattern)
    {
        if (!directory.Exists)
        {
            return 0;
        }

        var removed = 0;

        foreach (var file in directory.EnumerateFiles(searchPattern))
        {
            if (file.LastWriteTimeUtc > cutoffUtc)
            {
                continue;
            }

            file.Delete();
            removed++;
        }

        return removed;
    }
}
