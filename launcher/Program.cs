using System.ComponentModel;
using System.Diagnostics;

namespace T6Launcher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ConfigureUiCulture();
        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherForm());
    }
}

internal sealed partial class LauncherForm : Form
{
    private static readonly (string Name, string Url, int GameId)[] Entrances =
    [
        (T("第六大陸"), "http://a.center.this6.com/", 1),
        (T("移動入口 T1"), "http://t1.7juju.com/", 2),
        (T("移動入口 T6"), "http://t6.7juju.com/", 3),
        (T("海外入口 HK"), "http://hk.7juju.com/", 4),
        (T("移動入口 T2"), "http://t2.7juju.com/", 5),
    ];

    private string? browser;
    private string? browserInstaller;
    private CancellationTokenSource? loginWatcher;
    private bool preparingGame;
    private bool installingBrowser;
    private bool configuring;
    private CancellationTokenSource? browserDownload;
    private bool downloadingBrowser => browserDownload is not null;
    private string browserDownloadStatus = "";
    private string flashSetupStatus = "";

    internal LauncherForm()
    {
        BuildInterface();
        FormClosing += (_, args) => args.Cancel = configuring || downloadingBrowser || installingBrowser;
        FormClosed += (_, _) => formCancellation.Cancel();
        Shown += (_, _) => DesktopShortcut.CreateOnFirstRun();
        DetectBrowser();
    }

    private void DetectBrowser()
    {
        browser = LocalBrowser.Find();
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        bool found = browser is not null;
        bool ready = found && GameSetup.FlashReady(browser!);
        bool busy = configuring || downloadingBrowser || installingBrowser || preparingGame || testingConnections;
        SetStatus(browserStatus, downloadingBrowser ? T("下載中…") : installingBrowser ? T("安裝中…") : found ? T("●  已安裝") :
            browserInstaller is not null ? T("已下載") : T("尚未安裝"), found);
        SetStatus(flashStatus, configuring ? T("設定中…") : ready ? T("●  已就緒") : T("尚未就緒"), ready);
        browserInstall.Text = downloadingBrowser ? T("取消下載") :
            browserInstaller is not null ? T("開始安裝") : T("下載指定瀏覽器");
        setupHint.Text = downloadingBrowser ? browserDownloadStatus :
            installingBrowser ? T("正在安裝。瀏覽器檔案會放到啟動器旁的 Browser 資料夾。") :
            configuring ? flashSetupStatus :
            ready ? T("●  遊戲環境已就緒") :
            found ? T("瀏覽器已找到。按「開始遊戲」即可自動設定 Flash。") :
            browserInstaller is not null ? T("按「開始遊戲」即可準備遊戲瀏覽器。") :
            T("按「開始遊戲」，啟動器會協助完成首次設定。");
        settingsBack.Enabled = !configuring && !preparingGame && !testingConnections;
        detectBrowserButton.Enabled = !busy;
        setupHint.ForeColor = ready && !busy ? Green : Ink;
        settings.Enabled = !preparingGame && !testingConnections;
        repair.Enabled = !busy;
        configure.Enabled = found && !ready && !busy;
        configure.Visible = found && !ready && !downloadingBrowser && !installingBrowser;
        browserInstall.Enabled = downloadingBrowser
            ? browserDownload?.IsCancellationRequested == false
            : !busy;
        browserInstall.Visible = !found || downloadingBrowser || installingBrowser;
        play.Enabled = !busy;
        directPlay.Enabled = play.Enabled;
        loginAccount.Parent!.Enabled = !testingConnections;
        loginPassword.Parent!.Enabled = !testingConnections;
        rememberPassword.Enabled = !testingConnections;
        play.Text = installingBrowser ? T("正在安裝遊戲瀏覽器…") :
            configuring ? T("正在設定 Flash…") :
            downloadingBrowser && preparingGame ? T("正在下載遊戲瀏覽器…") :
            testingConnections ? T("正在測試線路…") : T("▶  開始遊戲");
        firstRunHint.Text = ready ? T("官網登入使用 HTTP") : T("首次自動準備 · 官網登入使用 HTTP");
        openInstallFolder.Enabled = File.Exists(GameSetup.BrowserInstallerPath);
        installedBrowserPath.Text = found ? browser : T("尚未找到");
        openBrowserFolder.Enabled = found;
    }

    private async Task ConfigureFlashAsync()
    {
        if (configuring || browser is not string selectedBrowser || !File.Exists(selectedBrowser))
            return;

        configuring = true;
        flashSetupStatus = T("正在準備 Flash…");
        downloadBar.Begin(T("Flash 下載與安裝進度"));
        var progress = new Progress<GameSetup.FlashProgress>(update =>
        {
            if (!configuring)
                return;

            flashSetupStatus = update.Status;
            if (update.Received is long received)
            {
                long total = GameSetup.FlashZipBytes;
                int percent = (int)(Math.Min(received, total) * 100 / total);
                flashSetupStatus += $"\n{percent}%  ·  {received / 1_000_000d:F1} / {total / 1_000_000d:F1} MB";
                downloadBar.UpdateProgress(percent);
            }
            else
            {
                downloadBar.UpdateProgress(null);
            }
            setupHint.Text = flashSetupStatus;
        });
        RefreshStatus();
        try
        {
            try
            {
                await GameSetup.InstallFlashAsync(selectedBrowser, progress: progress);
            }
            catch (GameSetup.FlashDownloadException error)
            {
                downloadBar.Hide();
                if (!ConfirmAction(T("Flash 下載未完成"), error.Message + T("\n\n要改用本機的 ppflash.zip 嗎？")))
                    return;

                using var picker = new OpenFileDialog
                {
                    Title = T("選擇專案提供的 ppflash.zip"),
                    Filter = T("Flash 壓縮檔 (*.zip)|*.zip"),
                    CheckFileExists = true,
                };
                if (picker.ShowDialog(this) != DialogResult.OK)
                    return;

                downloadBar.Begin(T("本機 Flash 安裝進度"));
                await GameSetup.InstallFlashAsync(selectedBrowser, picker.FileName, progress);
            }
        }
        catch (UnauthorizedAccessException)
        {
            ShowError(T("Windows 無法寫入 Browser 資料夾。請將整個啟動器資料夾移到可寫入的位置再試。"));
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            ShowError(T("無法從 GitHub 下載 Flash。請確認網路連線後重試。"));
        }
        catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException)
        {
            ShowError(T("Flash 設定未完成。\n") + error.Message);
        }
        finally
        {
            configuring = false;
            downloadBar.Hide();
            RefreshStatus();
        }
    }

    private async Task StartGameAsync(bool direct = false)
    {
        if (preparingGame || installingBrowser || configuring || downloadingBrowser || testingConnections)
            return;
        if (!direct && (loginAccount.Text.Trim().Length == 0 || loginPassword.TextLength == 0))
        {
            ShowError(T("請先在主畫面輸入帳號和密碼，或選擇「直接進入遊戲」。"));
            if (loginAccount.Text.Trim().Length == 0)
                loginAccount.Focus();
            else
                loginPassword.Focus();
            return;
        }

        DetectBrowser();
        if (browser is string readyBrowser && GameSetup.FlashReady(readyBrowser))
        {
            await StartOnTestedRouteAsync(readyBrowser, direct);
            return;
        }

        bool settingsWasVisible = settingsPanel.Visible;
        preparingGame = true;
        settingsPanel.Show();
        RefreshStatus();
        try
        {
            if (browser is null)
            {
                await DownloadBrowserAsync();
                if (browserInstaller is null)
                    return;
                if (!await InstallLocalBrowserAsync(browserInstaller))
                    return;
            }

            if (browser is not string selectedBrowser || !File.Exists(selectedBrowser))
                return;
            if (!GameSetup.FlashReady(selectedBrowser))
                await ConfigureFlashAsync();

            if (File.Exists(selectedBrowser) && GameSetup.FlashReady(selectedBrowser))
            {
                settingsPanel.Visible = settingsWasVisible;
                await StartOnTestedRouteAsync(selectedBrowser, direct);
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

    private async Task StartOnTestedRouteAsync(string browserPath, bool direct)
    {
        await TestConnectionsAsync();
        if (!formCancellation.IsCancellationRequested && !IsDisposed && !Disposing)
            OpenGame(browserPath, automaticallySelectedRoute, direct);
    }

    private void OpenGame(string selectedBrowser, int route, bool direct)
    {
        CancellationTokenSource? pending = null;
        try
        {
            string profile = Path.Combine(GameSetup.DataPath, "BrowserProfileV3");
            Directory.CreateDirectory(profile);
            PrepareFirstRunMarker(profile);
            BrowserProfile.PrepareDefaults(profile, selectedBrowser);
            loginWatcher?.Cancel();
            var start = BrowserProcess(selectedBrowser, profile);
            LoginHandoff.Attempt? login = null;
            string account = "";
            string? passwordToSave = null;
            string destination = Entrances[route].Url;
            try
            {
                string extension = PortalLogin.PrepareExtension(Entrances
                    .Select(entry => new PortalLogin.Route(entry.Url, PortalLogin.MemberUrl(entry.GameId))).ToArray());
                start.ArgumentList.Add("--load-extension=" + extension);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The local form works even when the optional login observer cannot be prepared.
            }
            if (!direct)
            {
                try
                {
                    pending = CancellationTokenSource.CreateLinkedTokenSource(formCancellation.Token);
                    account = loginAccount.Text.Trim();
                    string password = loginPassword.Text;
                    bool remember = rememberPassword.Checked;
                    var attempt = LoginHandoff.Start(account, password, route, Entrances[route].Url,
                        remember, pending.Token);
                    destination = attempt.Address;
                    login = attempt;
                    if (remember)
                        passwordToSave = password;
                    start.ArgumentList.Add("--new-window");
                }
                catch (System.Net.Sockets.SocketException)
                {
                    destination = LoginHandoff.PortalHome;
                    ShowNotice(T("改用官網登入"), T("無法準備自動登入。將開啟官網供你手動登入。"));
                }
                finally
                {
                    loginPassword.Clear();
                }
            }
            start.ArgumentList.Add(destination);
            Process.Start(start)?.Dispose();
            if (login is { } attemptToWatch && pending is not null)
            {
                loginWatcher = pending;
                _ = CompleteLoginAsync(attemptToWatch, pending, selectedBrowser, profile,
                    PortalLogin.MemberUrl(Entrances[route].GameId), account, passwordToSave);
                pending = null;
            }
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException)
        {
            ShowError(T("無法啟動遊戲瀏覽器。\n") + error.Message);
        }
        finally
        {
            if (pending is not null)
            {
                pending.Cancel();
                pending.Dispose();
            }
        }
    }

    private static ProcessStartInfo BrowserProcess(string browserPath, string profile)
    {
        var start = new ProcessStartInfo(browserPath)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(browserPath)!,
        };
        start.ArgumentList.Add("--user-data-dir=" + profile);
        start.ArgumentList.Add("--no-default-browser-check");
        start.ArgumentList.Add("--no-first-run");
        return start;
    }

    private static void PrepareFirstRunMarker(string profile)
    {
        // Chromium looks for this marker in the user-data directory, before loading a profile.
        // Only seed it for a new game browser profile.
        string marker = Path.Combine(profile, "First Run");
        if (File.Exists(marker) || File.Exists(Path.Combine(profile, "Local State")))
            return;
        try
        {
            using var file = File.Open(marker, FileMode.CreateNew);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine(T("無法寫入遊戲瀏覽器的首次啟動標記。"));
        }
    }

    private async Task CompleteLoginAsync(LoginHandoff.Attempt attempt, CancellationTokenSource watcher,
        string browserPath, string profile, string gameUrl, string account, string? passwordToSave)
    {
        try
        {
            var opening = OpenMemberLineAsync(attempt, browserPath, profile, gameUrl, watcher.Token);
            if (passwordToSave is null)
                await opening;
            else
                await Task.WhenAll(opening, RememberConfirmedLoginAsync(attempt.Report, account, passwordToSave, watcher.Token));
        }
        finally
        {
            if (ReferenceEquals(loginWatcher, watcher))
                loginWatcher = null;
            watcher.Cancel();
            watcher.Dispose();
        }
    }

    private async Task OpenMemberLineAsync(LoginHandoff.Attempt attempt, string browserPath, string profile, string gameUrl,
        CancellationToken cancellation)
    {
        using var observation = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        try
        {
            var member = PortalAddressWatcher.WaitForMemberAsync(attempt.WindowTitle, observation.Token);
            var first = await Task.WhenAny(member, attempt.Report);
            if (first == member)
            {
                if (await member)
                    await Task.WhenAny(attempt.Report, Task.Delay(800, cancellation));
                else
                    await attempt.Report;
            }

            var report = attempt.Report.IsCompletedSuccessfully ? attempt.Report.Result : default;
            if (report.TabOpened || (!report.MemberReached && !await member)
                || cancellation.IsCancellationRequested || IsDisposed || Disposing)
                return;
            var start = BrowserProcess(browserPath, profile);
            start.ArgumentList.Add(gameUrl);
            Process.Start(start)?.Dispose();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException
            or InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            Debug.WriteLine(T("無法自動開啟已選線路。"));
        }
        finally { observation.Cancel(); }
    }

    private async Task BrowserInstallClickedAsync()
    {
        if (browserDownload is { } activeDownload)
        {
            activeDownload.Cancel();
            browserInstall.Enabled = false;
            setupHint.Text = T("正在取消下載…");
            return;
        }

        if (preparingGame || installingBrowser || configuring)
            return;
        if (browserInstaller is string installer && GameSetup.InstallerReady(installer))
            await InstallLocalBrowserAsync(installer);
        else
            await DownloadBrowserAsync();
    }

    private async Task<bool> InstallLocalBrowserAsync(string installer)
    {
        installingBrowser = true;
        RefreshStatus();
        try
        {
            await LocalBrowser.InstallAsync(installer, formCancellation.Token);
            DetectBrowser();
            return browser is not null;
        }
        catch (OperationCanceledException) when (formCancellation.IsCancellationRequested)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            ShowError(T("無法寫入啟動器資料夾。請將整個資料夾移到「下載」等可寫入位置再試。"));
            return false;
        }
        catch (Exception error) when (error is Win32Exception or IOException or InvalidDataException or InvalidOperationException)
        {
            ShowError(T("瀏覽器安裝未完成。\n") + error.Message);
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
        browserDownloadStatus = T("正在連線到 360 下載伺服器…");
        downloadBar.Begin(T("瀏覽器下載進度"));
        var speedClock = Stopwatch.StartNew();
        long sampledBytes = 0;
        string speed = T("計算速度中…");
        var progress = new Progress<long>(received =>
        {
            if (browserDownload != download || download.IsCancellationRequested)
                return;
            var total = GameSetup.BrowserInstallerBytes;
            int percent = (int)(received * 100 / total);
            downloadBar.UpdateProgress(percent);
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
            browserDownloadStatus = received == total ? F($"100%  ·  {amount}  ·  正在驗證…") :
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
            ShowError(T("無法從 360 下載安裝程式。請重試。"));
        }
        catch (UnauthorizedAccessException)
        {
            ShowError(T("無法寫入啟動器所在的資料夾。請把啟動器移到「下載」等可寫入的資料夾，。"));
        }
        catch (Exception error) when (error is IOException or InvalidDataException)
        {
            ShowError(T("下載未完成。\n") + error.Message);
        }
        finally
        {
            browserDownload = null;
            downloadBar.Hide();
            browserInstall.Enabled = true;
            RefreshStatus();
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
            ShowError(T("無法開啟資料夾。請複製儲存位置，貼到檔案總管。"));
        }
    }

    private void ShowError(string message) =>
        ShowNotice(T("啟動器提示"), message, warning: true);
}
