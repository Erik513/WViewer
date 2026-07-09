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

        public string DisplayName { get; }
        public int Rows { get; }
        public int Columns { get; }
        public int CellCount => Rows * Columns;
    }
}
