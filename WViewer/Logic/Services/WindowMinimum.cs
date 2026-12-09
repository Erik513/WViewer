using System;
using System.Drawing;

namespace WViewer.Logic.Services
{
    /// <summary>How small the working area of a window may get: a view needs some room, one view needs less than many.</summary>
    internal static class WindowMinimum
    {
        internal static readonly Size Cell = new Size(220, 125);
        internal static readonly Size Least = new Size(360, 200);

        /// <param name="horizontalGap">Space around a view, left and right together.</param>
        /// <param name="verticalGap">Space around a view, above and below together.</param>
        internal static Size For(int rows, int columns, int horizontalGap, int verticalGap, int outerMargin)
        {
            rows = Math.Max(1, rows);
            columns = Math.Max(1, columns);
            return new Size(
                Math.Max(Least.Width, columns * (Cell.Width + horizontalGap) + 2 * outerMargin),
                Math.Max(Least.Height, rows * (Cell.Height + verticalGap) + 2 * outerMargin));
        }
    }
}
