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
    private readonly CancellationTokenSource formCancellation = new();

    private void BuildInterface()
    {
        Text = "第六大陸 T6 Launcher";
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
        ClientSize = new Size(560, 720);
        MinimumSize = new Size(480, 440);
        BackColor = Sky;
        ForeColor = Ink;
        AutoScroll = true;

        content.Padding = new Padding(22, 16, 22, 16);
        Controls.Add(content);
        using var logoStream = assembly.GetManifestResourceStream("T6Launcher.Logo.png")!;
        using var sourceLogo = Image.FromStream(logoStream);
        var logoImage = new Bitmap(sourceLogo);
        var title = new PictureBox
        {
            AccessibleName = "第六大陸標誌",
            Image = logoImage,
            BackColor = Color.Transparent,
            SizeMode = PictureBoxSizeMode.Zoom,
            Height = 100,
            TabStop = false,
        };
        title.Disposed += (_, _) => logoImage.Dispose();
        var subtitle = Caption("找回當年的那份回憶", 10, Color.White, FontStyle.Bold);
        subtitle.BackColor = Color.Transparent;
        var heading = Surface();
        heading.BackColor = Color.FromArgb(5, 71, 153);
        using var skyStream = assembly.GetManifestResourceStream("T6Launcher.Hero.jpg")!;
        using var sourceSky = Image.FromStream(skyStream);
        var skyImage = new Bitmap(sourceSky);
        heading.BackgroundImage = skyImage;
        heading.BackgroundImageLayout = ImageLayout.Stretch;
        heading.Disposed += (_, _) => skyImage.Dispose();
        heading.Padding = new Padding(34, 12, 34, 15);
        Add(heading, title, bottom: 4);
        Add(heading, subtitle);
        Add(content, heading, bottom: 16);

        var overview = Card("遊戲環境檢查");
        var status = Grid();
        foreach (var (label, value) in new[] { ("遊戲瀏覽器", browserStatus),
                                               ("Flash 播放元件", flashStatus),
                                               ("網路連線", networkStatus) })
            AddPair(status, EntryLabel(label), value);
        SetStatus(networkStatus, "待測試");
        Add(overview, status);
        Add(content, overview, bottom: 12);

        var routes = Card("選擇遊戲線路");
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
        Add(routes, routeGrid, bottom: 6);
        StyleButton(retest);
        retest.Click += async (_, _) => await TestConnectionsAsync();
        var routeActions = Grid();
        AddPair(routeActions, Caption("顯示 HTTP 回應時間", 9, Muted), retest);
        Add(routes, routeActions);
        Add(content, routes, bottom: 14);

        StyleButton(play, primary: true);
        play.Font = new Font(Font.FontFamily, 15F, FontStyle.Bold);
        play.MinimumSize = new Size(0, 54);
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
        Add(content, Caption($"v{version}   ·   非官方玩家製作", 9, Muted));
    }

    private async Task TestConnectionsAsync()
    {
        retest.Enabled = false;
        SetStatus(networkStatus, "測試中…");
        foreach (var timing in timings)
            SetStatus(timing, "測試中…");

        using var client = new HttpClient(new HttpClientHandler { UseCookies = false });
        var cancellation = formCancellation.Token;
        var results = await Task.WhenAll(Entrances.Select(entry => MeasureConnectionAsync(client, entry.Url, cancellation)));
        if (cancellation.IsCancellationRequested)
            return;

        int fastest = -1;
        for (int i = 0; i < results.Length; i++)
        {
            if (results[i].Milliseconds is long elapsed
                && (fastest < 0 || elapsed < results[fastest].Milliseconds))
                fastest = i;
        }
        for (int i = 0; i < results.Length; i++)
        {
            var result = results[i];
            string label = result.Milliseconds is long elapsed
                ? $"{elapsed} ms" + (i == fastest ? "  推薦" : "")
                : result.Error;
            SetStatus(timings[i], label, i == fastest);
        }
        int reachable = results.Count(result => result.Milliseconds.HasValue);
        SetStatus(networkStatus, reachable > 0 ? $"●  {reachable}/{results.Length} 個入口可連線" : "入口皆未連通", reachable > 0);
        retest.Enabled = true;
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

    private static TableLayoutPanel Surface()
    {
        var panel = new RoundedPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, Margin = Padding.Empty,
        };
        return panel;
    }

    private static TableLayoutPanel Grid()
    {
        var table = Stack();
        table.ColumnCount = 2;
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44));
        return table;
    }

    private TableLayoutPanel Card(string title)
    {
        var card = Surface();
        card.BackColor = Color.White;
        card.Padding = new Padding(16, 12, 16, 11);
        var heading = Caption(title, 12, Cyan, FontStyle.Bold);
        heading.TextAlign = ContentAlignment.MiddleLeft;
        Add(card, heading, bottom: 7);
        return card;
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

    private sealed class RoundedPanel : TableLayoutPanel
    {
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
