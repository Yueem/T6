using System.Drawing.Drawing2D;

namespace T6Launcher;

internal sealed partial class LauncherForm
{
    private const char PasswordMask = '●';

    private void BuildPasswordField()
    {
        var toggle = new PasswordVisibilityButton();
        var field = new PathField(loginPassword, toggle);
        var capsWarning = LabelWith(T("↑ Caps Lock 已開啟"), ContentAlignment.MiddleRight);
        capsWarning.ForeColor = Color.FromArgb(114, 63, 0);
        capsWarning.Visible = false;
        Place(mainPanel, capsWarning, 276, 240, 146, 16, 8.5f, FontStyle.Bold);
        Place(mainPanel, field, 228, 257, 194, 28, 10);

        var hint = new ToolTip();
        toggle.Disposed += (_, _) => hint.Dispose();

        void ShowPassword(bool revealed)
        {
            loginPassword.PasswordChar = revealed ? '\0' : PasswordMask;
            toggle.SetRevealed(revealed);
            hint.SetToolTip(toggle, toggle.AccessibleName);
        }

        void UpdateCapsWarning() =>
            capsWarning.Visible = field.ContainsFocus && Control.IsKeyLocked(Keys.CapsLock);

        ShowPassword(false);
        toggle.Click += (_, _) => ShowPassword(loginPassword.PasswordChar != '\0');
        toggle.MouseClick += (_, _) => loginPassword.Focus();
        loginPassword.TextChanged += (_, _) =>
        {
            if (loginPassword.TextLength == 0 && loginPassword.PasswordChar == '\0')
                ShowPassword(false);
        };

        loginPassword.GotFocus += (_, _) => UpdateCapsWarning();
        toggle.GotFocus += (_, _) => UpdateCapsWarning();
        field.Leave += (_, _) => capsWarning.Hide();
        loginPassword.KeyUp += (_, _) => UpdateCapsWarning();
        toggle.KeyUp += (_, _) => UpdateCapsWarning();
        Activated += (_, _) => UpdateCapsWarning();
        Deactivate += (_, _) =>
        {
            capsWarning.Hide();
            ShowPassword(false);
        };
        field.VisibleChanged += (_, _) =>
        {
            if (!field.Visible && !Disposing)
            {
                capsWarning.Hide();
                ShowPassword(false);
            }
        };
    }

    private sealed class PasswordVisibilityButton : Button
    {
        private bool revealed;
        private bool hovered;

        internal PasswordVisibilityButton()
        {
            FlatStyle = FlatStyle.Flat;
            BackColor = Ice;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        internal void SetRevealed(bool value)
        {
            revealed = value;
            AccessibleName = revealed ? T("隱藏密碼") : T("顯示密碼");
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = false;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 3 || Height < 3)
                return;

            var graphics = e.Graphics;
            graphics.Clear(Ice);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var area = Rectangle.Inflate(ClientRectangle, -1, -1);
            using var shape = RoundedOutline(area, Height);
            using var fill = new LinearGradientBrush(ClientRectangle, Color.FromArgb(249, 254, 255),
                revealed || hovered ? Color.FromArgb(181, 225, 250) : Color.FromArgb(215, 239, 253),
                LinearGradientMode.Vertical);
            using var edge = new Pen(Focused && ShowFocusCues ? Cyan : Color.FromArgb(132, 188, 221),
                Focused && ShowFocusCues ? 1.7f : 1f);
            graphics.FillPath(fill, shape);
            graphics.DrawPath(edge, shape);

            var state = graphics.Save();
            graphics.TranslateTransform(Width / 2f, Height / 2f);
            float scale = Height / 21f;
            graphics.ScaleTransform(scale, scale);
            using var stroke = new Pen(Cyan, 1.45f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            using var eye = new GraphicsPath();
            eye.AddBezier(-8, 0, -3.5f, -6, 3.5f, -6, 8, 0);
            eye.AddBezier(8, 0, 3.5f, 6, -3.5f, 6, -8, 0);
            eye.CloseFigure();
            graphics.DrawPath(stroke, eye);
            graphics.DrawEllipse(stroke, -2, -2, 4, 4);
            if (revealed)
            {
                using var gap = new Pen(Color.FromArgb(218, 240, 253), 3.3f);
                graphics.DrawLine(gap, -6, 6, 6, -6);
                graphics.DrawLine(stroke, -6, 6, 6, -6);
            }
            graphics.Restore(state);
        }
    }
}
