using System.IO.Compression;
using System.Security.Cryptography;

namespace T6Launcher;

internal static class GameSetup
{
    internal const string BrowserDownload = "https://down.360safe.com/cse/360cse_13.5.2036.0.exe";
    internal const long BrowserInstallerBytes = 70_617_616;
    private const string BrowserInstallerHash = "e1ec4c7b4450c79bb9e3636e20c2f2b01b7619032d0f031eb2733c8344fc34fc";
    private const string FlashRevision = "0f055ea3077e8641763604347da7f9bee5ca244b";
    private const string FlashDownload = "https://raw.githubusercontent.com/Yueem/T6/" + FlashRevision + "/ppflash.zip";
    private const string FlashBackup = "https://api.github.com/repos/Yueem/T6/contents/ppflash.zip?ref=" + FlashRevision;
    internal const long FlashZipBytes = 9_210_715;
    private const int MaximumFlashZipBytes = 16 * 1024 * 1024;
    internal readonly record struct FlashProgress(string Status, long? Received);
    internal sealed class FlashDownloadException(string message) : IOException(message) { }
    private const string FlashZipHash = "1b2c9fd7f17f0577f1b1cb961312534dc5f0c856f439bddcd34656ff1e510bb6";
    private const string FlashVersion = "29_0_0_171";
    private static readonly (string Name, string Hash)[] FlashFiles =
    [
        ("manifest.json", "bfada0581baa470a64f492a8eeec49fa8a07ed2c591ea5aa6db7263661288adb"),
        ("pepflashplayer32_29_0_0_171.dll", "ea05eb57b74382b9882407cb3b4c86cdbf0f4dbab3a0747bf1793a23b2b8215d"),
    ];

    internal static readonly string DataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "T6Launcher");
    internal static string BrowserInstallerPath => Path.Combine(
        AppContext.BaseDirectory, "360cse_13.5.2036.0.exe");
    private static string FlashPath(string browser) =>
        Path.Combine(Path.GetDirectoryName(browser)!, "components", "ppflash", FlashVersion);

    internal static bool MatchesBrowserHash(byte[] hash) => MatchesHash(hash, BrowserInstallerHash);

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
                throw new InvalidDataException(T("官方下載檔案大小與預期不符。"));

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
            throw new TimeoutException(T("官方伺服器 30 秒沒有回應。請稍後再試。"));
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
                throw new InvalidDataException(T("官方下載檔案大小與預期不符。"));
            await output.WriteAsync(buffer.AsMemory(0, count), cancellation);
            hash.AppendData(buffer, 0, count);
            if (received - lastReported >= 262_144 || received == BrowserInstallerBytes)
            {
                progress.Report(received);
                lastReported = received;
            }
        }

        if (received != BrowserInstallerBytes)
            throw new InvalidDataException(T("安裝程式下載不完整。請重試。"));
        if (!MatchesBrowserHash(hash.GetHashAndReset()))
            throw new InvalidDataException(T("360 安裝程式未通過 SHA-256 驗證。"));
    }

    internal static bool InstallerReady(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return MatchesBrowserHash(SHA256.HashData(stream));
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

    internal static async Task InstallFlashAsync(string browser, string? localZip = null,
        IProgress<FlashProgress>? progress = null)
    {
        string target = FlashPath(browser);
        if (FlashReady(browser))
            return;
        if (Directory.Exists(target))
            throw new InvalidOperationException(T("已有 Flash 版本資料夾，但檔案未通過檢查。請先關閉遊戲瀏覽器，再備份並移走該資料夾後重試。\n") + target);

        byte[] bytes = await LoadFlashZipAsync(localZip, progress).ConfigureAwait(false);
        progress?.Report(new FlashProgress(T("正在安裝 Flash…"), FlashZipBytes));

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
                    ?? throw new InvalidDataException(T("Flash 壓縮檔缺少必要檔案。"));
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

    private static async Task<byte[]> LoadFlashZipAsync(string? localZip, IProgress<FlashProgress>? progress)
    {
        string nearbyZip = Path.Combine(AppContext.BaseDirectory, "ppflash.zip");
        if (localZip is not null || File.Exists(nearbyZip))
        {
            progress?.Report(new FlashProgress(T("正在讀取並驗證本機 Flash ZIP…"), null));
            await using var file = File.OpenRead(localZip ?? nearbyZip);
            if (file.Length is <= 0 or > MaximumFlashZipBytes)
                throw new InvalidDataException(T("本機 Flash ZIP 的檔案大小不符，請選用專案提供的 ppflash.zip。"));
            var bytes = new byte[(int)file.Length];
            await file.ReadExactlyAsync(bytes);
            if (!MatchesHash(SHA256.HashData(bytes), FlashZipHash))
                throw new InvalidDataException(T("本機 Flash ZIP 未通過完整性驗證，請選用專案提供的 ppflash.zip。"));
            return bytes;
        }

        using var client = new HttpClient
        {
            Timeout = Timeout.InfiniteTimeSpan,
        };
        return await DownloadFlashZipAsync(client, progress);
    }

    internal static async Task<byte[]> DownloadFlashZipAsync(HttpClient client,
        IProgress<FlashProgress>? progress = null)
    {
        var errors = new List<string>();
        foreach (var (url, label, accept) in new[]
        {
            (FlashDownload, T("GitHub 檔案站"), "application/octet-stream"),
            (FlashBackup, "GitHub API", "application/vnd.github.raw+json"),
        })
        {
            try
            {
                progress?.Report(new FlashProgress(F($"正在連線至 {label}…"), null));
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.UserAgent.ParseAdd("T6Launcher/0.2.8");
                request.Headers.Accept.ParseAdd(accept);
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
                using var response = await client.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                response.EnsureSuccessStatusCode();
                await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
                using var buffer = new MemoryStream((int)FlashZipBytes);
                var chunk = new byte[65_536];
                progress?.Report(new FlashProgress(F($"{label}下載中"), 0));
                long reported = 0;
                while (true)
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(25));
                    int read = await stream.ReadAsync(chunk.AsMemory(), timeout.Token);
                    if (read == 0)
                        break;
                    if (buffer.Length + read > MaximumFlashZipBytes)
                        throw new InvalidDataException(T("檔案大小不符"));
                    buffer.Write(chunk, 0, read);
                    if (buffer.Length - reported >= 131_072 || buffer.Length == FlashZipBytes)
                    {
                        reported = buffer.Length;
                        progress?.Report(new FlashProgress(F($"{label}下載中"), reported));
                    }
                }
                byte[] bytes = buffer.ToArray();
                progress?.Report(new FlashProgress(T("正在驗證 Flash ZIP…"), buffer.Length));
                if (MatchesHash(SHA256.HashData(bytes), FlashZipHash))
                    return bytes;
                errors.Add(F($"{label}未通過檔案驗證"));
            }
            catch (HttpRequestException error)
            {
                var reason = error.StatusCode is { } status ? $"HTTP {(int)status}" : error.HttpRequestError switch
                {
                    HttpRequestError.NameResolutionError => T("無法解析網址"),
                    HttpRequestError.SecureConnectionError => T("HTTPS 連線失敗"),
                    _ => T("連線失敗"),
                };
                errors.Add($"{label} {reason}");
            }
            catch (OperationCanceledException)
            {
                errors.Add(F($"{label}下載逾時"));
            }
            catch (InvalidDataException error)
            {
                errors.Add($"{label} {error.Message}");
            }
            catch (IOException)
            {
                errors.Add(F($"{label}下載中斷"));
            }
        }

        throw new FlashDownloadException(T("無法從 GitHub 取得通過驗證的 Flash 檔案。\n")
            + string.Join("、", errors) + "。");
    }

    private static bool MatchesHash(byte[] actual, string expected) =>
        Convert.ToHexString(actual).Equals(expected, StringComparison.OrdinalIgnoreCase);
}
