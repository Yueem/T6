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

internal sealed class LauncherForm : Form
{
    private static readonly (string Name, string Url)[] Entrances =
    [
        ("第六大陸", "http://a1.this6.com/"),
        ("移動入口 T1", "http://t1.7juju.com/"),
        ("移動入口 T2", "http://t2.7juju.com/"),
        ("海外入口 HK", "http://hk.7juju.com/"),
    ];

    private readonly Label browserStatus = new() { AutoSize = true, MaximumSize = new Size(490, 0) };
    private readonly Label flashStatus = new() { AutoSize = true };
    private readonly ComboBox entrances = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
    private readonly Button configure = ButtonWith("設定 Flash");
    private readonly Button play = ButtonWith("開始遊戲", primary: true);
    private readonly Button browserInstall = ButtonWith("下載指定瀏覽器");
    private readonly TableLayoutPanel content = new()
    {
        AutoSize = true,
        ColumnCount = 1,
        Dock = DockStyle.Top,
        Padding = new Padding(24, 15, 24, 15),
    };
    private string? browser;
    private string? browserInstaller;
    private bool configuring;
    private bool downloadingBrowser;

    internal LauncherForm()
    {
        Text = "第六大陸玩家啟動器";
        Font = new Font("Microsoft JhengHei UI", 10F);
        ClientSize = new Size(560, 535);
        MinimumSize = Size;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScroll = true;
        BackColor = Color.FromArgb(248, 250, 255);
        Controls.Add(content);

        Add(new Label
        {
            Text = "第六大陸",
            Font = new Font(Font.FontFamily, 24, FontStyle.Bold),
            ForeColor = Color.FromArgb(25, 41, 72),
            AutoSize = true,
        });
        Add(new Label
        {
            Text = "Windows 玩家啟動器 · 非官方測試版",
            AutoSize = true,
            ForeColor = Color.FromArgb(70, 86, 110),
        }, 11);

        Add(browserStatus);
        browserInstall.Click += async (_, _) => await BrowserInstallClickedAsync();
        Add(Row(
            browserInstall,
            ActionButton("重新偵測", DetectBrowser),
            ActionButton("手動選擇", PickBrowser)), 9);

        Add(flashStatus);
        configure.Click += async (_, _) => await ConfigureFlashAsync();
        Add(Row(configure), 9);

        var entranceLabel = new Label { Text = "遊戲入口", AutoSize = true };
        Add(entranceLabel, 2);
        entrances.Items.AddRange(Entrances.Select(entry => (object)entry.Name).ToArray());
        entrances.SelectedIndex = 0;
        play.Click += (_, _) => StartGame();
        Add(Row(entrances, play), 12);

        Add(new Label
        {
            Text = "舊版瀏覽器與 Flash 已停止安全更新。請將這個瀏覽器限用於遊戲。",
            MaximumSize = new Size(490, 0),
            AutoSize = true,
            ForeColor = Color.FromArgb(90, 66, 23),
        }, 3);

        FormClosing += (_, args) => args.Cancel = configuring || downloadingBrowser;
        DetectBrowser();
    }

    private void Add(Control control, int bottom = 4)
    {
        control.Margin = new Padding(0, 0, 0, bottom);
        content.Controls.Add(control, 0, content.RowCount++);
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = true, Dock = DockStyle.Fill };
        row.Controls.AddRange(controls);
        return row;
    }

    private static Button ButtonWith(string label, bool primary = false)
    {
        var button = new Button { Text = label, AutoSize = true, MinimumSize = new Size(106, 34) };
        if (primary)
        {
            button.BackColor = Color.FromArgb(41, 65, 123);
            button.ForeColor = Color.White;
            button.UseVisualStyleBackColor = false;
            button.FlatStyle = FlatStyle.Flat;
        }
        return button;
    }

    private static Button ActionButton(string label, Action action)
    {
        var button = ButtonWith(label);
        button.Click += (_, _) => action();
        return button;
    }

    private void DetectBrowser()
    {
        browser = GameSetup.FindBrowser();
        RefreshStatus();
    }

    private void RefreshStatus()
    {
        bool found = GameSetup.IsBrowser(browser);
        bool ready = found && GameSetup.FlashReady(browser!);
        browserStatus.Text = downloadingBrowser ? "正在下載並驗證 360 極速瀏覽器…" :
            found ? $"360 極速瀏覽器已找到\n{browser}" :
            browserInstaller is not null ? "下載完成。按「開始安裝」，安裝後再按「重新偵測」。" :
            "找不到 360 極速瀏覽器。請按「下載指定瀏覽器」。";
        browserInstall.Text = browserInstaller is not null ? "開始安裝" : "下載指定瀏覽器";
        flashStatus.Text = configuring ? "正在下載並驗證 Flash…" :
            ready ? "Flash 已就緒" : "Flash 尚未設定";
        configure.Enabled = found && !ready && !configuring;
        play.Enabled = ready && !configuring;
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
        SetRowsEnabled(false);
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
            SetRowsEnabled(true);
            RefreshStatus();
        }
    }

    private void StartGame()
    {
        if (browser is not string selectedBrowser || !GameSetup.IsBrowser(selectedBrowser)
            || !GameSetup.FlashReady(selectedBrowser))
        {
            RefreshStatus();
            return;
        }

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
            start.ArgumentList.Add(Entrances[entrances.SelectedIndex].Url);
            Process.Start(start)?.Dispose();
        }
        catch (Exception error) when (error is Win32Exception or IOException or UnauthorizedAccessException)
        {
            ShowError("無法啟動遊戲瀏覽器。\n" + error.Message);
        }
    }

    private async Task BrowserInstallClickedAsync()
    {
        if (browserInstaller is string installer && GameSetup.InstallerReady(installer))
        {
            try
            {
                Process.Start(new ProcessStartInfo(installer) { UseShellExecute = true })?.Dispose();
            }
            catch (Win32Exception error) when (error.NativeErrorCode == 1223)
            {
                // The player canceled the Windows prompt. The verified file is still available.
            }
            catch (Win32Exception)
            {
                ShowError("無法啟動 360 安裝程式。請確認 Windows 顯示的訊息。");
            }
            return;
        }

        browserInstaller = null;
        downloadingBrowser = true;
        SetRowsEnabled(false);
        RefreshStatus();
        try
        {
            browserInstaller = await GameSetup.DownloadBrowserInstallerAsync();
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            ShowError("無法從 360 下載安裝程式。請確認網路連線後重試。");
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            ShowError("下載未完成。\n" + error.Message);
        }
        finally
        {
            downloadingBrowser = false;
            SetRowsEnabled(true);
            RefreshStatus();
        }
    }

    private void SetRowsEnabled(bool enabled)
    {
        foreach (Control control in content.Controls)
            if (control is FlowLayoutPanel row)
                row.Enabled = enabled;
    }

    private void ShowError(string message) =>
        MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
