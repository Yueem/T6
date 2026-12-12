using System.ComponentModel;
using System.Diagnostics;

namespace T6Launcher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherForm());
    }
}

internal sealed partial class LauncherForm : Form
{
    private static readonly (string Name, string Url)[] Entrances =
    [
        ("第六大陸", "http://a1.this6.com/"),
        ("移動入口 T1", "http://t1.7juju.com/"),
        ("移動入口 T2", "http://t2.7juju.com/"),
        ("海外入口 HK", "http://hk.7juju.com/"),
    ];

    private string? browser;
    private string? browserInstaller;
    private bool preparingGame;
    private bool installingBrowser;
    private bool configuring;
    private CancellationTokenSource? browserDownload;
    private bool downloadingBrowser => browserDownload is not null;
    private string browserDownloadStatus = "";

    internal LauncherForm()
    {
        BuildInterface();
        FormClosing += (_, args) => args.Cancel = configuring || downloadingBrowser;
        FormClosed += (_, _) => formCancellation.Cancel();
        Shown += async (_, _) => await TestConnectionsAsync();
        DetectBrowser();
    }

    private void DetectBrowser()
    {
        browser = GameSetup.FindBrowser() ?? (GameSetup.IsBrowser(browser) ? browser : null);
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        bool found = GameSetup.IsBrowser(browser);
        bool ready = found && GameSetup.FlashReady(browser!);
        bool busy = configuring || downloadingBrowser || installingBrowser || preparingGame;
        SetStatus(browserStatus, downloadingBrowser ? "下載中…" : installingBrowser ? "安裝中…" : found ? "●  已安裝" :
            browserInstaller is not null ? "已下載" : "尚未安裝", found);
        SetStatus(flashStatus, configuring ? "設定中…" : ready ? "●  已就緒" : "尚未就緒", ready);
        browserInstall.Text = downloadingBrowser ? "取消下載" :
            browserInstaller is not null ? "開始安裝" : "下載指定瀏覽器";
        setupHint.Text = downloadingBrowser ? browserDownloadStatus :
            installingBrowser ? "請依照 360 安裝程式的提示完成安裝。啟動器會接著檢查 Flash。" :
            configuring ? "正在下載並驗證 Flash…" :
            ready ? "遊戲環境已就緒。" :
            found ? "瀏覽器已找到。按「開始遊戲」即可自動設定 Flash。" :
            browserInstaller is not null ? "按「開始安裝」，完成後再按「重新偵測」。" :
            "按「開始遊戲」，啟動器會協助完成首次設定。";
        settingsPanel.Enabled = !configuring;
        settings.Enabled = !preparingGame;
        repair.Enabled = !busy;
        configure.Enabled = found && !ready && !busy;
        browserInstall.Enabled = downloadingBrowser
            ? browserDownload?.IsCancellationRequested == false
            : !busy;
        play.Enabled = !busy;
        play.Text = installingBrowser ? "正在安裝遊戲瀏覽器…" :
            configuring ? "正在設定 Flash…" :
            downloadingBrowser && preparingGame ? "正在下載遊戲瀏覽器…" : "▶  開始遊戲";
        firstRunHint.Visible = !ready && !busy;
        openInstallFolder.Enabled = File.Exists(GameSetup.BrowserInstallerPath);
        installedBrowserPath.Text = found ? browser : "尚未找到";
        openBrowserFolder.Enabled = found;
    }

    private void PickBrowser()
    {
        using var picker = new OpenFileDialog
        {
            Title = "選擇已安裝的 360 極速瀏覽器",
            Filter = "360 極速瀏覽器|360chrome.exe;360cse.exe",
            CheckFileExists = true,
        };
        if (picker.ShowDialog(this) != DialogResult.OK)
            return;
        if (!GameSetup.IsBrowser(picker.FileName))
        {
            ShowError("請選擇瀏覽器的 360chrome.exe 或 360cse.exe。");
            return;
        }
        browser = picker.FileName;
        try
        {
            GameSetup.SaveBrowser(browser);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            ShowError("目前可以使用這個瀏覽器，但無法儲存路徑。下次可能需要重新選擇。");
        }
        RefreshStatus();
    }

    private async Task ConfigureFlashAsync()
    {
        if (configuring || browser is not string selectedBrowser || !GameSetup.IsBrowser(selectedBrowser))
            return;

        configuring = true;
        RefreshStatus();
        try
        {
            await GameSetup.InstallFlashAsync(selectedBrowser);
        }
        catch (UnauthorizedAccessException)
        {
            ShowError("Windows 不允許寫入瀏覽器的資料夾。請選擇安裝在你可寫入位置的瀏覽器，或請安裝者協助。");
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            ShowError("無法從 GitHub 下載 Flash。請確認網路連線後重試。");
        }
        catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException)
        {
            ShowError("Flash 設定未完成。\n" + error.Message);
        }
        finally
        {
            configuring = false;
            RefreshStatus();
        }
    }

    private async Task StartGameAsync()
    {
        if (preparingGame || installingBrowser || configuring || downloadingBrowser)
            return;
        int selection = Array.FindIndex(entranceChoices, choice => choice.Checked);
        string url = Entrances[Math.Max(0, selection)].Url;

        DetectBrowser();
        if (browser is string readyBrowser && GameSetup.FlashReady(readyBrowser))
        {
            OpenGame(readyBrowser, url);
            return;
        }

        bool settingsWasVisible = settingsPanel.Visible;
        preparingGame = true;
        settingsPanel.Show();
        RefreshStatus();
        ScrollControlIntoView(setupHint);
        try
        {
            if (!GameSetup.IsBrowser(browser))
            {
                await DownloadBrowserAsync();
                if (browserInstaller is null)
                    return;
                if (!await RunBrowserInstallerAsync(browserInstaller))
                    return;
            }

            if (browser is not string selectedBrowser || !GameSetup.IsBrowser(selectedBrowser))
                return;
            if (!GameSetup.FlashReady(selectedBrowser))
                await ConfigureFlashAsync();

            if (GameSetup.IsBrowser(selectedBrowser) && GameSetup.FlashReady(selectedBrowser))
            {
                settingsPanel.Visible = settingsWasVisible;
                OpenGame(selectedBrowser, url);
            }
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                preparingGame = false;
                RefreshStatus();
            }
        }
    }

    private void OpenGame(string selectedBrowser, string url)
    {
        try
        {
            string profile = Path.Combine(GameSetup.DataPath, "BrowserProfile");
            Directory.CreateDirectory(profile);
            var start = new ProcessStartInfo(selectedBrowser)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(selectedBrowser)!,
            };
            start.ArgumentList.Add("--user-data-dir=" + profile);
            start.ArgumentList.Add(url);
            Process.Start(start)?.Dispose();
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException)
        {
            ShowError("無法啟動遊戲瀏覽器。\n" + error.Message);
        }
    }

    private async Task BrowserInstallClickedAsync()
    {
        if (browserDownload is { } activeDownload)
        {
            activeDownload.Cancel();
            browserInstall.Enabled = false;
            setupHint.Text = "正在取消下載…";
            return;
        }

        if (preparingGame || installingBrowser || configuring)
            return;
        if (browserInstaller is string installer && GameSetup.InstallerReady(installer))
            await RunBrowserInstallerAsync(installer);
        else
            await DownloadBrowserAsync();
    }

    private async Task<bool> RunBrowserInstallerAsync(string installer)
    {
        if (!GameSetup.InstallerReady(installer))
        {
            browserInstaller = null;
            ShowError("360 安裝程式未通過驗證。請重新下載。");
            return false;
        }

        installingBrowser = true;
        RefreshStatus();
        try
        {
            using var process = Process.Start(new ProcessStartInfo(installer) { UseShellExecute = true });
            if (process is not null)
                await process.WaitForExitAsync(formCancellation.Token);

            // Some installers delegate work to a second process and exit early.
            for (int attempt = 0; attempt < 10; attempt++)
            {
                DetectBrowser();
                if (GameSetup.IsBrowser(browser))
                    return true;
                await Task.Delay(1000, formCancellation.Token);
            }

            ShowError("尚未找到已安裝的瀏覽器。如果 360 安裝視窗仍開著，請完成安裝，再按「開始遊戲」。");
            return false;
        }
        catch (OperationCanceledException) when (formCancellation.IsCancellationRequested)
        {
            return false;
        }
        catch (Win32Exception error) when (error.NativeErrorCode == 1223)
        {
            return false;
        }
        catch (Exception error) when (error is Win32Exception or InvalidOperationException)
        {
            if (!IsDisposed && !Disposing)
                ShowError("無法開啟或追蹤 360 安裝程式。請確認 Windows 顯示的訊息，再按「開始遊戲」。");
            return false;
        }
        finally
        {
            if (!IsDisposed && !Disposing)
            {
                installingBrowser = false;
                RefreshStatus();
            }
        }
    }

    private async Task DownloadBrowserAsync()
    {
        if (browserInstaller is string readyInstaller && GameSetup.InstallerReady(readyInstaller))
            return;

        browserInstaller = null;
        using var download = new CancellationTokenSource();
        browserDownload = download;
        browserDownloadStatus = "正在連線到 360 下載伺服器…";
        browserDownloadBar.Style = ProgressBarStyle.Marquee;
        browserDownloadBar.Value = 0;
        browserDownloadBar.Show();
        var speedClock = Stopwatch.StartNew();
        long sampledBytes = 0;
        string speed = "計算速度中…";
        var progress = new Progress<long>(received =>
        {
            if (browserDownload != download || download.IsCancellationRequested)
                return;
            var total = GameSetup.BrowserInstallerBytes;
            int percent = (int)(received * 100 / total);
            browserDownloadBar.Style = ProgressBarStyle.Continuous;
            browserDownloadBar.Value = percent;
            if (received == 0)
            {
                speedClock.Restart();
            }
            else if (speedClock.ElapsedMilliseconds >= 500)
            {
                double bytesPerSecond = (received - sampledBytes) / speedClock.Elapsed.TotalSeconds;
                speed = bytesPerSecond >= 1_000_000
                    ? $"{bytesPerSecond / 1_000_000:F1} MB/s"
                    : $"{bytesPerSecond / 1_000:F0} KB/s";
                sampledBytes = received;
                speedClock.Restart();
            }
            string amount = $"{received / 1_000_000d:F1} / {total / 1_000_000d:F1} MB";
            browserDownloadStatus = received == total ? $"100%  ·  {amount}  ·  正在驗證…" :
                $"{percent}%  ·  {amount}  ·  {speed}";
            setupHint.Text = browserDownloadStatus;
        });
        RefreshStatus();
        try
        {
            browserInstaller = await GameSetup.DownloadBrowserInstallerAsync(progress, download.Token);
        }
        catch (OperationCanceledException) when (download.IsCancellationRequested)
        {
        }
        catch (TimeoutException error)
        {
            ShowError(error.Message);
        }
        catch (HttpRequestException)
        {
            ShowError("無法從 360 下載安裝程式。請重試或選擇「用瀏覽器下載」。");
        }
        catch (UnauthorizedAccessException)
        {
            ShowError("無法寫入啟動器所在的資料夾。請把啟動器移到「下載」等可寫入的資料夾，或選擇「用瀏覽器下載」。");
        }
        catch (Exception error) when (error is IOException or InvalidDataException)
        {
            ShowError("下載未完成。\n" + error.Message);
        }
        finally
        {
            browserDownload = null;
            browserDownloadBar.Hide();
            browserInstall.Enabled = true;
            RefreshStatus();
        }
    }

    private void OpenBrowserDownload()
    {
        try
        {
            Process.Start(new ProcessStartInfo(GameSetup.BrowserDownload) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            ShowError("請將下列網址貼到你平常使用的瀏覽器。\n" + GameSetup.BrowserDownload);
        }
    }

    private void OpenInstallFolder() => OpenFolder(Path.GetDirectoryName(GameSetup.BrowserInstallerPath)!);

    private void OpenFolder(string folder)
    {
        try
        {
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception)
        {
            ShowError("無法開啟資料夾。請複製儲存位置，貼到檔案總管。");
        }
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
