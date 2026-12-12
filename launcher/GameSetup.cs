using System.IO.Compression;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace T6Launcher;

internal static class GameSetup
{
    internal const string BrowserDownload = "https://down.360safe.com/cse/360cse_13.5.2036.0.exe";
    internal const long BrowserInstallerBytes = 70_617_616;
    private const string BrowserInstallerHash = "e1ec4c7b4450c79bb9e3636e20c2f2b01b7619032d0f031eb2733c8344fc34fc";
    private const string FlashDownload = "https://raw.githubusercontent.com/Yueem/T6/0f055ea3077e8641763604347da7f9bee5ca244b/ppflash.zip";
    private const string FlashZipHash = "1b2c9fd7f17f0577f1b1cb961312534dc5f0c856f439bddcd34656ff1e510bb6";
    private const string FlashVersion = "29_0_0_171";
    private static readonly string[] BrowserNames = ["360chrome.exe", "360cse.exe"];
    private static readonly (string Name, string Hash)[] FlashFiles =
    [
        ("manifest.json", "bfada0581baa470a64f492a8eeec49fa8a07ed2c591ea5aa6db7263661288adb"),
        ("pepflashplayer32_29_0_0_171.dll", "ea05eb57b74382b9882407cb3b4c86cdbf0f4dbab3a0747bf1793a23b2b8215d"),
    ];

    internal static readonly string DataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "T6Launcher");
    internal static string BrowserInstallerPath => Path.Combine(
        AppContext.BaseDirectory, "360cse_13.5.2036.0.exe");
    private static string BrowserSetting => Path.Combine(DataPath, "browser.txt");
    private static string FlashPath(string browser) =>
        Path.Combine(Path.GetDirectoryName(browser)!, "components", "ppflash", FlashVersion);

    internal static bool IsBrowser(string? path) => !string.IsNullOrWhiteSpace(path)
        && Path.IsPathFullyQualified(path)
        && BrowserNames.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
        && File.Exists(path);

    internal static string? FindBrowser()
    {
        try
        {
            if (File.Exists(BrowserSetting))
            {
                var saved = File.ReadAllText(BrowserSetting).Trim();
                if (IsBrowser(saved))
                    return saved;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        var registered = FindRegisteredBrowser();
        if (registered is not null)
            return registered;

        string[] roots =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        ];

        foreach (var root in roots.Where(path => !string.IsNullOrEmpty(path)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            foreach (var subdirectory in new[] { "360Chrome", Path.Combine("360", "360Chrome") })
            {
                var application = Path.Combine(root, subdirectory, "Chrome", "Application");
                foreach (var name in BrowserNames)
                {
                    string candidate = Path.Combine(application, name);
                    if (IsBrowser(candidate))
                        return candidate;
                }
            }
        }
        return null;
    }

    private static string? FindRegisteredBrowser()
    {
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                try
                {
                    using var root = RegistryKey.OpenBaseKey(hive, view);
                    foreach (var name in BrowserNames)
                    {
                        using var registered = root.OpenSubKey(
                            @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + name);
                        string? executable = (registered?.GetValue(null) as string)?.Trim().Trim('"');
                        if (IsBrowser(executable))
                            return executable;
                    }

                    using var programs = root.OpenSubKey(
                        @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
                    if (programs is null)
                        continue;
                    foreach (var key in programs.GetSubKeyNames())
                    {
                        using var installed = programs.OpenSubKey(key);
                        var title = (installed?.GetValue("DisplayName") as string) ?? "";
                        if (!title.Contains("360", StringComparison.OrdinalIgnoreCase)
                            || !(title.Contains("极速") || title.Contains("極速")
                                || title.Contains("Extreme", StringComparison.OrdinalIgnoreCase)))
                            continue;

                        var folder = (installed?.GetValue("InstallLocation") as string)?.Trim().Trim('"');
                        if (string.IsNullOrEmpty(folder) || !Path.IsPathFullyQualified(folder))
                            continue;
                        foreach (var application in new[] { folder, Path.Combine(folder, "Application"),
                            Path.Combine(folder, "Chrome", "Application") })
                        {
                            foreach (var name in BrowserNames)
                            {
                                string candidate = Path.Combine(application, name);
                                if (IsBrowser(candidate))
                                    return candidate;
                            }
                        }
                    }
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException
                    or System.Security.SecurityException)
                {
                    // Continue with the other registry views and common installation folders.
                }
            }
        }
        return null;
    }

    internal static void SaveBrowser(string path)
    {
        Directory.CreateDirectory(DataPath);
        File.WriteAllText(BrowserSetting, path);
    }

    internal static async Task<string> DownloadBrowserInstallerAsync(
        IProgress<long> progress, CancellationToken cancellation)
    {
        var destination = BrowserInstallerPath;
        var folder = Path.GetDirectoryName(destination)!;
        Directory.CreateDirectory(folder);
        if (InstallerReady(destination))
            return destination;

        using var client = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        using var stalled = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var wait = TimeSpan.FromSeconds(30);
        var partial = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".download");
        try
        {
            stalled.CancelAfter(wait);
            using var response = await client.GetAsync(BrowserDownload,
                HttpCompletionOption.ResponseHeadersRead, stalled.Token);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is long length && length != BrowserInstallerBytes)
                throw new InvalidDataException("官方下載檔案大小與預期不符。");

            await using var source = await response.Content.ReadAsStreamAsync(stalled.Token);
            await using (var output = new FileStream(partial, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, bufferSize: 65_536, useAsync: true))
            {
                await CopyBrowserInstallerAsync(source, output, progress, stalled, wait, cancellation);
            }

            // Keep Windows' normal checks for files downloaded from the internet.
            await File.WriteAllTextAsync(partial + ":Zone.Identifier",
                "[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=" + BrowserDownload + "\r\n", cancellation);
            cancellation.ThrowIfCancellationRequested();
            File.Move(partial, destination, overwrite: true);
            return destination;
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            throw new TimeoutException("官方伺服器 30 秒沒有回應。你可以重試或改用瀏覽器下載。");
        }
        finally
        {
            File.Delete(partial);
        }
    }

    private static async Task CopyBrowserInstallerAsync(Stream source, Stream output, IProgress<long> progress,
        CancellationTokenSource stalled, TimeSpan wait, CancellationToken cancellation)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[65_536];
        long received = 0;
        long lastReported = 0;
        progress.Report(0);
        while (true)
        {
            stalled.CancelAfter(wait);
            int count = await source.ReadAsync(buffer.AsMemory(), stalled.Token);
            stalled.CancelAfter(Timeout.InfiniteTimeSpan);
            if (count == 0)
                break;
            received += count;
            if (received > BrowserInstallerBytes)
                throw new InvalidDataException("官方下載檔案大小與預期不符。");
            await output.WriteAsync(buffer.AsMemory(0, count), cancellation);
            hash.AppendData(buffer, 0, count);
            if (received - lastReported >= 262_144 || received == BrowserInstallerBytes)
            {
                progress.Report(received);
                lastReported = received;
            }
        }

        if (received != BrowserInstallerBytes)
            throw new InvalidDataException("安裝程式下載不完整。請重試。");
        if (!MatchesHash(hash.GetHashAndReset(), BrowserInstallerHash))
            throw new InvalidDataException("360 安裝程式未通過 SHA-256 驗證。");
    }

    internal static bool InstallerReady(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return MatchesHash(SHA256.HashData(stream), BrowserInstallerHash);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static bool FlashReady(string browser)
    {
        try
        {
            return FlashFiles.All(file =>
            {
                using var stream = File.OpenRead(Path.Combine(FlashPath(browser), file.Name));
                return MatchesHash(SHA256.HashData(stream), file.Hash);
            });
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static async Task InstallFlashAsync(string browser)
    {
        string target = FlashPath(browser);
        if (FlashReady(browser))
            return;
        if (Directory.Exists(target))
            throw new InvalidOperationException("已有 Flash 版本資料夾，但檔案未通過檢查。請先關閉遊戲瀏覽器，再備份並移走該資料夾後重試。\n" + target);

        using var client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(90),
            MaxResponseContentBufferSize = 16 * 1024 * 1024,
        };
        byte[] bytes = await client.GetByteArrayAsync(FlashDownload);
        if (!MatchesHash(SHA256.HashData(bytes), FlashZipHash))
            throw new InvalidDataException("Flash 下載檔案沒有通過驗證，設定已停止。");

        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        var parent = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        var staging = Directory.CreateTempSubdirectory("t6-flash-");
        var destinationStaging = Path.Combine(parent, staging.Name);
        try
        {
            Directory.CreateDirectory(destinationStaging);
            foreach (var file in FlashFiles)
            {
                var entry = zip.GetEntry($"ppflash/{FlashVersion}/{file.Name}")
                    ?? throw new InvalidDataException("Flash 壓縮檔缺少必要檔案。");
                entry.ExtractToFile(Path.Combine(destinationStaging, file.Name));
            }
            Directory.Move(destinationStaging, target);
        }
        finally
        {
            try
            {
                if (Directory.Exists(destinationStaging))
                    Directory.Delete(destinationStaging, recursive: true);
                staging.Delete();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static bool MatchesHash(byte[] actual, string expected) =>
        Convert.ToHexString(actual).Equals(expected, StringComparison.OrdinalIgnoreCase);
}
