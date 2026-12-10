// Только для тестов: не входит в поставку. Двойник контракта BR33 и фальшивое окружение хоста.
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using WorkTime.Application.Common;

namespace WorkTime.Tests.UnitTests.Fakes;

/// <summary>
/// <see cref="IDatabaseBackup"/> с учётом вызовов: тесты службы BR33 проверяют, сколько раз
/// служба обратилась к дампу и что она вернула (путь копии или null для SQLite).
/// </summary>
public sealed class FakeDatabaseBackup : IDatabaseBackup
{
    private readonly string? _path;

    /// <summary>Ошибка, которую двойник бросает вместо дампа (провайдер отказал).</summary>
    public Exception? Failure { get; init; }

    /// <summary>Число обращений к дампу.</summary>
    public int Calls { get; private set; }

    /// <summary>Задаёт путь копии (<c>null</c> — провайдер не поддерживает дамп).</summary>
    /// <param name="path">Полный путь копии или <c>null</c>.</param>
    public FakeDatabaseBackup(string? path)
    {
        _path = path;
    }

    /// <inheritdoc />
    public Task<string?> BackupAsync(CancellationToken cancellationToken)
    {
        Calls++;

        if (Failure is not null)
        {
            throw Failure;
        }

        return Task.FromResult(_path);
    }
}

/// <summary>Фальшивое окружение хоста: имя окружения и корневой каталог для пути копий BR33.</summary>
public sealed class FakeHostEnvironment : IWebHostEnvironment
{
    /// <summary>Задаёт имя окружения и корневой каталог.</summary>
    /// <param name="environmentName">Имя окружения (например <c>Testing</c>).</param>
    /// <param name="contentRootPath">Корневой каталог приложения.</param>
    public FakeHostEnvironment(string environmentName, string contentRootPath)
    {
        EnvironmentName = environmentName;
        ContentRootPath = contentRootPath;
        WebRootPath = contentRootPath;
    }

    /// <inheritdoc />
    public string ApplicationName { get; set; } = "WorkTime.Tests";

    /// <inheritdoc />
    public string EnvironmentName { get; set; }

    /// <inheritdoc />
    public string ContentRootPath { get; set; }

    /// <inheritdoc />
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

    /// <inheritdoc />
    public string WebRootPath { get; set; }

    /// <inheritdoc />
    public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
}
