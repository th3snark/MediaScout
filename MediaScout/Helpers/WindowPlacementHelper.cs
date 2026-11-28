using System;
using System.Windows;

namespace MediaScout.Helpers
{
    public static class WindowPlacementHelper
    {
        /// <summary>
        /// Shrinks a window that is bigger than the screen's work area and nudges it fully onto it, so its bottom row (the buttons) cannot
        /// run off a small or scaled display. Call from <c>Loaded</c>, once the window has been placed.
        /// </summary>
        public static void KeepOnScreen(Window window)
        {
            Rect work = SystemParameters.WorkArea;
            window.Height = Math.Min(window.Height, work.Height);
            window.Width = Math.Min(window.Width, work.Width);
            window.Top = Math.Max(work.Top, Math.Min(window.Top, work.Bottom - window.Height));
            window.Left = Math.Max(work.Left, Math.Min(window.Left, work.Right - window.Width));
        }
    }
}
