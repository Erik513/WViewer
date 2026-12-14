namespace WViewer.Logic.Models
{
    public sealed class StreamLayoutOption
    {
        public StreamLayoutOption(string displayName, int rows, int columns)
        {
            DisplayName = displayName;
            Rows = rows;
            Columns = columns;
        }

        /// <summary>The key kept in presets: rows x columns (the older way of naming, kept so that stored presets stay valid).</summary>
        public string DisplayName { get; }

        /// <summary>What the user reads: columns x rows, as x and y axis ("2x1" is two views side by side).</summary>
        public string Label => Columns + "x" + Rows;
        public int Rows { get; }
        public int Columns { get; }
        public int CellCount => Rows * Columns;
    }
}
