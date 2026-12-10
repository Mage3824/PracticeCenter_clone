using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
namespace WorkTime.Application.Common;

/// <summary>
/// Хеширование паролей Argon2id (BR34). Сохраняемое значение — строка хеша, включающая
/// параметры и соль, поэтому проверка не требует дополнительного учёта.
/// </summary>
public static class PasswordHasher
{
    // Минимальные параметры по общепринятым рекомендациям; их можно подстроить под ~0.5 с на целевом
    // железе.
    private const int SaltSize = 16;          // 16 байт (128 бит)
    private const int HashSize = 32;          // 32 байта (256 бит)
    private const int MemorySize = 19456;     // 19 МиБ (в КиБ)
    private const int Iterations = 2;         // t=2
    private const int Parallelism = 1;        // p=1

    // Границы для сверки чужой строки хеша: ограничивают память, время счёта и размеры соли и хеша.
    private const int MaxMemoryKiB = 65_536;  // 64 МиБ
    private const int MaxIterations = 10;
    private const int MaxParallelism = 16;
    private const int MinSaltBytes = 8;
    private const int MaxSaltBytes = 64;
    private const int MinHashBytes = 16;
    private const int MaxHashBytes = 64;

    /// <summary>
    /// Хеширует открытый пароль с текущими параметрами и возвращает строку для сохранения.
    /// </summary>
    /// <param name="password">Открытый пароль; null трактуется как пустой, но не как ошибка.</param>
    /// <returns>Строка хеша "$argon2id$v=19$m=..,t=..,p=..$salt$hash"; соль и хеш записаны Convert.ToBase64String без завершающих «=».</returns>
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = HashPassword(password, salt);

        return $"$argon2id$v=19$m={MemorySize},t={Iterations},p={Parallelism}${Convert.ToBase64String(salt).TrimEnd('=')}${Convert.ToBase64String(hash).TrimEnd('=')}";
    }

    /// <summary>
    /// Проверяет открытый пароль против сохранённой строки хеша сравнением за постоянное время.
    /// </summary>
    /// <param name="password">Открытый пароль для проверки; null трактуется как пустой.</param>
    /// <param name="storedHash">Строка хеша, полученная <see cref="Hash"/>.</param>
    /// <returns>true, если пароль совпадает; false для некорректной строки или параметров вне границ.</returns>
    /// <remarks>Границы параметров и размера не дают проверке обработать враждебную строку хеша огромного размера; исключений не бросается.</remarks>
    public static bool Verify(string password, string storedHash)
    {
        try
        {
            var parts = storedHash.Split('$');
            if (parts.Length != 6 || parts[1] != "argon2id" || parts[2] != "v=19")
            {
                return false;
            }

            var paramParts = parts[3].Split(',');
            var parameters = new Dictionary<string, int>();
            foreach (var part in paramParts)
            {
                var kv = part.Split('=');
                if (kv.Length == 2 && int.TryParse(kv[1], out var value))
                {
                    parameters[kv[0]] = value;
                }
            }

            if (!parameters.TryGetValue("m", out var memory) ||
                !parameters.TryGetValue("t", out var iterations) ||
                !parameters.TryGetValue("p", out var parallelism))
            {
                return false;
            }

            // Верхние границы параметров: сверка не должна выделять память и считать по
            // чужой враждебно большой строке. Снаружи диапазона — хеш не совпадает.
            if (memory < 1 || memory > MaxMemoryKiB ||
                iterations < 1 || iterations > MaxIterations ||
                parallelism < 1 || parallelism > MaxParallelism)
            {
                return false;
            }

            var saltBase64 = parts[4];
            var salt = Convert.FromBase64String(PadBase64(saltBase64));

            var expectedHashBase64 = parts[5];
            var expectedHash = Convert.FromBase64String(PadBase64(expectedHashBase64));

            if (salt.Length < MinSaltBytes || salt.Length > MaxSaltBytes ||
                expectedHash.Length < MinHashBytes || expectedHash.Length > MaxHashBytes)
            {
                return false;
            }

            var actualHash = HashPassword(password, salt, memory, iterations, parallelism);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch (Exception)
        {
            // Любая некорректная или легаси-строка не должна совпасть с хешем.
            return false;
        }
    }

    private static byte[] HashPassword(string password, byte[] salt, int memorySize = MemorySize, int iterations = Iterations, int parallelism = Parallelism)
    {
        // Публичные методы не бросают исключений: null трактуется как пустая строка, а не как ArgumentNullException.
        using var argon2 = new Argon2id(Encoding.UTF8.GetBytes(password ?? string.Empty))
        {
            Salt = salt,
            MemorySize = memorySize,      // в КиБ
            Iterations = iterations,      // стоимость по времени (t)
            DegreeOfParallelism = parallelism // p
        };

        return argon2.GetBytes(HashSize);
    }

    // Дописывает «=» до кратности 4 символов: Convert.FromBase64String её требует.
    private static string PadBase64(string base64)
    {
        switch (base64.Length % 4)
        {
            case 2: return base64 + "==";
            case 3: return base64 + "=";
            default: return base64;
        }
    }
}
