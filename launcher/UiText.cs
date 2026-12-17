global using static T6Launcher.UiText;

using System.Globalization;
using System.Text.Json;

namespace T6Launcher;

internal static class UiText
{
    private const string Traditional = "zh-Hant";
    private const string Simplified = "zh-Hans";
    internal static string Language { get; } = ReadLanguage();
    internal static string UiFont => Language == Simplified ? "Microsoft YaHei UI" : "Microsoft JhengHei UI";

    private static readonly Lazy<Dictionary<string, string>> Translations = new(() =>
    {
        if (Language != Simplified)
            return new(StringComparer.Ordinal);
        using var stream = typeof(UiText).Assembly.GetManifestResourceStream("T6Launcher.zh-Hans.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    });

    internal static string T(string text) => Translations.Value.TryGetValue(text, out var translation) ? translation : text;

    internal static string F(FormattableString text) =>
        string.Format(CultureInfo.CurrentCulture, T(text.Format), text.GetArguments());

    internal static void ConfigureUiCulture()
    {
        var culture = CultureInfo.GetCultureInfo(Language == Simplified ? "zh-CN" : "zh-TW");
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    internal static string BrowserLocaleScript() =>
        $"const T6_LANGUAGE = {JsonSerializer.Serialize(Language)};\n"
        + $"const T6_TRANSLATIONS = {JsonSerializer.Serialize(Translations.Value)};\n"
        + "const t6Text = value => T6_TRANSLATIONS[value] ?? value;\n";

    private static string ReadLanguage()
    {
        try
        {
            using var reader = File.OpenText(Path.Combine(AppContext.BaseDirectory, "LauncherLanguage.txt"));
            return string.Equals(reader.ReadLine()?.Trim(), Simplified, StringComparison.OrdinalIgnoreCase)
                ? Simplified : Traditional;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return Traditional;
        }
    }
}
