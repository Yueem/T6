using System.IO.Compression;
using System.Security.Cryptography;

namespace T6Launcher;

internal static class GameSetup
{
    private const string BrowserDownload = "https://down.360safe.com/cse/360cse_13.5.2036.0.exe";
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

    internal static void SaveBrowser(string path)
    {
        Directory.CreateDirectory(DataPath);
        File.WriteAllText(BrowserSetting, path);
    }

    internal static async Task<string> DownloadBrowserInstallerAsync()
    {
        var folder = Path.Combine(DataPath, "Installers");
        Directory.CreateDirectory(folder);
        var destination = Path.Combine(folder, "360cse_13.5.2036.0.exe");
        if (InstallerReady(destination))
            return destination;

        using var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(4),
            MaxResponseContentBufferSize = 150_000_000,
        };
        byte[] bytes = await client.GetByteArrayAsync(BrowserDownload);
        if (!MatchesHash(SHA256.HashData(bytes), BrowserInstallerHash))
            throw new InvalidDataException("360 安裝程式未通過 SHA-256 驗證，請勿執行該檔案。");

        var partial = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".download");
        try
        {
            await File.WriteAllBytesAsync(partial, bytes);
            // Keep Windows' normal checks for files downloaded from the internet.
            await File.WriteAllTextAsync(partial + ":Zone.Identifier",
                "[ZoneTransfer]\r\nZoneId=3\r\nHostUrl=" + BrowserDownload + "\r\n");
            File.Move(partial, destination, overwrite: true);
            return destination;
        }
        finally
        {
            File.Delete(partial);
        }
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
