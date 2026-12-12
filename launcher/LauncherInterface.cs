using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using static T6Launcher.LauncherGeometry;

namespace T6Launcher;

internal sealed partial class LauncherForm
{
    private static readonly Color Ink = Color.FromArgb(14, 44, 76);
    private static readonly Color Muted = Color.FromArgb(52, 81, 112);
    private static readonly Color Cyan = Color.FromArgb(0, 92, 174);
    private static readonly Color Green = Color.FromArgb(11, 105, 74);
    private static readonly Color Ice = Color.FromArgb(235, 249, 255);
    private readonly Label browserStatus = LabelWith("");
    private readonly Label flashStatus = LabelWith("");
    private readonly Label networkStatus = LabelWith("");
    private readonly Label setupHint = LabelWith("", ContentAlignment.MiddleLeft);
    private readonly Label firstRunHint = LabelWith("");
    private readonly TextBox loginAccount = LoginBox("帳號");
    private readonly TextBox loginPassword = LoginBox("密碼", masked: true);
    private readonly DownloadProgressBar downloadBar = new();
    private readonly SettingsButton openInstallFolder = new() { Text = "開啟安裝檔資料夾" };
    private readonly SettingsButton openBrowserFolder = new() { Text = "開啟瀏覽器資料夾" };
    private readonly LinkLabel settingsBack = Link("返回主畫面");
    private readonly SettingsButton localFlash = new() { Text = "選擇本機 Flash ZIP" };
    private readonly TextBox installedBrowserPath = PathBox("已安裝的瀏覽器位置");
    private readonly SettingsButton configure = new() { Text = "設定 Flash" };
    private readonly SettingsButton detectBrowserButton = new() { Text = "重新偵測" };
    private readonly SettingsButton browserInstall = new(primary: true) { Text = "下載指定瀏覽器" };
    private readonly LinkLabel directPlay = Link("直接進入遊戲");
    private readonly PlayButton play = new() { Text = "▶  開始遊戲" };
    private readonly LinkLabel retest = Link("重新測試");
    private readonly LinkLabel settings = Link("設定");
    private readonly LinkLabel repair = Link("修復遊戲");
    private readonly RouteChoice[] entranceChoices = new RouteChoice[Entrances.Length];
    private readonly DashboardPanel dashboard = new();
    private readonly Panel mainPanel = new() { BackColor = Color.Transparent };
    private readonly Panel settingsPanel = new() { BackColor = Color.Transparent };
    private readonly List<(Control Control, Rectangle Bounds, float Points, FontStyle Style)> placed = [];
    private readonly Dictionary<(float Points, FontStyle Style), Font> scaledFonts = [];
    private double fontScale;
    private double currentScale = 1;
    private Rectangle viewport;
    private bool useRoundedRegion;
    private bool testingConnections;
    private int automaticallySelectedRoute;
    private readonly CancellationTokenSource formCancellation = new();

    private void BuildInterface()
    {
        Text = "第六大陸啟動器";
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(7, 77, 146);
        ForeColor = Ink;
        DoubleBuffered = true;
        ResizeRedraw = true;

        var assembly = typeof(LauncherForm).Assembly;
        using (var iconStream = assembly.GetManifestResourceStream("T6Launcher.T6.ico")!)
        using (var sourceIcon = new Icon(iconStream))
        {
            var windowIcon = (Icon)sourceIcon.Clone();
            Icon = windowIcon;
            downloadBar.SetMarker(windowIcon.ToBitmap());
            Disposed += (_, _) => windowIcon.Dispose();
        }
        using var backdropStream = assembly.GetManifestResourceStream("T6Launcher.Backdrop.jpg")!;
        using var sourceBackdrop = Image.FromStream(backdropStream);
        BackgroundImage = new Bitmap(sourceBackdrop);
        Disposed += (_, _) =>
        {
            BackgroundImage?.Dispose();
            foreach (var font in scaledFonts.Values)
                font.Dispose();
        };

        var workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        int dpi = DeviceDpi;
        int desiredWidth = Math.Min(CanvasWidth * dpi / 96, Math.Max(1, workingArea.Width - 48));
        int desiredHeight = Math.Min(CanvasHeight * dpi / 96, Math.Max(1, workingArea.Height - 92));
        ClientSize = Fit(new Size(desiredWidth, desiredHeight)).Size;
        MinimumSize = SizeFromClientSize(new Size(720, 450));
        Location = new Point(workingArea.Left + (workingArea.Width - Width) / 2,
            workingArea.Top + (workingArea.Height - Height) / 2);

        dashboard.Controls.Add(mainPanel);
        dashboard.Controls.Add(settingsPanel);
        Controls.Add(dashboard);
        settingsPanel.Visible = false;
        settingsPanel.VisibleChanged += (_, _) => mainPanel.Visible = !settingsPanel.Visible;
        BuildMainPanel();
        BuildSettingsPanel();

        ClientSizeChanged += (_, _) => PositionDashboard();
        DpiChanged += (_, _) => BeginInvoke(PositionDashboard);
        PositionDashboard();
    }

    private void BuildMainPanel()
    {
        AddEnvironmentStatus(18, "瀏覽器", browserStatus);
        AddEnvironmentStatus(157, "Flash", flashStatus);
        AddEnvironmentStatus(296, "網路", networkStatus);
        SetStatus(networkStatus, "待測試");
        Place(mainPanel, new Panel { BackColor = Color.FromArgb(140, 186, 214) }, 20, 58, 402, 1);

        Place(mainPanel, LabelWith("選擇遊戲線路", ContentAlignment.MiddleLeft), 20, 64, 250, 32, 14, FontStyle.Bold);
        Place(mainPanel, retest, 322, 65, 100, 30, 10, FontStyle.Bold);
        retest.TextAlign = ContentAlignment.MiddleRight;
        retest.Click += async (_, _) => await TestConnectionsAsync();
        for (int i = 0; i < Entrances.Length; i++)
        {
            var choice = new RouteChoice
            {
                Text = Entrances[i].Name, AccessibleDescription = "由啟動器自動選擇",
                AutoCheck = false, TabStop = false, Checked = i == 0,
            };
            choice.SetResult("待測試", false);
            entranceChoices[i] = choice;
            Place(mainPanel, choice, 20, 99 + i * 28, 402, 26, 10.5f, FontStyle.Bold);
        }

        Place(mainPanel, LabelWith("帳號", ContentAlignment.MiddleLeft), 20, 240, 194, 16, 8.5f, FontStyle.Bold);
        Place(mainPanel, LabelWith("密碼", ContentAlignment.MiddleLeft), 228, 240, 194, 16, 8.5f, FontStyle.Bold);
        Place(mainPanel, new PathField(loginAccount), 20, 257, 194, 28, 10);
        Place(mainPanel, new PathField(loginPassword), 228, 257, 194, 28, 10);
        Place(mainPanel, play, 20, 296, 402, 48, 17, FontStyle.Bold);
        play.Click += async (_, _) => await StartGameAsync();
        AcceptButton = play;
        firstRunHint.ForeColor = Muted;
        firstRunHint.TextAlign = ContentAlignment.MiddleLeft;
        Place(mainPanel, firstRunHint, 20, 349, 256, 18, 8);
        Place(mainPanel, directPlay, 284, 349, 138, 18, 9);
        directPlay.TextAlign = ContentAlignment.MiddleRight;
        directPlay.Click += async (_, _) => await StartGameAsync(direct: true);

        var faq = Link("常見問題");
        Place(mainPanel, settings, 20, 371, 134, 26, 10);
        Place(mainPanel, repair, 154, 371, 134, 26, 10);
        Place(mainPanel, faq, 288, 371, 134, 26, 10);
        Place(mainPanel, new Panel { BackColor = Color.FromArgb(140, 186, 214) }, 34, 369, 374, 1);
        settings.Click += (_, _) => settingsPanel.Show();
        repair.Click += async (_, _) =>
        {
            DetectBrowser();
            settingsPanel.Show();
            if (browser is null)
                return;
            if (GameSetup.FlashReady(browser))
            {
                MessageBox.Show(this, "瀏覽器與 Flash 已通過檢查。", Text);
                return;
            }
            await ConfigureFlashAsync();
        };
        faq.Click += (_, _) => MessageBox.Show(this,
            "按「開始遊戲」後，在啟動器輸入帳密。網站無法完成登入時，啟動器會開啟選中的線路，也可以按「直接進入遊戲」開啟同一條線路。\n\n"
            + "遊戲卡頓：可按「重新測試」，啟動器會重新選擇延遲最低的可靠入口。\n\n"
            + "指定瀏覽器與 Flash 已停止安全更新。請只用來開啟遊戲。",
            "第六大陸常見問題", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void AddEnvironmentStatus(int x, string title, Label status)
    {
        Place(mainPanel, LabelWith(title), x, 10, 128, 22, 11, FontStyle.Bold);
        Place(mainPanel, status, x, 33, 128, 19, 8.5f);
    }

    private void BuildSettingsPanel()
    {
        Place(settingsPanel, LabelWith("遊戲環境設定", ContentAlignment.MiddleLeft), 20, 15, 255, 32, 14, FontStyle.Bold);
        Place(settingsPanel, settingsBack, 305, 15, 116, 32, 10);
        settingsBack.Click += (_, _) => settingsPanel.Hide();
        Place(settingsPanel, setupHint, 20, 50, 402, 45, 10);
        Place(settingsPanel, downloadBar, 20, 96, 402, 35);
        downloadBar.Visible = false;

        Place(settingsPanel, LabelWith("安裝程式儲存位置", ContentAlignment.MiddleLeft), 20, 135, 402, 19, 9, FontStyle.Bold);
        var installerPath = PathBox("安裝程式儲存位置");
        installerPath.Text = GameSetup.BrowserInstallerPath;
        Place(settingsPanel, new PathField(installerPath), 20, 155, 402, 28, 9);
        openInstallFolder.Click += (_, _) => OpenInstallFolder();
        Place(settingsPanel, openInstallFolder, 20, 186, 151, 23, 8.5f);

        Place(settingsPanel, LabelWith("已安裝的瀏覽器位置", ContentAlignment.MiddleLeft), 20, 214, 402, 19, 9, FontStyle.Bold);
        Place(settingsPanel, new PathField(installedBrowserPath), 20, 235, 402, 28, 9);
        openBrowserFolder.Click += (_, _) =>
        {
            if (browser is not null)
                OpenFolder(Path.GetDirectoryName(browser)!);
        };
        Place(settingsPanel, openBrowserFolder, 20, 266, 151, 23, 8.5f);

        browserInstall.Click += async (_, _) => await BrowserInstallClickedAsync();
        detectBrowserButton.Click += (_, _) => DetectBrowser();
        configure.Click += async (_, _) => await ConfigureFlashAsync();
        Place(settingsPanel, browserInstall, 20, 299, 160, 36, 10, FontStyle.Bold);
        Place(settingsPanel, detectBrowserButton, 189, 299, 108, 36, 10);
        Place(settingsPanel, configure, 306, 299, 116, 36, 10);
        Place(settingsPanel, localFlash, 20, 341, 158, 24, 8.5f);
        localFlash.Click += async (_, _) =>
        {
            if (browser is null)
            {
                ShowError("請先完成遊戲瀏覽器的安裝。");
                return;
            }
            using var picker = new OpenFileDialog
            {
                Title = "選擇專案提供的 ppflash.zip",
                Filter = "Flash 壓縮檔 (*.zip)|*.zip",
                CheckFileExists = true,
                Multiselect = false,
            };
            if (picker.ShowDialog(this) == DialogResult.OK)
                await ConfigureFlashAsync(picker.FileName);
        };
        var version = Application.ProductVersion.Split('+')[0];
        Place(settingsPanel, LabelWith($"v{version} · 非官方玩家製作", ContentAlignment.MiddleRight), 195, 369, 227, 19, 8);
    }

    private void Place(Control parent, Control control, int x, int y, int width, int height,
        float points = 10, FontStyle style = FontStyle.Regular)
    {
        parent.Controls.Add(control);
        placed.Add((control, new Rectangle(x, y, width, height), points, style));
    }

    private void PositionDashboard()
    {
        viewport = Fit(ClientSize);
        if (viewport.Width < 1)
            return;

        currentScale = Math.Min((double)viewport.Width / CanvasWidth, (double)viewport.Height / CanvasHeight);
        var bounds = ScaleBounds(Dashboard, currentScale);
        bounds.Offset(viewport.Location);
        var newFontScale = currentScale * 96 / DeviceDpi;
        var previousFonts = newFontScale == fontScale ? [] : scaledFonts.Values.ToArray();
        if (newFontScale != fontScale)
        {
            scaledFonts.Clear();
            fontScale = newFontScale;
        }

        dashboard.SuspendLayout();
        mainPanel.SuspendLayout();
        settingsPanel.SuspendLayout();
        dashboard.Bounds = bounds;
        SetRoundedRegion(dashboard, Math.Max(2, (int)Math.Round(34 * currentScale)));
        mainPanel.Bounds = dashboard.ClientRectangle;
        settingsPanel.Bounds = dashboard.ClientRectangle;

        foreach (var (control, originalBounds, points, style) in placed)
        {
            var key = (points, style);
            if (!scaledFonts.TryGetValue(key, out var font))
            {
                font = new Font("Microsoft JhengHei UI", (float)(points * fontScale), style);
                scaledFonts.Add(key, font);
            }
            control.Font = font;
            control.Bounds = ScaleBounds(originalBounds, currentScale);
        }

        foreach (var font in previousFonts)
            font.Dispose();
        settingsPanel.ResumeLayout(false);
        mainPanel.ResumeLayout(false);
        dashboard.ResumeLayout(false);
        UpdateOuterCornerRegion();
        Invalidate(invalidateChildren: true);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        if (BackgroundImage is not null && !viewport.IsEmpty)
            e.Graphics.DrawImage(BackgroundImage, viewport);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int rounded = 2;
        const int windowCornerPreference = 33;
        useRoundedRegion = DwmSetWindowAttribute(Handle, windowCornerPreference, ref rounded, sizeof(int)) != 0;
        UpdateOuterCornerRegion();
    }

    private void UpdateOuterCornerRegion()
    {
        if (!useRoundedRegion)
            return;
        if (WindowState != FormWindowState.Normal)
            Region = null;
        else if (Width > 0 && Height > 0)
            SetRoundedRegion(this, Math.Max(2, LogicalToDeviceUnits(14)));
    }

    protected override void WndProc(ref Message message)
    {
        const int sizing = 0x0214;
        if (message.Msg == sizing && message.LParam != IntPtr.Zero)
        {
            var rect = Marshal.PtrToStructure<WindowRect>(message.LParam);
            var frame = new Size(Width - ClientSize.Width, Height - ClientSize.Height);
            var proposed = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            var result = ConstrainResize(proposed, frame, message.WParam.ToInt32());
            rect.Left = result.Left;
            rect.Top = result.Top;
            rect.Right = result.Right;
            rect.Bottom = result.Bottom;
            Marshal.StructureToPtr(rect, message.LParam, false);
            message.Result = new IntPtr(1);
            return;
        }
        base.WndProc(ref message);
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowRect
    {
        internal int Left, Top, Right, Bottom;
    }

    private static Label LabelWith(string text, ContentAlignment align = ContentAlignment.MiddleCenter) =>
        new() { Text = text, TextAlign = align, ForeColor = Ink, BackColor = Color.Transparent };

    private static LinkLabel Link(string text) => new()
    {
        Text = text, TextAlign = ContentAlignment.MiddleCenter, LinkColor = Cyan,
        BackColor = Color.Transparent, LinkBehavior = LinkBehavior.HoverUnderline, Cursor = Cursors.Hand,
    };

    private static TextBox PathBox(string name) => new()
    {
        AccessibleName = name + "，可複製", ReadOnly = true, BackColor = Ice, ForeColor = Ink,
        BorderStyle = BorderStyle.None, AutoSize = false,
    };

    private static TextBox LoginBox(string name, bool masked = false) => new()
    {
        AccessibleName = name, BackColor = Ice, ForeColor = Ink, BorderStyle = BorderStyle.None,
        AutoSize = false, MaxLength = 256, UseSystemPasswordChar = masked, PlaceholderText = "輸入" + name,
    };

    private static void SetStatus(Label label, string text, bool positive = false)
    {
        label.Text = text;
        label.ForeColor = positive ? Green : Muted;
    }

    private async Task TestConnectionsAsync()
    {
        if (testingConnections)
            return;
        testingConnections = true;
        retest.Enabled = false;
        RefreshStatus();
        foreach (var route in entranceChoices)
            route.SetResult("測試中…", false);

        using var client = new HttpClient(new HttpClientHandler { UseCookies = false });
        client.DefaultRequestHeaders.ConnectionClose = true;
        var cancellation = formCancellation.Token;
        try
        {
            var results = await LineSampler.RunAsync(client, Entrances.Select(entry => entry.Url).ToArray(),
                round => SetStatus(networkStatus, $"測試 {round}/{LineSampler.Rounds}"), cancellation);
            cancellation.ThrowIfCancellationRequested();

            int recommended = LineSampler.Choose(results);
            if (recommended >= 0)
                automaticallySelectedRoute = recommended;
            for (int i = 0; i < results.Length; i++)
            {
                entranceChoices[i].Checked = i == automaticallySelectedRoute;
                var result = results[i];
                string label = result.StoppedEarly ? "已提前結束" : result.Successes switch
                {
                    0 => result.LastError,
                    1 => "僅 1/3 成功",
                    2 => $"{result.Median} ms (2/3)",
                    _ => $"{result.Median} ms",
                };
                entranceChoices[i].SetResult(label, i == recommended);
            }
            int reliable = results.Count(result => !result.StoppedEarly && result.Successes >= LineSampler.MinimumSuccessfulRounds);
            string networkSummary = reliable == 0 ? "沒有穩定線路"
                : results.Any(result => result.StoppedEarly) ? "●  測速完成"
                : $"●  {reliable}/{results.Length} 可連線";
            SetStatus(networkStatus, networkSummary, reliable > 0);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // The window closed while a round was running.
        }
        finally
        {
            testingConnections = false;
            if (!cancellation.IsCancellationRequested)
            {
                retest.Enabled = true;
                RefreshStatus();
            }
        }
    }

    private static GraphicsPath RoundedOutline(Rectangle area, int diameter)
    {
        diameter = Math.Clamp(diameter, 1, Math.Max(1, Math.Min(area.Width, area.Height)));
        var outline = new GraphicsPath();
        outline.AddArc(area.Left, area.Top, diameter, diameter, 180, 90);
        outline.AddArc(area.Right - diameter, area.Top, diameter, diameter, 270, 90);
        outline.AddArc(area.Right - diameter, area.Bottom - diameter, diameter, diameter, 0, 90);
        outline.AddArc(area.Left, area.Bottom - diameter, diameter, diameter, 90, 90);
        outline.CloseFigure();
        return outline;
    }

    private static void SetRoundedRegion(Control control, int diameter)
    {
        using var outline = RoundedOutline(new Rectangle(Point.Empty, control.Size), diameter);
        control.Region = new Region(outline);
    }

    private sealed class DashboardPanel : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            PaintSurface(e.Graphics);
        }

        private void PaintSurface(Graphics graphics)
        {
            var area = new Rectangle(0, 0, Width, Height);
            if (area.Width < 1 || area.Height < 1)
                return;
            if (Parent is not LauncherForm window || window.BackgroundImage is not Image backdrop)
            {
                using var fallback = new SolidBrush(Ice);
                graphics.FillRectangle(fallback, area);
                return;
            }

            var art = window.viewport;
            art.Offset(-Left, -Top);
            graphics.DrawImage(backdrop, art);

            using var tint = new LinearGradientBrush(area, Color.FromArgb(234, 236, 250, 255),
                Color.FromArgb(215, 172, 227, 250), LinearGradientMode.Vertical);
            graphics.FillRectangle(tint, area);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var outline = RoundedOutline(Rectangle.Inflate(area, -1, -1),
                Math.Max(2, (int)Math.Round(window.currentScale * 32)));
            using var edge = new Pen(Color.FromArgb(230, Color.White), 1.3f);
            graphics.DrawPath(edge, outline);
        }

        internal static void PaintBeneath(Control control, Graphics graphics)
        {
            if (control.Parent is not Panel page || page.Parent is not DashboardPanel dashboard)
            {
                using var fallback = new SolidBrush(Ice);
                graphics.FillRectangle(fallback, control.ClientRectangle);
                return;
            }

            // Fill the owner-drawn buffer before drawing antialiased corners.
            // Use the dashboard's coordinates so its image and gradient line up.
            var saved = graphics.Save();
            graphics.SetClip(control.ClientRectangle, CombineMode.Intersect);
            graphics.TranslateTransform(-page.Left - control.Left, -page.Top - control.Top);
            dashboard.PaintSurface(graphics);
            graphics.Restore(saved);
        }
    }

    private sealed class PathField : Panel
    {
        private readonly TextBox value;

        internal PathField(TextBox textBox)
        {
            value = textBox;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Controls.Add(value);
            value.GotFocus += (_, _) => Invalidate();
            value.LostFocus += (_, _) => Invalidate();
            value.FontChanged += (_, _) => PerformLayout();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int padding = Math.Max(4, (int)Math.Round(Height * .37));
            int textHeight = Math.Min(value.PreferredHeight, Height);
            value.SetBounds(padding, (Height - textHeight) / 2,
                Math.Max(0, Width - padding * 2), textHeight);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2)
                return;
            DashboardPanel.PaintBeneath(this, e.Graphics);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = Rectangle.Inflate(ClientRectangle, -1, -1);
            using var outline = RoundedOutline(bounds, Math.Max(2, Height * 2 / 3));
            using var fill = new SolidBrush(Ice);
            using var edge = new Pen(value.Focused ? Cyan : Color.FromArgb(132, 188, 221),
                value.Focused ? 1.6f : 1f);
            e.Graphics.FillPath(fill, outline);
            e.Graphics.DrawPath(edge, outline);
        }
    }

    private sealed class SettingsButton : Button
    {
        private readonly bool primary;
        private bool hovered;

        internal SettingsButton(bool primary = false)
        {
            this.primary = primary;
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2)
                return;
            DashboardPanel.PaintBeneath(this, e.Graphics);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var top = primary && Enabled ? Color.FromArgb(19, hovered ? 124 : 111, 203) : Color.FromArgb(245, 253, 255);
            var bottom = primary && Enabled ? Color.FromArgb(4, 74, 152)
                : hovered && Enabled ? Color.FromArgb(192, 230, 253) : Color.FromArgb(218, 240, 253);
            var edgeColor = primary && Enabled ? Color.FromArgb(16, 85, 154) : Color.FromArgb(137, 190, 223);
            var textColor = Enabled ? (primary ? Color.White : Ink) : Muted;
            var area = Rectangle.Inflate(ClientRectangle, -1, -1);
            using var shape = RoundedOutline(area, Math.Max(2, Height * 3 / 4));
            using var fill = new LinearGradientBrush(ClientRectangle, top, bottom, LinearGradientMode.Vertical);
            using var edge = new Pen(edgeColor);
            e.Graphics.FillPath(fill, shape);
            e.Graphics.DrawPath(edge, shape);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -5, -4), textColor, bottom);
        }
    }

    private sealed class DownloadProgressBar : Control
    {
        private readonly System.Windows.Forms.Timer animation = new() { Interval = 32 };
        private long started;
        private int? percent;
        private Bitmap? marker;

        internal void SetMarker(Bitmap image)
        {
            marker?.Dispose();
            marker = image;
        }

        internal DownloadProgressBar()
        {
            AccessibleRole = AccessibleRole.ProgressBar;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            animation.Tick += (_, _) => Invalidate();
        }

        internal void Begin(string label)
        {
            AccessibleName = label;
            UpdateProgress(null);
            Show();
        }

        internal void UpdateProgress(int? progress)
        {
            if (progress is null && percent.HasValue)
                started = Environment.TickCount64;
            percent = progress;
            AccessibleDescription = progress is int value ? $"{value}%" : "正在準備";
            RefreshAnimation();
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            started = Environment.TickCount64;
            RefreshAnimation();
        }

        private void RefreshAnimation()
        {
            if (!Disposing && !IsDisposed)
                animation.Enabled = Visible && percent is null;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 30 || Height < 8)
                return;
            DashboardPanel.PaintBeneath(this, e.Graphics);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;

            int markerSize = Math.Min(Height - 4, Width / 4);
            int margin = markerSize / 2 + 1;
            int trackHeight = Math.Max(5, Height / 3);
            var track = new Rectangle(margin, (Height - trackHeight) / 2,
                Width - margin * 2 - 1, trackHeight);
            using var trackPath = RoundedOutline(track, trackHeight);
            using var trackFill = new SolidBrush(Color.FromArgb(240, 251, 255));
            using var trackBorder = new Pen(Color.FromArgb(96, 152, 202));
            e.Graphics.FillPath(trackFill, trackPath);
            e.Graphics.DrawPath(trackBorder, trackPath);

            double position = percent is int value ? value / 100d
                : (1 - Math.Cos((Environment.TickCount64 - started) * Math.PI / 950)) / 2;
            int markerX = track.Left + (int)Math.Round(track.Width * position);
            int fillWidth = percent is null ? track.Width / 5 : markerX - track.Left;
            if (fillWidth > 0)
            {
                int left = percent is null ? markerX - fillWidth / 2 : track.Left;
                var area = new Rectangle(left, track.Top, fillWidth, track.Height);
                using var fillPath = RoundedOutline(area, track.Height);
                using var gradient = new LinearGradientBrush(track, Color.FromArgb(0, 124, 220),
                    Color.FromArgb(227, 43, 156), LinearGradientMode.Horizontal);
                var clip = e.Graphics.Save();
                e.Graphics.SetClip(trackPath, CombineMode.Intersect);
                e.Graphics.FillPath(gradient, fillPath);
                e.Graphics.Restore(clip);
            }

            if (marker is Bitmap image)
                e.Graphics.DrawImage(image, new Rectangle(markerX - markerSize / 2,
                    (Height - markerSize) / 2, markerSize, markerSize));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animation.Dispose();
                marker?.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    private sealed class RouteChoice : RadioButton
    {
        private string result = "";
        private bool fastest;

        internal RouteChoice()
        {
            BackColor = Color.Transparent;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal void SetResult(string text, bool isFastest)
        {
            result = text;
            fastest = isFastest;
            AccessibleDescription = isFastest ? text + "，推薦線路" : text;
            Invalidate();
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2)
                return;
            DashboardPanel.PaintBeneath(this, e.Graphics);
            double scale = Height / 26d;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var shape = RoundedOutline(new Rectangle(0, 0, Width - 1, Height - 1), (int)(15 * scale));
            using var fill = new LinearGradientBrush(ClientRectangle,
                Checked ? Color.FromArgb(215, 248, 255) : Color.FromArgb(244, 253, 255),
                Checked ? Color.FromArgb(151, 215, 249) : Color.FromArgb(225, 245, 253),
                LinearGradientMode.Horizontal);
            e.Graphics.FillPath(fill, shape);

            int circle = Math.Max(3, (int)Math.Round(15 * scale));
            var marker = new Rectangle((int)(12 * scale), (Height - circle) / 2, circle, circle);
            using var dotOutline = new Pen(Checked ? Cyan : Color.FromArgb(96, 133, 159), Math.Max(1, (float)scale));
            e.Graphics.FillEllipse(Brushes.White, marker);
            e.Graphics.DrawEllipse(dotOutline, marker);
            if (Checked)
            {
                using var blue = new SolidBrush(Cyan);
                var dot = Rectangle.Inflate(marker, -Math.Max(2, (int)(3 * scale)), -Math.Max(2, (int)(3 * scale)));
                e.Graphics.FillEllipse(blue, dot);
            }

            var nameBounds = ScaleBounds(new Rectangle(42, 0, 130, 26), scale);
            TextRenderer.DrawText(e.Graphics, Text, Font, nameBounds, Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            int resultWidth = (int)Math.Round(128 * scale);
            var resultBounds = new Rectangle(Width - resultWidth - (int)(11 * scale), 0, resultWidth, Height);
            TextRenderer.DrawText(e.Graphics, result, Font, resultBounds, Ink,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (fastest)
            {
                var badge = ScaleBounds(new Rectangle(175, 3, 93, 20), scale);
                using var badgeShape = RoundedOutline(badge, badge.Height);
                using var blue = new SolidBrush(Cyan);
                e.Graphics.FillPath(blue, badgeShape);
                TextRenderer.DrawText(e.Graphics, "推薦線路", Font, badge, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -4, -3));
        }
    }

    private sealed class PlayButton : Button
    {
        internal PlayButton()
        {
            FlatStyle = FlatStyle.Flat;
            UseVisualStyleBackColor = false;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 2 || Height < 2)
                return;
            DashboardPanel.PaintBeneath(this, e.Graphics);
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
            var top = Enabled ? Color.FromArgb(255, hover ? 100 : 77, 183) : Color.FromArgb(104, 144, 172);
            var bottom = Enabled ? Color.FromArgb(199, 0, 103) : Color.FromArgb(75, 114, 146);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var shape = RoundedOutline(new Rectangle(0, 0, Width - 1, Height - 1), Math.Max(2, Height * 2 / 3));
            using var fill = new LinearGradientBrush(ClientRectangle, top, bottom, LinearGradientMode.Vertical);
            e.Graphics.FillPath(fill, shape);
            using var edge = new Pen(Color.FromArgb(155, Color.White));
            e.Graphics.DrawPath(edge, shape);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -8, -6));
        }
    }
}
