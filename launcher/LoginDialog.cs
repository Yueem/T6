namespace T6Launcher;

internal sealed class LoginDialog : Form
{
    private readonly TextBox account = new() { MaxLength = 256, Dock = DockStyle.Fill };
    private readonly TextBox password = new() { MaxLength = 256, Dock = DockStyle.Fill, UseSystemPasswordChar = true };

    internal string Account => account.Text;
    internal string Password => password.Text;
    internal void ClearPassword() => password.Clear();

    internal LoginDialog(string route)
    {
        Text = "第六大陸網站登入";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Microsoft JhengHei UI", 10F);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var layout = new TableLayoutPanel
        {
            AutoSize = true, ColumnCount = 2, Padding = new Padding(18, 14, 18, 12), Dock = DockStyle.Fill,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 300));

        void FullWidth(Control child, int row)
        {
            layout.Controls.Add(child, 0, row);
            layout.SetColumnSpan(child, 2);
        }

        FullWidth(new Label { Text = "登入後進入 " + route, AutoSize = true, Margin = new Padding(3, 4, 3, 12) }, 0);
        layout.Controls.Add(new Label { Text = "帳號", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
        layout.Controls.Add(account, 1, 1);
        layout.Controls.Add(new Label { Text = "密碼", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
        layout.Controls.Add(password, 1, 2);
        FullWidth(new Label
        {
            Text = "官網透過 HTTP 登入，傳輸不加密。",
            AutoSize = true,
            ForeColor = Color.FromArgb(117, 66, 14),
            Margin = new Padding(3, 8, 3, 6),
        }, 3);

        var buttons = new FlowLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft,
        };
        var cancel = new Button { Text = "取消", AutoSize = true, DialogResult = DialogResult.Cancel };
        var login = new Button { Text = "登入並開始遊戲", AutoSize = true, DialogResult = DialogResult.OK, Enabled = false };
        buttons.Controls.AddRange([login, cancel]);
        FullWidth(buttons, 4);
        Controls.Add(layout);
        AcceptButton = login;
        CancelButton = cancel;
        account.TextChanged += (_, _) => login.Enabled = account.Text.Trim().Length > 0 && password.TextLength > 0;
        password.TextChanged += (_, _) => login.Enabled = account.Text.Trim().Length > 0 && password.TextLength > 0;
        Shown += (_, _) => account.Focus();
    }
}
