using System.Drawing.Drawing2D;

namespace T6Launcher;

internal sealed partial class LauncherForm
{
    private void ShowNotice(string title, string message, bool warning = false)
    {
        using var dialog = new LauncherDialog(this, title, message, warning, confirmation: false);
        dialog.ShowDialog(this);
    }

    private bool ConfirmAction(string title, string message)
    {
        using var dialog = new LauncherDialog(this, title, message, warning: true, confirmation: true);
        return dialog.ShowDialog(this) == DialogResult.Yes;
    }

    private sealed class LauncherDialog : Form
    {
        internal LauncherDialog(LauncherForm owner, string title, string message, bool warning, bool confirmation)
        {
            Text = title;
            Icon = owner.Icon;
            Font = new Font("Microsoft JhengHei UI", 10F);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            BackColor = Ice;
            ForeColor = Ink;

            const int width = 440;
            const int gutter = 20;
            int textWidth = width - gutter * 2;
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
            int textHeight = TextRenderer.MeasureText(message, Font, new Size(textWidth, 1500), flags).Height;
            int bodyHeight = Math.Clamp(textHeight + 20, 68, 240);
            ClientSize = new Size(width, 55 + bodyHeight + 78);

            var heading = new DialogHeader
            {
                Location = Point.Empty,
                Size = new Size(width, 55),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            };
            var titleLabel = new Label
            {
                Text = title, AutoEllipsis = true, AutoSize = false, BackColor = Color.Transparent,
                ForeColor = Ink, TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(56, 0), Size = new Size(width - 56 - gutter, 55),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Font = new Font(Font.FontFamily, 13F, FontStyle.Bold),
            };
            var tone = new Label
            {
                Text = warning ? "!" : "i", BackColor = Color.Transparent,
                ForeColor = warning ? Color.FromArgb(138, 76, 22) : Cyan,
                TextAlign = ContentAlignment.MiddleCenter, Location = new Point(gutter, 13), Size = new Size(24, 28),
                Font = new Font(Font.FontFamily, 15F, FontStyle.Bold),
            };
            heading.Controls.AddRange([tone, titleLabel]);

            var details = new RichTextBox
            {
                AccessibleName = "提示內容",
                Text = message, ReadOnly = true, DetectUrls = false,
                BackColor = Ice, ForeColor = Ink, BorderStyle = BorderStyle.None,
                ScrollBars = RichTextBoxScrollBars.Vertical, HideSelection = false,
                Location = new Point(gutter, 70), Size = new Size(textWidth, bodyHeight),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            };
            details.Select(0, 0);

            int buttonY = ClientSize.Height - 51;
            var rule = new Panel
            {
                BackColor = Color.FromArgb(177, 214, 239),
                Location = new Point(gutter, buttonY - 10), Size = new Size(textWidth, 1),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
            };
            var primary = new SettingsButton(primary: true)
            {
                Text = confirmation ? "選擇本機 ZIP" : "確定",
                DialogResult = confirmation ? DialogResult.Yes : DialogResult.OK,
                Location = new Point(width - gutter - (confirmation ? 124 : 90), buttonY),
                Size = new Size(confirmation ? 124 : 90, 34),
                Anchor = AnchorStyles.Right | AnchorStyles.Bottom,
            };

            Controls.AddRange([heading, details, rule, primary]);
            Button defaultButton = primary;
            if (confirmation)
            {
                var cancel = new SettingsButton
                {
                    Text = "取消", DialogResult = DialogResult.No,
                    Location = new Point(primary.Left - 98, buttonY), Size = new Size(88, 34),
                    Anchor = AnchorStyles.Right | AnchorStyles.Bottom,
                };
                Controls.Add(cancel);
                defaultButton = cancel;
            }
            AcceptButton = defaultButton;
            CancelButton = defaultButton;
            Shown += (_, _) => defaultButton.Focus();
        }
    }

    private sealed class DialogHeader : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Width < 1 || Height < 1)
                return;
            using var gradient = new LinearGradientBrush(ClientRectangle, Color.FromArgb(169, 221, 253),
                Color.FromArgb(223, 245, 255), LinearGradientMode.Horizontal);
            e.Graphics.FillRectangle(gradient, ClientRectangle);
            using var edge = new Pen(Color.FromArgb(159, 205, 237));
            e.Graphics.DrawLine(edge, 0, Height - 1, Width, Height - 1);
        }
    }
}
