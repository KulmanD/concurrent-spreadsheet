public class SharableSpreadSheet
{
    private string[,] _data;
    private Mutex[,] _cellLocks;
    private readonly ReaderWriterLockSlim _structureLock = new();
    private readonly Semaphore? _searchLimiter;
    private int _rows;
    private int _cols;

    public SharableSpreadSheet(int nRows, int nCols, int nUsers = -1)
    {
        if (nRows <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nRows), "Row count must be positive.");
        }

        if (nCols <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nCols), "Column count must be positive.");
        }

        if (nUsers == 0 || nUsers < -1)
        {
            throw new ArgumentOutOfRangeException(nameof(nUsers), "User limit must be positive, or -1 for no limit.");
        }

        _rows = nRows;
        _cols = nCols;
        _data = CreateEmptyData(nRows, nCols);
        _cellLocks = CreateCellLocks(nRows, nCols);

        if (nUsers > 0)
        {
            _searchLimiter = new Semaphore(nUsers, nUsers);
        }
    }

    public string getCell(int row, int col)
    {
        _structureLock.EnterReadLock();
        try
        {
            ValidateIndices(row, col);
            LockCell(row, col);
            try
            {
                return Volatile.Read(ref _data[row, col]);
            }
            finally
            {
                UnlockCell(row, col);
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public void setCell(int row, int col, string str)
    {
        ArgumentNullException.ThrowIfNull(str);

        _structureLock.EnterReadLock();
        try
        {
            ValidateIndices(row, col);
            LockCell(row, col);
            try
            {
                Volatile.Write(ref _data[row, col], str);
            }
            finally
            {
                UnlockCell(row, col);
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public Tuple<int, int>? searchString(string str)
    {
        ArgumentNullException.ThrowIfNull(str);

        _structureLock.EnterReadLock();
        try
        {
            AcquireSearchPermit();
            try
            {
                Tuple<int, int>? result = null;
                int localRows = _rows;
                int localCols = _cols;

                Parallel.For(0, localRows, (row, state) =>
                {
                    for (int col = 0; col < localCols; col++)
                    {
                        if (state.ShouldExitCurrentIteration)
                        {
                            return;
                        }

                        Thread.Yield();
                        LockCell(row, col);
                        try
                        {
                            string cellValue = Volatile.Read(ref _data[row, col]);
                            if (string.Equals(cellValue, str, StringComparison.CurrentCultureIgnoreCase))
                            {
                                Tuple<int, int> found = Tuple.Create(row, col);
                                if (Interlocked.CompareExchange(ref result, found, null) is null)
                                {
                                    state.Stop();
                                }

                                return;
                            }
                        }
                        finally
                        {
                            UnlockCell(row, col);
                        }
                    }
                });

                return result;
            }
            finally
            {
                ReleaseSearchPermit();
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public int searchInRow(int row, string str)
    {
        ArgumentNullException.ThrowIfNull(str);

        _structureLock.EnterReadLock();
        try
        {
            ValidateRow(row);
            AcquireSearchPermit();
            try
            {
                for (int col = 0; col < _cols; col++)
                {
                    Thread.Yield();
                    LockCell(row, col);
                    try
                    {
                        if (Volatile.Read(ref _data[row, col]) == str)
                        {
                            return col;
                        }
                    }
                    finally
                    {
                        UnlockCell(row, col);
                    }
                }

                return -1;
            }
            finally
            {
                ReleaseSearchPermit();
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public int searchInCol(int col, string str)
    {
        ArgumentNullException.ThrowIfNull(str);

        _structureLock.EnterReadLock();
        try
        {
            ValidateCol(col);
            AcquireSearchPermit();
            try
            {
                for (int row = 0; row < _rows; row++)
                {
                    Thread.Yield();
                    LockCell(row, col);
                    try
                    {
                        if (Volatile.Read(ref _data[row, col]) == str)
                        {
                            return row;
                        }
                    }
                    finally
                    {
                        UnlockCell(row, col);
                    }
                }

                return -1;
            }
            finally
            {
                ReleaseSearchPermit();
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public Tuple<int, int>? searchInRange(int col1, int col2, int row1, int row2, string str)
    {
        ArgumentNullException.ThrowIfNull(str);

        _structureLock.EnterReadLock();
        try
        {
            ValidateRange(col1, col2, row1, row2);
            AcquireSearchPermit();
            try
            {
                var cells = new List<Tuple<int, int>>();
                for (int row = row1; row <= row2; row++)
                {
                    for (int col = col1; col <= col2; col++)
                    {
                        cells.Add(Tuple.Create(row, col));
                    }
                }

                LockCellsInOrder(cells);
                try
                {
                    foreach (Tuple<int, int> cell in cells)
                    {
                        if (Volatile.Read(ref _data[cell.Item1, cell.Item2]) == str)
                        {
                            return Tuple.Create(cell.Item1, cell.Item2);
                        }
                    }

                    return null;
                }
                finally
                {
                    UnlockCellsInOrder(cells);
                }
            }
            finally
            {
                ReleaseSearchPermit();
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public void exchangeRows(int row1, int row2)
    {
        _structureLock.EnterWriteLock();
        try
        {
            ValidateRow(row1);
            ValidateRow(row2);
            if (row1 == row2)
            {
                return;
            }

            if (row1 > row2)
            {
                (row1, row2) = (row2, row1);
            }

            LockRow(row1);
            try
            {
                LockRow(row2);
                try
                {
                    for (int col = 0; col < _cols; col++)
                    {
                        (_data[row1, col], _data[row2, col]) = (_data[row2, col], _data[row1, col]);
                    }
                }
                finally
                {
                    UnlockRow(row2);
                }
            }
            finally
            {
                UnlockRow(row1);
            }
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    public void exchangeCols(int col1, int col2)
    {
        _structureLock.EnterWriteLock();
        try
        {
            ValidateCol(col1);
            ValidateCol(col2);
            if (col1 == col2)
            {
                return;
            }

            if (col1 > col2)
            {
                (col1, col2) = (col2, col1);
            }

            LockCol(col1);
            try
            {
                LockCol(col2);
                try
                {
                    for (int row = 0; row < _rows; row++)
                    {
                        (_data[row, col1], _data[row, col2]) = (_data[row, col2], _data[row, col1]);
                    }
                }
                finally
                {
                    UnlockCol(col2);
                }
            }
            finally
            {
                UnlockCol(col1);
            }
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    public void addRow(int row1)
    {
        _structureLock.EnterWriteLock();
        try
        {
            ValidateRow(row1);
            string[,] newData = CreateEmptyData(_rows + 1, _cols);
            Mutex[,] newLocks = CreateCellLocks(_rows + 1, _cols);

            for (int row = 0; row < _rows + 1; row++)
            {
                if (row == row1 + 1)
                {
                    continue;
                }

                int sourceRow = row <= row1 ? row : row - 1;
                for (int col = 0; col < _cols; col++)
                {
                    newData[row, col] = _data[sourceRow, col];
                }
            }

            Mutex[,] oldLocks = _cellLocks;
            _data = newData;
            _cellLocks = newLocks;
            _rows++;
            DisposeCellLocks(oldLocks);
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    public void addCol(int col1)
    {
        _structureLock.EnterWriteLock();
        try
        {
            ValidateCol(col1);
            string[,] newData = CreateEmptyData(_rows, _cols + 1);
            Mutex[,] newLocks = CreateCellLocks(_rows, _cols + 1);

            for (int col = 0; col < _cols + 1; col++)
            {
                if (col == col1 + 1)
                {
                    continue;
                }

                int sourceCol = col <= col1 ? col : col - 1;
                for (int row = 0; row < _rows; row++)
                {
                    newData[row, col] = _data[row, sourceCol];
                }
            }

            Mutex[,] oldLocks = _cellLocks;
            _data = newData;
            _cellLocks = newLocks;
            _cols++;
            DisposeCellLocks(oldLocks);
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    public Tuple<int, int>[] findAll(string str, bool caseSensitive)
    {
        ArgumentNullException.ThrowIfNull(str);

        _structureLock.EnterReadLock();
        try
        {
            AcquireSearchPermit();
            try
            {
                var matches = new List<Tuple<int, int>>();
                for (int row = 0; row < _rows; row++)
                {
                    for (int col = 0; col < _cols; col++)
                    {
                        LockCell(row, col);
                        try
                        {
                            string cell = Volatile.Read(ref _data[row, col]);
                            bool match = caseSensitive
                                ? cell == str
                                : string.Equals(cell, str, StringComparison.OrdinalIgnoreCase);

                            if (match)
                            {
                                matches.Add(Tuple.Create(row, col));
                            }
                        }
                        finally
                        {
                            UnlockCell(row, col);
                        }
                    }
                }

                return matches.ToArray();
            }
            finally
            {
                ReleaseSearchPermit();
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public void setAll(string oldStr, string newStr, bool caseSensitive)
    {
        ArgumentNullException.ThrowIfNull(oldStr);
        ArgumentNullException.ThrowIfNull(newStr);

        _structureLock.EnterWriteLock();
        try
        {
            for (int row = 0; row < _rows; row++)
            {
                for (int col = 0; col < _cols; col++)
                {
                    LockCell(row, col);
                    try
                    {
                        string cell = Volatile.Read(ref _data[row, col]);
                        bool match = caseSensitive
                            ? cell == oldStr
                            : string.Equals(cell, oldStr, StringComparison.OrdinalIgnoreCase);

                        if (match)
                        {
                            Volatile.Write(ref _data[row, col], newStr);
                        }
                    }
                    finally
                    {
                        UnlockCell(row, col);
                    }
                }
            }
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    public Tuple<int, int> getSize()
    {
        _structureLock.EnterReadLock();
        try
        {
            return Tuple.Create(_rows, _cols);
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public void save(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        _structureLock.EnterWriteLock();
        try
        {
            using var writer = new StreamWriter(fileName);
            for (int row = 0; row < _rows; row++)
            {
                var line = new string[_cols];
                for (int col = 0; col < _cols; col++)
                {
                    line[col] = _data[row, col];
                }

                writer.WriteLine(string.Join(',', line));
            }
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    public void load(string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        string[] lines = File.ReadAllLines(fileName);
        if (lines.Length == 0)
        {
            throw new InvalidDataException("The spreadsheet file is empty.");
        }

        string[][] rows = lines.Select(line => line.Split(',')).ToArray();
        int newCols = rows[0].Length;
        if (rows.Any(row => row.Length != newCols))
        {
            throw new InvalidDataException("Every CSV row must contain the same number of cells.");
        }

        string[,] newData = CreateEmptyData(rows.Length, newCols);
        Mutex[,] newLocks = CreateCellLocks(rows.Length, newCols);
        for (int row = 0; row < rows.Length; row++)
        {
            for (int col = 0; col < newCols; col++)
            {
                newData[row, col] = rows[row][col];
            }
        }

        _structureLock.EnterWriteLock();
        try
        {
            Mutex[,] oldLocks = _cellLocks;
            _data = newData;
            _cellLocks = newLocks;
            _rows = rows.Length;
            _cols = newCols;
            DisposeCellLocks(oldLocks);
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    internal void UnlockCell(int row, int col)
    {
        _cellLocks[row, col].ReleaseMutex();
    }

    internal bool TryLockCell(int row, int col, int timeoutMs = 1000)
    {
        if (timeoutMs < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "Timeout must be non-negative.");
        }

        ValidateIndices(row, col);
        return _cellLocks[row, col].WaitOne(timeoutMs);
    }

    private static string[,] CreateEmptyData(int rows, int cols)
    {
        var data = new string[rows, cols];
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                data[row, col] = string.Empty;
            }
        }

        return data;
    }

    private static Mutex[,] CreateCellLocks(int rows, int cols)
    {
        var locks = new Mutex[rows, cols];
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                locks[row, col] = new Mutex();
            }
        }

        return locks;
    }

    private static void DisposeCellLocks(Mutex[,] locks)
    {
        foreach (Mutex cellLock in locks)
        {
            cellLock.Dispose();
        }
    }

    private void ValidateIndices(int row, int col)
    {
        ValidateRow(row);
        ValidateCol(col);
    }

    private void ValidateRow(int row)
    {
        if (row < 0 || row >= _rows)
        {
            throw new ArgumentOutOfRangeException(nameof(row), row, $"Row must be between 0 and {_rows - 1}.");
        }
    }

    private void ValidateCol(int col)
    {
        if (col < 0 || col >= _cols)
        {
            throw new ArgumentOutOfRangeException(nameof(col), col, $"Column must be between 0 and {_cols - 1}.");
        }
    }

    private void ValidateRange(int col1, int col2, int row1, int row2)
    {
        ValidateCol(col1);
        ValidateCol(col2);
        ValidateRow(row1);
        ValidateRow(row2);

        if (col1 > col2)
        {
            throw new ArgumentException("The first column must not be greater than the second column.", nameof(col1));
        }

        if (row1 > row2)
        {
            throw new ArgumentException("The first row must not be greater than the second row.", nameof(row1));
        }
    }

    private void AcquireSearchPermit()
    {
        _searchLimiter?.WaitOne();
    }

    private void ReleaseSearchPermit()
    {
        _searchLimiter?.Release();
    }

    private void LockCell(int row, int col)
    {
        ValidateIndices(row, col);
        if (!_cellLocks[row, col].WaitOne(1000))
        {
            throw new TimeoutException($"Lock on cell [{row},{col}] timed out.");
        }
    }

    private void LockRow(int row)
    {
        ValidateRow(row);
        var cells = new List<Tuple<int, int>>();
        for (int col = 0; col < _cols; col++)
        {
            cells.Add(Tuple.Create(row, col));
        }

        LockCellsInOrder(cells);
    }

    private void UnlockRow(int row)
    {
        var cells = new List<Tuple<int, int>>();
        for (int col = 0; col < _cols; col++)
        {
            cells.Add(Tuple.Create(row, col));
        }

        UnlockCellsInOrder(cells);
    }

    private void LockCol(int col)
    {
        ValidateCol(col);
        var cells = new List<Tuple<int, int>>();
        for (int row = 0; row < _rows; row++)
        {
            cells.Add(Tuple.Create(row, col));
        }

        LockCellsInOrder(cells);
    }

    private void UnlockCol(int col)
    {
        var cells = new List<Tuple<int, int>>();
        for (int row = 0; row < _rows; row++)
        {
            cells.Add(Tuple.Create(row, col));
        }

        UnlockCellsInOrder(cells);
    }

    private void LockCellsInOrder(IEnumerable<Tuple<int, int>> cells)
    {
        Tuple<int, int>[] orderedCells = cells.OrderBy(cell => cell.Item1).ThenBy(cell => cell.Item2).ToArray();
        var acquiredCells = new List<Tuple<int, int>>(orderedCells.Length);

        try
        {
            foreach (Tuple<int, int> cell in orderedCells)
            {
                LockCell(cell.Item1, cell.Item2);
                acquiredCells.Add(cell);
            }
        }
        catch
        {
            for (int index = acquiredCells.Count - 1; index >= 0; index--)
            {
                Tuple<int, int> cell = acquiredCells[index];
                UnlockCell(cell.Item1, cell.Item2);
            }

            throw;
        }
    }

    private void UnlockCellsInOrder(IEnumerable<Tuple<int, int>> cells)
    {
        foreach (Tuple<int, int> cell in cells.OrderByDescending(cell => cell.Item1).ThenByDescending(cell => cell.Item2))
        {
            UnlockCell(cell.Item1, cell.Item2);
        }
    }
}
