// BR36: капча рисуется встроенными средствами без новых пакетов; каждый символ — отдельным текстовым элементом.
// Поэтому в проводном контракте нет поля с текстом ответа.
using System.Text;

namespace WorkTime.Api.Security;

/// <summary>Рендер картинки капчи: векторная картинка с символами ответа и случайными засечками/линиями, отдаваемая как закодированная строка-ссылка.</summary>
public static class CaptchaImage
{
    /// <summary>Префикс строки-ссылки на встроенную векторную картинку.</summary>
    public const string DataUriPrefix = "data:image/svg+xml;base64,";

    private const int Width = 220;

    private const int Height = 64;

    private const int FontSize = 30;

    /// <summary>Рисует векторную картинку с символами ответа и возвращает её как закодированную строку-ссылку.</summary>
    /// <param name="challengeText">Символы, которые пользователь должен прочесть с картинки.</param>
    /// <returns>Строка вида «data:image/svg+xml;base64,…».</returns>
    public static string RenderDataUri(string challengeText)
    {
        var svg = new StringBuilder();
        svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"" + Width + "\" height=\"" + Height
            + "\" viewBox=\"0 0 " + Width + " " + Height + "\">");
        svg.Append("<rect width=\"" + Width + "\" height=\"" + Height + "\" fill=\"#f2f4f7\"/>");

        // Случайные линии и засечки: одна и та же картинка отличается от предыдущей и мешает
        // простому распознаванию текста с картинки.
        for (var i = 0; i < 5; i++)
        {
            svg.Append("<line x1=\"" + Random.Shared.Next(0, Width) + "\" y1=\"" + Random.Shared.Next(0, Height)
                + "\" x2=\"" + Random.Shared.Next(0, Width) + "\" y2=\"" + Random.Shared.Next(0, Height)
                + "\" stroke=\"#8b95a5\" stroke-width=\"2\"/>");
        }

        var step = (Width - 40) / Math.Max(1, challengeText.Length);

        for (var i = 0; i < challengeText.Length; i++)
        {
            var x = 20 + i * step + Random.Shared.Next(-6, 6);
            var y = Height / 2 + Random.Shared.Next(-6, 8);
            var angle = Random.Shared.Next(-12, 12);

            svg.Append("<text x=\"" + x + "\" y=\"" + y + "\" font-family=\"monospace\" font-size=\"" + FontSize
                + "\" fill=\"#1f2a37\" transform=\"rotate(" + angle + " " + x + " " + y + ")\">"
                + System.Net.WebUtility.HtmlEncode(challengeText[i].ToString()) + "</text>");
        }

        for (var i = 0; i < 3; i++)
        {
            svg.Append("<path d=\"M" + Random.Shared.Next(0, Width) + " " + Random.Shared.Next(0, Height)
                + " Q" + Random.Shared.Next(0, Width) + " " + Random.Shared.Next(0, Height)
                + " " + Random.Shared.Next(0, Width) + " " + Random.Shared.Next(0, Height)
                + "\" stroke=\"#5b6b7f\" stroke-width=\"2\" fill=\"none\"/>");
        }

        svg.Append("</svg>");

        return DataUriPrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg.ToString()));
    }
}
