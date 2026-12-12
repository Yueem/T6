using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace T6Launcher;

internal sealed partial class LauncherForm
{
    private static readonly Color Ink = Color.FromArgb(14, 44, 76);
    private static readonly Color Muted = Color.FromArgb(54, 83, 113);
    private static readonly Color Green = Color.FromArgb(12, 99, 77);
    private static readonly Color Cyan = Color.FromArgb(0, 100, 177);
    private static readonly Color Sky = Color.FromArgb(232, 245, 255);
    private static readonly Color Ice = Color.FromArgb(242, 249, 255);
    private static readonly Color Pink = Color.FromArgb(169, 22, 98);
    private readonly Label browserStatus = StatusLabel();
    private readonly Label flashStatus = StatusLabel();
    private readonly Label networkStatus = StatusLabel();
    private readonly Label setupHint = new() { AutoSize = true, MaximumSize = new Size(450, 0) };
    private readonly ProgressBar browserDownloadBar = new()
    {
        AccessibleName = "瀏覽器下載進度", Minimum = 0, Maximum = 100,
        Height = 15, MarqueeAnimationSpeed = 30,
    };
    private readonly LinkLabel openInstallFolder = new()
    {
        Text = "開啟安裝檔資料夾", AutoSize = true, LinkColor = Cyan,
    };
    private readonly TextBox installedBrowserPath = new()
    {
        AccessibleName = "已安裝的瀏覽器位置，可複製", ReadOnly = true, BackColor = Color.White,
    };
    private readonly LinkLabel openBrowserFolder = new()
    {
        Text = "開啟瀏覽器資料夾", AutoSize = true, LinkColor = Cyan,
    };
    private readonly Label firstRunHint = new()
    {
        Text = "第一次遊玩會自動準備遊戲環境。",
        AutoSize = true,
        TextAlign = ContentAlignment.MiddleCenter,
        ForeColor = Muted,
    };
    private readonly Button configure = new() { Text = "設定 Flash" };
    private readonly Button browserInstall = new() { Text = "下載指定瀏覽器" };
    private readonly Button play = new() { Text = "▶  開始遊戲" };
    private readonly Button retest = new() { Text = "重新測試連線" };
    private readonly Button settings = new() { Text = "設定" };
    private readonly Button repair = new() { Text = "修復遊戲" };
    private readonly RadioButton[] entranceChoices = new RadioButton[Entrances.Length];
    private readonly Label[] timings = new Label[Entrances.Length];
    private readonly TableLayoutPanel content = Stack();
    private readonly TableLayoutPanel settingsPanel = Stack();
    private readonly DashboardPanel dashboard = new() { AutoScroll = true };
    private bool testingConnections;
    private readonly CancellationTokenSource formCancellation = new();

    private void BuildInterface()
    {
        Text = "第六大陸啟動器";
        var assembly = typeof(LauncherForm).Assembly;
        using (var iconStream = assembly.GetManifestResourceStream("T6Launcher.T6.ico")!)
        using (var sourceIcon = new Icon(iconStream))
        {
            var windowIcon = (Icon)sourceIcon.Clone();
            Icon = windowIcon;
            Disposed += (_, _) => windowIcon.Dispose();
        }
        Font = new Font("Microsoft JhengHei UI", 10F);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1120, 700);
        MinimumSize = new Size(915, 565);
        BackColor = Color.FromArgb(12, 117, 207);
        ForeColor = Ink;
        DoubleBuffered = true;

        using var backdropStream = assembly.GetManifestResourceStream("T6Launcher.Backdrop.jpg")!;
        using var sourceBackdrop = Image.FromStream(backdropStream);
        var backdrop = new Bitmap(sourceBackdrop);
        BackgroundImage = backdrop;
        BackgroundImageLayout = ImageLayout.Stretch;
        Disposed += (_, _) => backdrop.Dispose();

        dashboard.BackColor = Color.FromArgb(220, 242, 255);
        content.BackColor = Color.Transparent;
        content.Padding = new Padding(17, 12, 17, 10);
        dashboard.Controls.Add(content);
        Controls.Add(dashboard);

        var environment = Stack();
        environment.ColumnCount = 3;
        for (int column = 0; column < 3; column++)
            environment.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));

        AddEnvironmentStatus(environment, 0, "瀏覽器", browserStatus);
        AddEnvironmentStatus(environment, 1, "Flash", flashStatus);
        AddEnvironmentStatus(environment, 2, "網路", networkStatus);
        SetStatus(networkStatus, "待測試");
        Add(content, environment, bottom: 8);

        var routes = Stack();
        var routeHeading = Grid();
        var routeTitle = Caption("選擇遊戲線路", 12, Ink, FontStyle.Bold);
        routeTitle.TextAlign = ContentAlignment.MiddleLeft;
        StyleButton(retest);
        retest.Text = "重新測試";
        retest.Click += async (_, _) => await TestConnectionsAsync();
        AddPair(routeHeading, routeTitle, retest);
        Add(routes, routeHeading, bottom: 4);
        var routeGrid = Grid();
        for (int i = 0; i < Entrances.Length; i++)
        {
            var name = Entrances[i].Name;
            var choice = new RadioButton
            {
                Text = name, AutoSize = true, Checked = i == 0, Cursor = Cursors.Hand,
                Padding = new Padding(8, 4, 4, 4),
            };
            choice.CheckedChanged += (_, _) => StyleRouteChoice(choice);
            StyleRouteChoice(choice);
            entranceChoices[i] = choice;
            timings[i] = StatusLabel();
            timings[i].AccessibleName = name + " HTTP 回應時間";
            SetStatus(timings[i], "待測試");
            AddPair(routeGrid, entranceChoices[i], timings[i]);
            choice.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        }
        Add(routes, routeGrid, bottom: 3);
        Add(content, routes, bottom: 7);

        StyleButton(play, primary: true);
        play.Font = new Font(Font.FontFamily, 15F, FontStyle.Bold);
        play.MinimumSize = new Size(0, 48);
        play.Click += async (_, _) => await StartGameAsync();
        Add(content, play, bottom: 10);
        Add(content, firstRunHint, bottom: 8);

        var faq = new Button { Text = "常見問題" };
        foreach (var button in new[] { settings, repair, faq })
            StyleButton(button);
        settings.Click += (_, _) => settingsPanel.Visible = !settingsPanel.Visible;
        repair.Click += async (_, _) =>
        {
            DetectBrowser();
            settingsPanel.Show();
            if (browser is null)
                return;
            if (GameSetup.FlashReady(browser!))
            {
                MessageBox.Show(this, "瀏覽器與 Flash 已通過檢查。", Text);
                return;
            }
            await ConfigureFlashAsync();
        };
        faq.Click += (_, _) => MessageBox.Show(this,
            "第一次玩：選擇線路並按「開始遊戲」。瀏覽器會安裝到啟動器旁的 Browser 資料夾。\n\n"
            + "遊戲卡頓：按「重新測試連線」，再手動選擇其他入口。\n\n"
            + "指定瀏覽器與 Flash 已停止安全更新。請只用來開啟遊戲。",
            "第六大陸常見問題", MessageBoxButtons.OK, MessageBoxIcon.Information);
        Add(content, ButtonRow(settings, repair, faq), bottom: 8, anchor: AnchorStyles.None);

        settingsPanel.Padding = new Padding(14, 9, 14, 9);
        settingsPanel.BackColor = Ice;
        foreach (var button in new[] { browserInstall, configure })
            StyleButton(button);
        browserInstall.Click += async (_, _) => await BrowserInstallClickedAsync();
        configure.Click += async (_, _) => await ConfigureFlashAsync();
        var detect = new Button { Text = "重新偵測" };
        StyleButton(detect);
        detect.Click += (_, _) => DetectBrowser();
        Add(settingsPanel, setupHint, bottom: 4);
        Add(settingsPanel, browserDownloadBar, bottom: 8);
        browserDownloadBar.Visible = false;
        Add(settingsPanel, EntryLabel("安裝程式儲存位置"), bottom: 3);
        Add(settingsPanel, new TextBox
        {
            Text = GameSetup.BrowserInstallerPath,
            AccessibleName = "安裝程式儲存位置，可複製",
            ReadOnly = true,
            BackColor = Color.White,
        }, bottom: 4);
        openInstallFolder.LinkClicked += (_, _) => OpenInstallFolder();
        Add(settingsPanel, openInstallFolder, bottom: 6);
        Add(settingsPanel, EntryLabel("已安裝的瀏覽器位置"), bottom: 3);
        Add(settingsPanel, installedBrowserPath, bottom: 4);
        openBrowserFolder.LinkClicked += (_, _) =>
        {
            if (browser is not null)
                OpenFolder(Path.GetDirectoryName(browser!)!);
        };
        Add(settingsPanel, openBrowserFolder, bottom: 6);
        Add(settingsPanel, ButtonRow(browserInstall, detect));
        Add(settingsPanel, ButtonRow(configure));
        Add(content, settingsPanel, bottom: 10);
        settingsPanel.Visible = false;

        var version = Application.ProductVersion.Split('+')[0];
        Add(content, Caption($"v{version}   ·   非官方玩家製作", 8, Muted));

        ClientSizeChanged += (_, _) => PositionDashboard();
        content.SizeChanged += (_, _) => PositionDashboard();
        PositionDashboard();
    }

    private void PositionDashboard()
    {
        int padding = LogicalToDeviceUnits(22);
        int width = Math.Min(ClientSize.Width - padding * 2,
            Math.Clamp((int)(ClientSize.Width * .40), LogicalToDeviceUnits(360), LogicalToDeviceUnits(560)));
        int maxHeight = Math.Max(1, ClientSize.Height - padding * 2);
        if (width < 1)
            return;

        // Keep the panel attached to the lower right. The settings content scrolls on shorter screens.
        int height = Math.Clamp(content.Height, 1, maxHeight);
        var bounds = new Rectangle(ClientSize.Width - padding - width,
            ClientSize.Height - padding - height, width, height);
        if (dashboard.Bounds != bounds)
            dashboard.Bounds = bounds;
    }

    private void AddEnvironmentStatus(TableLayoutPanel row, int column, string title, Label status)
    {
        var box = Stack();
        box.Dock = DockStyle.Fill;
        var caption = Caption(title, 10, Ink, FontStyle.Bold);
        status.TextAlign = ContentAlignment.MiddleCenter;
        Add(box, caption, bottom: 2);
        Add(box, status);
        row.Controls.Add(box, column, 0);
    }

    private async Task TestConnectionsAsync()
    {
        if (testingConnections)
            return;
        testingConnections = true;
        retest.Enabled = false;
        RefreshStatus();
        SetStatus(networkStatus, "測試中…");
        foreach (var timing in timings)
            SetStatus(timing, "測試中…");

        using var client = new HttpClient(new HttpClientHandler { UseCookies = false });
        var cancellation = formCancellation.Token;
        var results = await Task.WhenAll(Entrances.Select(entry => MeasureConnectionAsync(client, entry.Url, cancellation)));
        if (cancellation.IsCancellationRequested)
            return;

        int fastest = FastestRoute(results);
        if (fastest >= 0)
            entranceChoices[fastest].Checked = true;
        for (int i = 0; i < results.Length; i++)
        {
            var result = results[i];
            string label = result.Milliseconds is long elapsed
                ? $"{elapsed} ms" + (i == fastest ? "  最低延遲" : "")
                : result.Error;
            SetStatus(timings[i], label, i == fastest);
        }
        int reachable = results.Count(result => result.Milliseconds.HasValue);
        SetStatus(networkStatus, reachable > 0 ? $"●  {reachable}/{results.Length} 個入口可連線" : "入口皆未連通", reachable > 0);
        retest.Enabled = true;
        testingConnections = false;
        RefreshStatus();
    }

    private static int FastestRoute((long? Milliseconds, string Error)[] results)
    {
        int fastest = -1;
        for (int i = 0; i < results.Length; i++)
        {
            if (results[i].Milliseconds is long elapsed
                && (fastest < 0 || elapsed < results[fastest].Milliseconds))
                fastest = i;
        }
        return fastest;
    }

    private static async Task<(long? Milliseconds, string Error)> MeasureConnectionAsync(
        HttpClient client, string url, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(6));
        var timer = Stopwatch.StartNew();
        try
        {
            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return response.IsSuccessStatusCode
                ? (timer.ElapsedMilliseconds, "")
                : (null, $"HTTP {(int)response.StatusCode}");
        }
        catch (OperationCanceledException) { return (null, "逾時"); }
        catch (HttpRequestException) { return (null, "連線失敗"); }
    }

    private static TableLayoutPanel Stack() => new()
    {
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, Dock = DockStyle.Top,
        Margin = Padding.Empty,
    };

    private static TableLayoutPanel Grid()
    {
        var table = Stack();
        table.ColumnCount = 2;
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        return table;
    }

    private static void Add(TableLayoutPanel parent, Control control, int bottom = 0,
        AnchorStyles anchor = AnchorStyles.Left | AnchorStyles.Right)
    {
        control.Dock = DockStyle.None;
        control.Anchor = anchor;
        control.Margin = new Padding(0, 0, 0, bottom);
        int row = parent.RowCount++;
        parent.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        parent.Controls.Add(control, 0, row);
    }

    private static void AddPair(TableLayoutPanel parent, Control left, Control right)
    {
        int row = parent.RowCount++;
        parent.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Anchor = AnchorStyles.Left;
        right.Anchor = AnchorStyles.Right;
        parent.Controls.Add(left, 0, row);
        parent.Controls.Add(right, 1, row);
    }

    private Label Caption(string text, float pts, Color color, FontStyle style = FontStyle.Regular) =>
        new() { Text = text, AutoSize = true, TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(Font.FontFamily, pts, style), ForeColor = color };

    private static Label EntryLabel(string text) => new() { Text = text, AutoSize = true };
    private static Label StatusLabel() => new()
    {
        AutoSize = true, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(8, 3, 8, 3),
    };

    private static void SetStatus(Label label, string text, bool positive = false)
    {
        label.Text = text;
        label.ForeColor = positive ? Green : Muted;
        label.BackColor = positive ? Color.FromArgb(218, 248, 238) : Ice;
    }

    private static void StyleRouteChoice(RadioButton choice)
    {
        choice.BackColor = choice.Checked ? Color.FromArgb(219, 240, 255) : Ice;
        choice.ForeColor = choice.Checked ? Cyan : Ink;
    }

    private static FlowLayoutPanel ButtonRow(params Control[] buttons)
    {
        var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
        row.Controls.AddRange(buttons);
        return row;
    }

    private static void StyleButton(Button button, bool primary = false)
    {
        button.AutoSize = true;
        button.MinimumSize = new Size(90, 34);
        button.Padding = new Padding(8, 1, 8, 1);
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = primary ? Pink : Color.FromArgb(178, 215, 242);
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(189, 30, 111) : Sky;
        button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(141, 18, 80) : Color.FromArgb(212, 234, 252);
        button.BackColor = primary ? Pink : Color.White;
        button.ForeColor = primary ? Color.White : Cyan;
        button.Cursor = Cursors.Hand;
        button.UseVisualStyleBackColor = false;
    }

    private sealed class DashboardPanel : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Parent is not Form window || window.BackgroundImage is not Image backdrop)
            {
                base.OnPaintBackground(e);
                return;
            }

            e.Graphics.DrawImage(backdrop, new Rectangle(-Left, -Top, window.ClientSize.Width, window.ClientSize.Height));
            using var tint = new SolidBrush(Color.FromArgb(213, BackColor));
            e.Graphics.FillRectangle(tint, ClientRectangle);
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            Invalidate(invalidateChildren: true);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            int diameter = Math.Min(LogicalToDeviceUnits(28), Math.Min(Width, Height));
            if (diameter < 2)
                return;

            using var outline = new GraphicsPath();
            outline.AddArc(0, 0, diameter, diameter, 180, 90);
            outline.AddArc(Width - diameter, 0, diameter, diameter, 270, 90);
            outline.AddArc(Width - diameter, Height - diameter, diameter, diameter, 0, 90);
            outline.AddArc(0, Height - diameter, diameter, diameter, 90, 90);
            outline.CloseFigure();
            Region = new Region(outline);
        }
    }
}
