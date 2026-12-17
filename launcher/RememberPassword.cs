using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Text.Json;

namespace T6Launcher;

internal sealed partial class LauncherForm
{
    private readonly RememberToggle rememberPassword = new();
    private string? autofilledAccount;

    private void BuildAccountField()
    {
        var accounts = new SettingsButton { Text = "▾", AccessibleName = T("已儲存的帳號") };
        var field = new PathField(loginAccount, accounts);
        Place(mainPanel, field, 20, 257, 194, 28, 10);
        Place(mainPanel, rememberPassword, 99, 236, 115, 20, 8.5f, FontStyle.Bold);
        accounts.Click += (_, _) => ShowSavedAccounts(accounts);
        loginAccount.KeyDown += (_, e) =>
        {
            if (e.Alt && e.KeyCode == Keys.Down)
            {
                e.SuppressKeyPress = true;
                ShowSavedAccounts(accounts);
            }
        };
        loginAccount.TextChanged += (_, _) =>
        {
            if (autofilledAccount is null || loginAccount.Text == autofilledAccount)
                return;
            autofilledAccount = null;
            loginPassword.Clear();
            rememberPassword.Checked = false;
        };

        var hint = new ToolTip();
        hint.SetToolTip(accounts, T("選擇已儲存的帳號"));
        hint.SetToolTip(rememberPassword, T("此電腦確認登入成功後，才會加密儲存帳號和密碼。"));
        field.Disposed += (_, _) => hint.Dispose();
    }

    private void ShowSavedAccounts(Control anchor)
    {
        Dictionary<string, string> entries;
        try { entries = SavedLogins.Read(); }
        catch (Exception error) when (IsSavedLoginError(error))
        {
            ShowNotice(T("無法讀取登入記錄"), T("請使用原本儲存記錄的 Windows 帳戶，或手動輸入帳密。"));
            return;
        }

        var menu = new ContextMenuStrip { Font = loginAccount.Font, BackColor = Ice, ShowImageMargin = false };
        foreach (var account in entries.Keys.OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase))
        {
            string password = entries[account];
            var item = new ToolStripMenuItem(account.Replace("&", "&&"))
            {
                Checked = account == loginAccount.Text,
                ForeColor = Ink,
            };
            item.Click += (_, _) =>
            {
                loginAccount.Text = account;
                autofilledAccount = account;
                loginPassword.Clear();
                loginPassword.Text = password;
                rememberPassword.Checked = true;
                loginPassword.Focus();
                loginPassword.SelectionStart = loginPassword.TextLength;
            };
            menu.Items.Add(item);
        }

        string current = loginAccount.Text.Trim();
        if (entries.Count == 0)
            menu.Items.Add(new ToolStripMenuItem(T("尚無已儲存的帳號")) { Enabled = false });
        else if (entries.ContainsKey(current))
        {
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(T("移除此帳號的登入記錄"), null, (_, _) => ForgetSavedAccount(current));
        }

        menu.Closed += (_, _) => BeginInvoke(menu.Dispose);
        menu.Show(anchor, new Point(anchor.Width, anchor.Height), ToolStripDropDownDirection.BelowLeft);
    }

    private void ForgetSavedAccount(string account)
    {
        try { SavedLogins.Remove(account); }
        catch (Exception error) when (IsSavedLoginError(error))
        {
            ShowNotice(T("無法移除登入記錄"), T("請確認啟動器資料夾的 Data 目錄可寫入後再試。"));
            return;
        }

        if (autofilledAccount == account)
        {
            autofilledAccount = null;
            loginPassword.Clear();
        }
        rememberPassword.Checked = false;
    }

    private async Task RememberConfirmedLoginAsync(Task<LoginHandoff.Result> confirmed, string account, string password,
        CancellationToken cancellation)
    {
        if (!(await confirmed).SaveEligible || cancellation.IsCancellationRequested || IsDisposed || Disposing || !rememberPassword.Checked)
            return;
        try { SavedLogins.Save(account, password); }
        catch (Exception error) when (IsSavedLoginError(error))
        {
            ShowNotice(T("無法儲存登入記錄"), T("請確認啟動器資料夾的 Data 目錄可寫入，並使用原本儲存記錄的 Windows 帳戶。"));
        }
    }

    private static bool IsSavedLoginError(Exception error) =>
        error is IOException or UnauthorizedAccessException or Win32Exception or JsonException;

    private sealed class RememberToggle : CheckBox
    {
        internal RememberToggle()
        {
            Text = T("記住密碼");
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 3 || Height < 3)
                return;
            var graphics = e.Graphics;
            DashboardPanel.PaintBeneath(this, graphics);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var area = Rectangle.Inflate(ClientRectangle, -1, -1);
            using var shape = RoundedOutline(area, Height);
            using var fill = new LinearGradientBrush(ClientRectangle, Color.FromArgb(248, 253, 255),
                Checked ? Color.FromArgb(181, 225, 250) : Color.FromArgb(219, 241, 253), LinearGradientMode.Vertical);
            using var border = new Pen(Checked || (Focused && ShowFocusCues) ? Cyan : Color.FromArgb(132, 188, 221));
            graphics.FillPath(fill, shape);
            graphics.DrawPath(border, shape);

            int mark = Math.Max(6, Height * 3 / 5);
            var square = new Rectangle(Height / 2, (Height - mark) / 2, mark, mark);
            using var box = RoundedOutline(square, 4);
            using var boxFill = new SolidBrush(Checked ? Cyan : Color.White);
            graphics.FillPath(boxFill, box);
            graphics.DrawPath(border, box);
            if (Checked)
            {
                using var check = new Pen(Color.White, Math.Max(1, mark / 8f));
                graphics.DrawLines(check, new PointF[] {
                    new(square.Left + mark * .22f, square.Top + mark * .52f),
                    new(square.Left + mark * .42f, square.Top + mark * .71f),
                    new(square.Left + mark * .79f, square.Top + mark * .28f),
                });
            }

            var textArea = Rectangle.FromLTRB(square.Right + 5, 0, Width - 3, Height);
            TextRenderer.DrawText(graphics, Text, Font, textArea, Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }
}
