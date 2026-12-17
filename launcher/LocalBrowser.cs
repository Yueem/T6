using System.Diagnostics;
using System.Security.Cryptography;

namespace T6Launcher;

internal static class LocalBrowser
{
    private const string ExecutableName = "360chrome.exe";
    private const string Version = "13.5.2036.0";
    // This resource slice is from the SHA-256-pinned 13.5.2036.0 installer only.
    private const int PackedOffset = 0x32dc;
    private const int PackedLength = 68_153_754;
    internal static string DirectoryPath => Path.Combine(AppContext.BaseDirectory, "Browser");

    internal static string? Find() => HasBrowserFiles(DirectoryPath)
        ? Path.Combine(DirectoryPath, ExecutableName) : null;

    private static bool HasBrowserFiles(string root) =>
        File.Exists(Path.Combine(root, ExecutableName))
        && File.Exists(Path.Combine(root, Version, "chrome.dll"))
        && File.Exists(Path.Combine(root, Version, "icudtl.dat"));

    internal static async Task InstallAsync(string installer, CancellationToken cancellation)
    {
        if (Find() is not null)
            return;
        if (Directory.Exists(DirectoryPath) || File.Exists(DirectoryPath))
            throw new InvalidOperationException(T("現有的 Browser 資料夾不完整。請先將它備份移開，再按「開始遊戲」。"));

        var tar = Path.Combine(Environment.SystemDirectory, "tar.exe");
        if (!File.Exists(tar))
            throw new InvalidOperationException(T("找不到 Windows 內建的 tar.exe。請使用含有此工具的 Windows 10 22H2 或 Windows 11。"));

        string staging = Path.Combine(AppContext.BaseDirectory, ".t6-browser-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            var packed = Path.Combine(staging, "packed.7z");
            await using (var source = File.OpenRead(installer))
            {
                byte[] hash = await SHA256.HashDataAsync(source, cancellation);
                if (source.Length != GameSetup.BrowserInstallerBytes || !GameSetup.MatchesBrowserHash(hash))
                    throw new InvalidDataException(T("360 安裝檔未通過驗證，請重新下載。"));
                source.Position = PackedOffset;
                await using var output = File.Create(packed);
                byte[] buffer = new byte[65_536];
                int remaining = PackedLength;
                while (remaining > 0)
                {
                    int count = Math.Min(remaining, buffer.Length);
                    await source.ReadExactlyAsync(buffer.AsMemory(0, count), cancellation);
                    await output.WriteAsync(buffer.AsMemory(0, count), cancellation);
                    remaining -= count;
                }
            }

            await ExtractAsync(tar, packed, staging, cancellation);
            await ExtractAsync(tar, Path.Combine(staging, "chrome.7z"), staging, cancellation);
            string extracted = Path.Combine(staging, "Chrome-bin");
            if (!HasBrowserFiles(extracted))
                throw new InvalidDataException(T("解壓後找不到完整的 360 瀏覽器檔案。"));

            await File.WriteAllTextAsync(Path.Combine(extracted, ExecutableName) + ":Zone.Identifier",
                "[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=" + GameSetup.BrowserDownload + "\r\n", cancellation);
            cancellation.ThrowIfCancellationRequested();
            try
            {
                Directory.Move(extracted, DirectoryPath);
            }
            catch (IOException) when (Find() is not null)
            {
                // Another launcher instance finished installing the same browser first.
            }
        }
        finally
        {
            try { Directory.Delete(staging, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static async Task ExtractAsync(string tar, string archive, string target, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(tar)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add("-xf");
        start.ArgumentList.Add(archive);
        start.ArgumentList.Add("-C");
        start.ArgumentList.Add(target);

        using var process = Process.Start(start) ?? throw new InvalidOperationException(T("無法啟動解壓工具。"));
        var readError = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync(cancellation);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            await process.WaitForExitAsync();
            throw;
        }

        string errors = (await readError).Trim();
        if (process.ExitCode != 0)
            throw new InvalidDataException(T("無法解壓 360 瀏覽器。\n") + errors);
    }
}
