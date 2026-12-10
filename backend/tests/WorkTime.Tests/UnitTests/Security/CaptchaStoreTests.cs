// xUnit-тесты боевого хранилища проверочного кода (Api/Security/CaptchaStore.cs) и рендера
// картинки (Api/Security/CaptchaImage.cs): код гасится при любой проверке и после срока жизни.

using System.Text;
using System.Text.RegularExpressions;
using WorkTime.Api.Security;
namespace WorkTime.Tests.UnitTests.Security;

public class CaptchaStoreTests
{
    [Fact]
    public async Task CaptchaStore_CorrectAnswerPassesOnce_AndSameIdIsRejected()
    {
        var clock = new FixedTimeProvider(DateTimeOffset.UtcNow);
        var store = new CaptchaStore(clock, TimeSpan.FromMinutes(5));

        var issued = await store.IssueAsync(CancellationToken.None);

        Assert.True(await store.ValidateAsync(issued.Id, issued.ChallengeText, CancellationToken.None));
        Assert.False(await store.ValidateAsync(issued.Id, issued.ChallengeText, CancellationToken.None));
    }

    [Fact]
    public async Task CaptchaStore_WrongAnswerBurnsChallenge_CorrectAnswerAfterIsRejected()
    {
        var clock = new FixedTimeProvider(DateTimeOffset.UtcNow);
        var store = new CaptchaStore(clock, TimeSpan.FromMinutes(5));

        var issued = await store.IssueAsync(CancellationToken.None);

        Assert.False(await store.ValidateAsync(issued.Id, "ZZZZ", CancellationToken.None));
        Assert.False(await store.ValidateAsync(issued.Id, issued.ChallengeText, CancellationToken.None));
    }

    [Fact]
    public async Task CaptchaStore_ChallengeExpiresAfterTtl()
    {
        var clock = new FixedTimeProvider(DateTimeOffset.UtcNow);
        var store = new CaptchaStore(clock, TimeSpan.FromMinutes(5));

        var issued = await store.IssueAsync(CancellationToken.None);
        clock.SetUtcNow(clock.GetUtcNow() + TimeSpan.FromMinutes(6));

        Assert.False(await store.ValidateAsync(issued.Id, issued.ChallengeText, CancellationToken.None));
    }

    [Fact]
    public async Task CaptchaStore_EvictedChallengeDoesNotAccumulate()
    {
        var clock = new FixedTimeProvider(DateTimeOffset.UtcNow);
        var store = new CaptchaStore(clock, TimeSpan.FromMinutes(5));

        var stale = await store.IssueAsync(CancellationToken.None);
        clock.SetUtcNow(clock.GetUtcNow() + TimeSpan.FromMinutes(6));

        var fresh = await store.IssueAsync(CancellationToken.None);

        // Просроченный код вычищается при выдаче нового и не проходит проверку.
        Assert.NotEqual(stale.Id, fresh.Id);
        Assert.False(await store.ValidateAsync(stale.Id, stale.ChallengeText, CancellationToken.None));
        Assert.True(await store.ValidateAsync(fresh.Id, fresh.ChallengeText, CancellationToken.None));
    }
}

public class CaptchaImageTests
{
    [Fact]
    public async Task CaptchaImage_SvgCarriesReadableChallengeChars()
    {
        // Асинхронности нет, но тест остаётся async-совместим с остальными.
        await Task.Yield();

        var image = CaptchaImage.RenderDataUri("ABCD");

        Assert.StartsWith(CaptchaImage.DataUriPrefix, image);

        var svg = Encoding.UTF8.GetString(Convert.FromBase64String(image.Substring(CaptchaImage.DataUriPrefix.Length)));

        Assert.StartsWith("<svg", svg);
        Assert.Contains("</svg>", svg);

        // Символы ответа читаются из <text>-элементов: текст ответа наружу не отдаётся отдельно.
        var chars = Regex.Matches(svg, "<text[^>]*>([A-Z0-9]+)</text>");
        Assert.Equal(4, chars.Count);
        Assert.Equal("ABCD", string.Concat(chars.Select(match => match.Groups[1].Value)));
    }
}
