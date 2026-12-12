using System.Text.Json;

namespace T6Launcher;

internal static class PortalLogin
{
    private const string ExtensionId = "mnbblpnplnhggaipmgfkeeodiccmhpao";

    internal const string ExtensionOrigin = "chrome-extension://" + ExtensionId;

    internal static string StartPage(int route, string handoff) =>
        $"{ExtensionOrigin}/Start.html?line={route}#{Uri.EscapeDataString(handoff)}";

    internal static string PrepareExtension(IReadOnlyList<string> routes)
    {
        var destination = Path.Combine(GameSetup.DataPath, "PortalBridge-2");
        Directory.CreateDirectory(destination);
        var assembly = typeof(PortalLogin).Assembly;
        foreach (string name in new[] { "Manifest.json", "Background.js", "PortalPage.js", "Start.html", "Start.js" })
        {
            using var resource = assembly.GetManifestResourceStream($"T6Launcher.Portal.{name}")
                ?? throw new IOException("登入轉接檔案缺失。");
            WriteIfChanged(Path.Combine(destination, name == "Manifest.json" ? "manifest.json" : name), resource);
        }

        var data = System.Text.Encoding.UTF8.GetBytes("const T6_ROUTES = " + JsonSerializer.Serialize(routes) + ";\n");
        using var routeScript = new MemoryStream(data);
        WriteIfChanged(Path.Combine(destination, "Routes.js"), routeScript);
        return destination;
    }

    private static void WriteIfChanged(string path, Stream source)
    {
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        byte[] data = buffer.ToArray();
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(data))
            return;

        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(pending, data);
            File.Move(pending, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(pending))
                File.Delete(pending);
        }
    }
}
