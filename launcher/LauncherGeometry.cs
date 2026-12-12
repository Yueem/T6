namespace T6Launcher;

internal static class LauncherGeometry
{
    internal const int CanvasWidth = 1120;
    internal const int CanvasHeight = 700;
    internal static readonly Rectangle Dashboard = new(615, 286, 442, 370);

    internal static Rectangle Fit(Size available)
    {
        double scale = Math.Min((double)available.Width / CanvasWidth, (double)available.Height / CanvasHeight);
        var size = new Size((int)Math.Round(CanvasWidth * scale), (int)Math.Round(CanvasHeight * scale));
        return new Rectangle((available.Width - size.Width) / 2, (available.Height - size.Height) / 2,
            size.Width, size.Height);
    }

    internal static Rectangle ScaleBounds(Rectangle bounds, double scale)
    {
        int left = (int)Math.Round(bounds.Left * scale);
        int top = (int)Math.Round(bounds.Top * scale);
        return Rectangle.FromLTRB(left, top, (int)Math.Round(bounds.Right * scale), (int)Math.Round(bounds.Bottom * scale));
    }

    internal static Rectangle ConstrainResize(Rectangle proposed, Size frame, int edge)
    {
        int width = Math.Max(1, proposed.Width - frame.Width);
        int height = Math.Max(1, proposed.Height - frame.Height);
        if (edge is 3 or 6)
            width = (int)Math.Round(height * (double)CanvasWidth / CanvasHeight);
        else if (edge is 1 or 2)
            height = (int)Math.Round(width * (double)CanvasHeight / CanvasWidth);
        else
        {
            // Use whichever dimension needs the smaller correction while dragging a corner.
            int heightFromWidth = (int)Math.Round(width * (double)CanvasHeight / CanvasWidth);
            int widthFromHeight = (int)Math.Round(height * (double)CanvasWidth / CanvasHeight);
            if (Math.Abs(height - heightFromWidth) <= Math.Abs(width - widthFromHeight))
                height = heightFromWidth;
            else
                width = widthFromHeight;
        }

        width += frame.Width;
        height += frame.Height;
        int left = edge is 1 or 4 or 7 ? proposed.Right - width : proposed.Left;
        int top = edge is 3 or 4 or 5 ? proposed.Bottom - height : proposed.Top;
        if (edge is 1 or 2)
            top = proposed.Top + (proposed.Height - height) / 2;
        else if (edge is 3 or 6)
            left = proposed.Left + (proposed.Width - width) / 2;
        return new Rectangle(left, top, width, height);
    }
}
