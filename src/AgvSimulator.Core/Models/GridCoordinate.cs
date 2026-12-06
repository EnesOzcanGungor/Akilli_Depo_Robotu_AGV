namespace AgvSimulator.Core.Models;

/// <summary>
/// 2D depo ızgarası üzerindeki (Satır, Sütun) koordinatını temsil eder.
/// </summary>
public readonly record struct GridCoordinate(int Row, int Col)
{
    /// <summary>
    /// 4 yönlü ızgara hareketi için admissible Manhattan mesafesi.
    /// </summary>
    public int ManhattanDistance(GridCoordinate other) =>
        Math.Abs(Row - other.Row) + Math.Abs(Col - other.Col);

    public override string ToString() => $"({Row}, {Col})";
}
