namespace AgvSimulator.Core.Models;

/// <summary>
/// 2D depo ızgarasını, ağırlıklı koridor bölgelerini, rafları ve robot başlangıç/teslimat noktalarını yönetir.
/// </summary>
public sealed class WarehouseGrid
{
    public const long MaxCells = 10_000_000;

    public int Rows { get; }
    public int Cols { get; }
    public CellType[,] Cells { get; }
    public GridCoordinate Start { get; private set; }
    public GridCoordinate Goal { get; private set; }
    public int Version { get; private set; }

    public WarehouseGrid(int rows, int cols)
    {
        if (rows < 3 || cols < 3 || (long)rows * cols > MaxCells)
        {
            throw new ArgumentOutOfRangeException(nameof(rows), $"Izgara en az 3x3 ve en fazla {MaxCells:N0} hücre olmalıdır.");
        }

        Rows = rows;
        Cols = cols;
        Cells = new CellType[rows, cols];
        Start = new GridCoordinate(1, 1);
        Goal = new GridCoordinate(rows - 2, cols - 2);
        Cells[Start.Row, Start.Col] = CellType.ChargingStation;
        Cells[Goal.Row, Goal.Col] = CellType.DropOffZone;
        Version = 1;
    }

    public bool InBounds(GridCoordinate coord) =>
        coord.Row >= 0 && coord.Row < Rows && coord.Col >= 0 && coord.Col < Cols;

    public void SetCell(int row, int col, CellType type)
    {
        var coord = new GridCoordinate(row, col);
        if (!InBounds(coord) || coord == Start || coord == Goal || Cells[row, col] == type)
        {
            return;
        }

        Cells[row, col] = type;
        Version++;
    }

    /// <summary>
    /// Hücrenin geçiş maliyetini döndürür (Empty/Shelf/Station = 1, SlowZone2x = 2, CongestedZone4x = 4).
    /// </summary>
    public int GetTraversalCost(GridCoordinate coord)
    {
        if (!InBounds(coord))
        {
            return int.MaxValue;
        }

        return GetTraversalCostRaw(Cells[coord.Row, coord.Col]);
    }

    internal static int GetTraversalCostRaw(CellType cell) => cell switch
    {
        CellType.Empty => 1,
        CellType.ChargingStation => 1,
        CellType.DropOffZone => 1,
        CellType.Shelf => 1,
        CellType.SlowZone2x => 2,
        CellType.CongestedZone4x => 4,
        _ => int.MaxValue
    };

    /// <summary>
    /// Hücrenin yürünebilir olup olmadığını kontrol eder.
    /// Raflar ara geçiş düğümü olarak kapalıdır; yalnızca başlangıç veya hedef rafsa robot yanaşabilir.
    /// </summary>
    public bool IsWalkable(GridCoordinate coord, GridCoordinate start, GridCoordinate goal)
    {
        if (!InBounds(coord))
        {
            return false;
        }

        CellType type = Cells[coord.Row, coord.Col];
        if (type == CellType.Obstacle)
        {
            return false;
        }

        if (type == CellType.Shelf)
        {
            return coord == start || coord == goal;
        }

        return true;
    }

    public bool HasAnyShelf()
    {
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Cols; c++)
            {
                if (Cells[r, c] == CellType.Shelf)
                {
                    return true;
                }
            }
        }
        return false;
    }

    public List<GridCoordinate> GetShelfCoordinates()
    {
        var shelves = new List<GridCoordinate>();
        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Cols; c++)
            {
                if (Cells[r, c] == CellType.Shelf)
                {
                    shelves.Add(new GridCoordinate(r, c));
                }
            }
        }
        return shelves;
    }

    public WarehouseGrid Clone()
    {
        var copy = new WarehouseGrid(Rows, Cols)
        {
            Start = Start,
            Goal = Goal,
            Version = Version
        };
        Array.Copy(Cells, copy.Cells, Cells.Length);
        return copy;
    }

    public void SetEndpoints(GridCoordinate start, GridCoordinate goal)
    {
        if (!InBounds(start) || !InBounds(goal) || start == goal)
        {
            return;
        }

        if (InBounds(Start) && Cells[Start.Row, Start.Col] == CellType.ChargingStation)
        {
            Cells[Start.Row, Start.Col] = CellType.Empty;
        }
        if (InBounds(Goal) && Cells[Goal.Row, Goal.Col] == CellType.DropOffZone)
        {
            Cells[Goal.Row, Goal.Col] = CellType.Empty;
        }

        Start = start;
        Goal = goal;
        Cells[start.Row, start.Col] = CellType.ChargingStation;
        Cells[goal.Row, goal.Col] = CellType.DropOffZone;
        Version++;
    }

    /// <summary>
    /// Standart e-ticaret deposu: Paralel raf blokları, ana koridorlar ve kısmi yoğun bölgeler.
    /// </summary>
    public static WarehouseGrid CreateStandardEcommerceMap(int rows = 26, int cols = 40)
    {
        if (rows < 24 || cols < 32)
        {
            throw new ArgumentOutOfRangeException(nameof(rows), "Standart şablon en az 24x32 boyutunda olmalıdır.");
        }
        var grid = new WarehouseGrid(rows, cols);
        AddOuterWalls(grid);

        for (int r = 3; r <= rows - 4; r++)
        {
            if (r == 8 || r == 13 || r == 18)
            {
                continue;
            }

            for (int c = 4; c <= cols - 5; c++)
            {
                if (c % 5 == 0 || c % 5 == 1)
                {
                    continue;
                }

                if (c % 5 == 2 || c % 5 == 3)
                {
                    grid.Cells[r, c] = CellType.Shelf;
                }
            }
        }

        for (int r = 4; r <= 7; r++)
        {
            grid.Cells[r, 15] = CellType.Obstacle;
        }
        for (int r = 14; r <= 20; r++)
        {
            grid.Cells[r, 25] = CellType.Obstacle;
        }

        for (int c = 10; c <= 20; c++)
        {
            if (grid.Cells[8, c] == CellType.Empty) grid.Cells[8, c] = CellType.SlowZone2x;
        }
        for (int c = 18; c <= 28; c++)
        {
            if (grid.Cells[13, c] == CellType.Empty) grid.Cells[13, c] = CellType.CongestedZone4x;
        }
        for (int r = 9; r <= 17; r++)
        {
            if (grid.Cells[r, 20] == CellType.Empty) grid.Cells[r, 20] = CellType.SlowZone2x;
        }

        grid.SetEndpoints(new GridCoordinate(2, 2), new GridCoordinate(rows - 3, cols - 3));
        return grid;
    }

    /// <summary>
    /// Yoğun koridorlu depo: Kısa görünen orta hat 4x maliyetlidir; algoritmalar etrafından ucuz koridoru seçer.
    /// </summary>
    public static WarehouseGrid CreateCongestedCorridorsMap(int rows = 26, int cols = 40)
    {
        if (rows < 24 || cols < 32)
        {
            throw new ArgumentOutOfRangeException(nameof(rows), "Yoğun koridor şablonu en az 24x32 boyutunda olmalıdır.");
        }
        var grid = new WarehouseGrid(rows, cols);
        AddOuterWalls(grid);

        for (int r = 4; r <= rows - 5; r++)
        {
            for (int c = 6; c <= cols - 7; c++)
            {
                if (r >= 10 && r <= 15 && c >= 12 && c <= 27)
                {
                    grid.Cells[r, c] = CellType.CongestedZone4x;
                }
                else if (r >= 7 && r <= 18 && c >= 9 && c <= 30 && (r == 8 || r == 17))
                {
                    grid.Cells[r, c] = CellType.SlowZone2x;
                }
            }
        }

        for (int c = 5; c <= cols - 6; c += 3)
        {
            grid.Cells[3, c] = CellType.Shelf;
            grid.Cells[4, c] = CellType.Shelf;
            grid.Cells[rows - 4, c] = CellType.Shelf;
            grid.Cells[rows - 5, c] = CellType.Shelf;
        }

        for (int r = 6; r <= 19; r++)
        {
            if (r != 12 && r != 13)
            {
                grid.Cells[r, 14] = CellType.Obstacle;
                grid.Cells[r, 25] = CellType.Obstacle;
            }
        }

        grid.SetEndpoints(new GridCoordinate(12, 2), new GridCoordinate(12, cols - 3));
        return grid;
    }

    /// <summary>
    /// Labirent / yüksek engel yoğunluklu stres haritası.
    /// </summary>
    public static WarehouseGrid CreateMazeStressMap(int rows = 26, int cols = 40)
    {
        if (rows < 12 || cols < 16)
        {
            throw new ArgumentOutOfRangeException(nameof(rows), "Labirent şablonu en az 12x16 boyutunda olmalıdır.");
        }
        var grid = new WarehouseGrid(rows, cols);
        AddOuterWalls(grid);

        for (int c = 5; c <= cols - 6; c += 4)
        {
            bool openTop = (c / 4) % 2 == 0;
            for (int r = 2; r <= rows - 3; r++)
            {
                if (openTop && r <= 4) continue;
                if (!openTop && r >= rows - 5) continue;

                grid.Cells[r, c] = (r % 3 == 0) ? CellType.Shelf : CellType.Obstacle;
            }
        }

        for (int c = 3; c < cols - 3; c++)
        {
            if (grid.Cells[2, c] == CellType.Empty && c % 3 == 0)
            {
                grid.Cells[2, c] = CellType.SlowZone2x;
            }
        }

        grid.SetEndpoints(new GridCoordinate(rows - 3, 2), new GridCoordinate(3, cols - 3));
        return grid;
    }

    /// <summary>
    /// Benchmark ve simülatör için rastgele ağırlıklı depo ızgarası üretir;
    /// Start ve Goal arasında her zaman en az bir geçilebilir koridor bağlantısı açar ve
    /// kapalı kalan rafları koridora dönüştürerek erişilebilir raflar bırakır.
    /// </summary>
    public static WarehouseGrid CreateRandomBenchmarkMap(int rows, int cols, int seed)
    {
        var grid = new WarehouseGrid(rows, cols);
        var rng = new Random(seed);

        var start = new GridCoordinate(0, 0);
        var goal = new GridCoordinate(rows - 1, cols - 1);

        if (rows >= 6 && cols >= 6)
        {
            AddOuterWalls(grid);
            start = new GridCoordinate(1, 1);
            goal = new GridCoordinate(rows - 2, cols - 2);
        }

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                if (grid.Cells[r, c] == CellType.Obstacle)
                {
                    continue;
                }

                double roll = rng.NextDouble();
                if (roll < 0.16) grid.Cells[r, c] = CellType.Obstacle;
                else if (roll < 0.25) grid.Cells[r, c] = CellType.Shelf;
                else if (roll < 0.37) grid.Cells[r, c] = CellType.SlowZone2x;
                else if (roll < 0.43) grid.Cells[r, c] = CellType.CongestedZone4x;
                else grid.Cells[r, c] = CellType.Empty;
            }
        }

        // Start -> Goal arasında kesintisiz ana koridor kaz
        int cr = start.Row;
        int cc = start.Col;
        grid.Cells[cr, cc] = CellType.Empty;
        while (cr != goal.Row || cc != goal.Col)
        {
            bool moveRow;
            if (cr == goal.Row) moveRow = false;
            else if (cc == goal.Col) moveRow = true;
            else moveRow = rng.Next(2) == 0;

            if (moveRow) cr += cr < goal.Row ? 1 : -1;
            else cc += cc < goal.Col ? 1 : -1;

            if (grid.Cells[cr, cc] == CellType.Obstacle || grid.Cells[cr, cc] == CellType.Shelf)
            {
                grid.Cells[cr, cc] = rng.NextDouble() < 0.2 ? CellType.SlowZone2x : CellType.Empty;
            }
        }

        // Start'tan BFS ile ulaşılabilen koridorları bul ve kapalı kalan rafları engellere dönüştür (sadece erişilebilir raflar kalsın)
        if (rows <= 60 && cols <= 60)
        {
            PruneUnreachableShelves(grid, start);
        }

        if (!grid.HasAnyShelf() && rows >= 4 && cols >= 4)
        {
            grid.Cells[start.Row, Math.Min(cols - 2, start.Col + 1)] = CellType.Empty;
            grid.Cells[Math.Min(rows - 2, start.Row + 1), start.Col] = CellType.Shelf;
        }

        grid.SetEndpoints(start, goal);
        return grid;
    }

    private static void PruneUnreachableShelves(WarehouseGrid grid, GridCoordinate start)
    {
        int rows = grid.Rows;
        int cols = grid.Cols;
        bool[] reachable = new bool[rows * cols];
        var queue = new Queue<GridCoordinate>();
        reachable[start.Row * cols + start.Col] = true;
        queue.Enqueue(start);

        ReadOnlySpan<int> dr = [-1, 1, 0, 0];
        ReadOnlySpan<int> dc = [0, 0, -1, 1];

        while (queue.Count > 0)
        {
            GridCoordinate curr = queue.Dequeue();
            for (int d = 0; d < 4; d++)
            {
                int nr = curr.Row + dr[d];
                int nc = curr.Col + dc[d];
                if (nr < 0 || nr >= rows || nc < 0 || nc >= cols) continue;

                int nIdx = nr * cols + nc;
                if (reachable[nIdx]) continue;

                CellType cell = grid.Cells[nr, nc];
                if (cell != CellType.Obstacle && cell != CellType.Shelf)
                {
                    reachable[nIdx] = true;
                    queue.Enqueue(new GridCoordinate(nr, nc));
                }
            }
        }

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                if (grid.Cells[r, c] != CellType.Shelf) continue;

                bool touchesCorridor = false;
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + dr[d];
                    int nc = c + dc[d];
                    if (nr >= 0 && nr < rows && nc >= 0 && nc < cols && reachable[nr * cols + nc])
                    {
                        touchesCorridor = true;
                        break;
                    }
                }

                if (!touchesCorridor)
                {
                    grid.Cells[r, c] = CellType.Obstacle;
                }
            }
        }
    }

    private static void AddOuterWalls(WarehouseGrid grid)
    {
        for (int r = 0; r < grid.Rows; r++)
        {
            grid.Cells[r, 0] = CellType.Obstacle;
            grid.Cells[r, grid.Cols - 1] = CellType.Obstacle;
        }
        for (int c = 0; c < grid.Cols; c++)
        {
            grid.Cells[0, c] = CellType.Obstacle;
            grid.Cells[grid.Rows - 1, c] = CellType.Obstacle;
        }
    }
}
