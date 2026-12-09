using System;
using System.Drawing;

internal static class Placement
{
    private const int Margin = 12;

    public static Point KeepCloseButtonVisible(Point location, Size window, Rectangle closeButton,
        Rectangle[] workingAreas)
    {
        long closeLeft = (long)location.X + closeButton.Left;
        long closeTop = (long)location.Y + closeButton.Top;
        Point nearest = location;
        double nearestDistance = double.PositiveInfinity;
        bool nearestFitsWindow = false;

        foreach (Rectangle area in workingAreas)
        {
            if (closeLeft >= area.Left && closeTop >= area.Top &&
                closeLeft + closeButton.Width <= area.Right && closeTop + closeButton.Height <= area.Bottom)
                return location;

            if (closeButton.Width > area.Width || closeButton.Height > area.Height)
                continue;

            bool fitsWindow = window.Width <= area.Width && window.Height <= area.Height;
            if (nearestFitsWindow && !fitsWindow)
                continue;

            int x = FitAxis(location.X, area.Left, area.Right, window.Width, closeButton.Left, closeButton.Right);
            int y = FitAxis(location.Y, area.Top, area.Bottom, window.Height, closeButton.Top, closeButton.Bottom);
            double dx = (double)x - location.X;
            double dy = (double)y - location.Y;
            double distance = dx * dx + dy * dy;
            if ((fitsWindow && !nearestFitsWindow) || distance < nearestDistance)
            {
                nearest = new Point(x, y);
                nearestDistance = distance;
                nearestFitsWindow = fitsWindow;
            }
        }

        return nearest;
    }

    // Null when the saved window would not show on any screen (screen removed).
    public static Point? OnScreen(Point? saved, Size window, Rectangle[] workingAreas)
    {
        if (saved.HasValue)
        {
            var bounds = new Rectangle(saved.Value, window);
            foreach (Rectangle area in workingAreas)
            {
                if (area.IntersectsWith(bounds))
                    return saved;
            }
        }

        return null;
    }

    private static int FitAxis(int location, int start, int end, int windowLength, int buttonStart, int buttonEnd)
    {
        int last = end - windowLength;
        if (last < start)
        {
            // When the window is too large, fit the close button along this axis.
            return Math.Max(start - buttonStart, Math.Min(location, end - buttonEnd));
        }

        return Math.Max(start, Math.Min(location, last));
    }

    public static Point Choose(Point? saved, Size window, Rectangle[] workingAreas, Rectangle primary)
    {
        if (saved.HasValue)
        {
            var bounds = new Rectangle(saved.Value, window);
            foreach (Rectangle workingArea in workingAreas)
            {
                if (workingArea.Contains(saved.Value) && workingArea.Contains(bounds))
                    return saved.Value;
            }
        }

        int right = primary.Right - window.Width;
        int bottom = primary.Bottom - window.Height;
        return new Point(Math.Max(primary.Left, right - Margin),
            Math.Max(primary.Top, Math.Min(primary.Top + Margin, bottom)));
    }
}
