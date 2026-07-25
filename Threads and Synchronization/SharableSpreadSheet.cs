

public class SharableSpreadSheet
{
    private string[,] _data;
    private Mutex[,] _cellLocks;

    private readonly ReaderWriterLockSlim _structureLock = new ReaderWriterLockSlim();

    private readonly Semaphore _searchLimiter; // semaphore to limit concurrent searches
    private int _rows;
    private int _cols;

    public SharableSpreadSheet(int nRows, int nCols, int nUsers = -1)
    {
        _rows = nRows;
        _cols = nCols;
        _data = new string[_rows, _cols];
        _cellLocks = new Mutex[_rows, _cols];

        // initialize a mutex for each cell to allow fine-grained locking
        for (int i = 0; i < _rows; i++)
        {
            for (int j = 0; j < _cols; j++)
            {
                _cellLocks[i, j] = new Mutex();
            }
        }

        // If a positive user limit is provided, limit concurrent searches to control resource usage.
        if (nUsers > 0)
        {
            _searchLimiter = new Semaphore(nUsers, nUsers);
        }
    }

    private void ValidateIndices(int row, int col)
    {
        if (row < 0 || row >= _rows || col < 0 || col >= _cols)
            throw new ArgumentOutOfRangeException($"invalid cell: [{row},{col}]");
    }

    private void ValidateRow(int row)
    {
        if (row < 0 || row >= _rows)
            throw new ArgumentOutOfRangeException($"innvalid row: {row}");
    }

    private void ValidateCol(int col)
    {
        if (col < 0 || col >= _cols)
            throw new ArgumentOutOfRangeException($"invalid col: {col}");
    }

    public string getCell(int row, int col)
    {
        _structureLock.EnterReadLock();
        try
        {
            ValidateIndices(row, col);
            _cellLocks[row, col].WaitOne();
            try
            {
                return Volatile.Read(ref _data[row, col]);
            }
            finally
            {
                _cellLocks[row, col].ReleaseMutex();
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public void setCell(int row, int col, string str)
    {
        _structureLock.EnterReadLock();
        try
        {
            ValidateIndices(row, col);
            _cellLocks[row, col].WaitOne();
            try
            {
                Volatile.Write(ref _data[row, col], str);
            }
            finally
            {
                _cellLocks[row, col].ReleaseMutex();
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }



    public Tuple<int, int> searchString(string str)
    {
        _structureLock.EnterReadLock();
        try
        {
            if (_searchLimiter != null)
            {
                _searchLimiter.WaitOne();
            }

            int localRows, localCols;
            localRows = _rows;
            localCols = _cols;

            try
            {
                Tuple<int, int> result = null;

                Parallel.For(0, localRows, (i, state) =>
                {
                    for (int j = 0; j < localCols; j++)
                    {
                        if (state.ShouldExitCurrentIteration) return;
                        Thread.Yield(); // yield to allow other threads to run and avoid starvation
                        LockCell(i, j);
                        try
                        {
                            string cellValue = Volatile.Read(ref _data[i, j]);
                            if (cellValue != null && str != null && string.Equals(cellValue, str, StringComparison.CurrentCultureIgnoreCase)) //case insensitive comparison
                            {
                                var found = Tuple.Create(i, j);
                                if (Interlocked.CompareExchange(ref result, found, null) == null)
                                {
                                    state.Stop();
                                }
                                return;
                            }
                        }
                        finally
                        {
                            UnlockCell(i, j);
                        }
                    }
                });

                return result;
            }
            finally
            {
                if (_searchLimiter != null)
                {
                    _searchLimiter.Release();
                }
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }
    public int searchInRow(int row, string str)
    {
        _structureLock.EnterReadLock();
        try
        {
            ValidateRow(row);
            if (_searchLimiter != null) {
                _searchLimiter.WaitOne(); // limit concurrent searches if limiter is set
            }
            int localCols = _cols;
            try
            {
                int result = -1;
                for (int j = 0; j < localCols; j++)
                {
                    Thread.Yield(); // yield to allow other threads to run and avoid starvation
                    LockCell(row, j); // lock each cell before checking
                    try
                    {
                        if (Volatile.Read(ref _data[row, j]) == str) // Volatile because we are reading from multiple threads , ensure visibility
                        {
                            result = j;
                            break;
                        }
                    }
                    finally
                    {
                        UnlockCell(row, j);
                    }
                }
                return result;
            }
            finally
            {
                if (_searchLimiter != null)
                {
                    _searchLimiter.Release();
                }
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public int searchInCol(int col, string str)
    {
        _structureLock.EnterReadLock();
        try
        {
            ValidateCol(col);
            if (_searchLimiter != null) {
                _searchLimiter.WaitOne(); // limit concurrent searches if limiter is set
            }
            int localRows = _rows;
            try
            {
                int result = -1;
                for (int i = 0; i < localRows; i++)
                {
                    Thread.Yield();
                    LockCell(i, col); // lock each cell before checking
                    try
                    {
                        if (Volatile.Read(ref _data[i, col]) == str)
                        {
                            result = i;
                            break;
                        }
                    }
                    finally
                    {
                        UnlockCell(i, col);
                    }
                }
                return result;
            }
            finally
            {
                if (_searchLimiter != null)
                {
                    _searchLimiter.Release();
                }
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public Tuple<int, int> searchInRange(int col1, int col2, int row1, int row2, string str)
    {
        _structureLock.EnterReadLock();
        try
        {
            if (_searchLimiter != null) {
                _searchLimiter.WaitOne(); // limit concurrent searches if limiter is set
            }

            int localRows = _rows;
            int localCols = _cols;

            try
            {
                Tuple<int, int> result = null;

                // collect all coordinates in the range into a list (clamp within valid bounds)
                var cells = new List<Tuple<int, int>>();
                for (int i = Math.Max(0, row1); i <= Math.Min(row2, localRows - 1); i++)
                    for (int j = Math.Max(0, col1); j <= Math.Min(col2, localCols - 1); j++)
                        cells.Add(Tuple.Create(i, j));

                cells.Sort(); // lock in lexicographic order to prevent deadlocks

                foreach (var cell in cells)
                {
                    LockCell(cell.Item1, cell.Item2);
                }

                try
                {
                    foreach (Tuple<int,int> cell in cells)
                    {
                        if (Volatile.Read(ref _data[cell.Item1, cell.Item2]) == str)
                        {
                            result = Tuple.Create(cell.Item1, cell.Item2);
                            break;
                        }
                    }
                }
                finally
                {
                    cells.Reverse(); // unlock in reverse order
                    foreach (var cell in cells)
                    {
                        UnlockCell(cell.Item1, cell.Item2);
                    }
                }

                return result;
            }
            finally
            {
                if (_searchLimiter != null)
                {
                    _searchLimiter.Release();
                }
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

            if (row1 > row2)
            {
                (row1, row2) = (row2, row1);
            } // enforce order

            LockRow(row1);
            LockRow(row2);

            try
            {
                for (int j = 0; j < _cols; j++)
                {
                    (_data[row1, j], _data[row2, j]) = (_data[row2, j], _data[row1, j]);
                }
            }
            finally
            {
                UnlockRow(row2);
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

            if (col1 > col2) {
                (col1, col2) = (col2, col1); // enforce order
            }

            LockCol(col1);
            LockCol(col2);

            try
            {
                for (int i = 0; i < _rows; i++)
                {
                    (_data[i, col1], _data[i, col2]) = (_data[i, col2], _data[i, col1]);
                }
            }
            finally
            {
                UnlockCol(col2);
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
            string[,] newData = new string[_rows + 1, _cols];
            Mutex[,] newLocks = new Mutex[_rows + 1, _cols];

            // copy existing data and insert new empty row after row1
            for (int i = 0, k = 0; i <= _rows; i++, k++)
            {
                if (i == row1 + 1) {
                    k--; // keep k at previous row to insert empty row
                }
                for (int j = 0; j < _cols; j++)
                {
                    newData[i, j] = (i == row1 + 1) ? "" : _data[k, j];
                    newLocks[i, j] = new Mutex(); // initialize new mutex for each cell
                }
            }

            _data = newData;
            _cellLocks = newLocks;
            _rows++;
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
            string[,] newData = new string[_rows, _cols + 1];
            Mutex[,] newLocks = new Mutex[_rows, _cols + 1];

            // copy existing data and insert new empty column after col1
            for (int j = 0, nj = 0; j <= _cols; j++, nj++)
            {
                if (j == col1 + 1) nj--; // keep nj at previous col to insert empty col
                for (int i = 0; i < _rows; i++)
                {
                    if (j == col1 + 1)
                    {
                        newData[i, j] = "";
                    }
                    else
                    {
                        newData[i, j] = _data[i, nj];
                    }
                    newLocks[i, j] = new Mutex(); // initialize new mutex for each cell
                }
            }

            _data = newData;
            _cellLocks = newLocks;
            _cols++;
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    public Tuple<int, int>[] findAll(string str, bool caseSensitive)
    {
        _structureLock.EnterReadLock();
        try
        {
            List<Tuple<int, int>> matches = new List<Tuple<int, int>>();
            if (_searchLimiter != null) _searchLimiter.WaitOne();

            try
            {
                for (int i = 0; i < _rows; i++)
                for (int j = 0; j < _cols; j++)
                {
                    LockCell(i, j);
                    try
                    {
                        string cell = Volatile.Read(ref _data[i, j]);
                        bool match;
                        if (caseSensitive)
                        {
                            match = cell == str;
                        }
                        else
                        {
                            match = string.Equals(cell, str, StringComparison.OrdinalIgnoreCase);
                        }

                        if (match)
                            matches.Add(Tuple.Create(i, j));
                    }
                    finally
                    {
                        UnlockCell(i, j);
                    }
                }

                return matches.ToArray();
            }
            finally
            {
                if (_searchLimiter != null)
                {
                    _searchLimiter.Release();
                }
            }
        }
        finally
        {
            _structureLock.ExitReadLock();
        }
    }

    public void setAll(string oldStr, string newStr, bool caseSensitive)
    {
        _structureLock.EnterWriteLock();
        try
        {
            for (int i = 0; i < _rows; i++)
            for (int j = 0; j < _cols; j++)
            {
                LockCell(i, j); // lock each cell before reading and potentially writing
                try
                {
                    string cell = Volatile.Read(ref _data[i, j]);
                    bool match;
                    if (caseSensitive)
                    {
                        match = cell == oldStr;
                    }
                    else
                    {
                        match = string.Equals(cell, oldStr, StringComparison.OrdinalIgnoreCase);
                    }
                    if (match) {
                        Volatile.Write(ref _data[i, j], newStr);
                    }
                }
                finally
                {
                    UnlockCell(i, j);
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
        return Tuple.Create(_rows, _cols);
    }

    public void save(string fileName)
    {
        _structureLock.EnterWriteLock();
        try
        {

            int localRows = _rows;
            int localCols = _cols;
            string [,] snapshot = (string[,])_data.Clone(); // Shallow copy: contents are strings, so this is safe

            using (StreamWriter sw = new StreamWriter(fileName))
            {
                for (int i = 0; i < localRows; i++)
                {
                    string[] line = new string[localCols];
                    for (int j = 0; j < localCols; j++)
                        line[j] = snapshot[i, j];
                    sw.WriteLine(string.Join(",", line));
                }
            }
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    public void load(string fileName)
    {
        _structureLock.EnterWriteLock();
        try
        {
            // read the file into memory before locking to minimize lock time - efficency improvmnet
            var lines = File.ReadAllLines(fileName);
            int newRows = lines.Length;
            int newCols = lines[0].Split(',').Length;
            string[,] newData = new string[newRows, newCols];
            Mutex[,] newLocks = new Mutex[newRows, newCols];

            for (int i = 0; i < newRows; i++)
            {
                var cells = lines[i].Split(',');
                for (int j = 0; j < newCols; j++)
                {
                    newData[i, j] = cells[j];
                    newLocks[i, j] = new Mutex();
                }
            }

            // replace the spreadsheet under structure lock to prevent concurrent structural changes
            _data = newData;
            _cellLocks = newLocks;
            _rows = newRows;
            _cols = newCols;
        }
        finally
        {
            _structureLock.ExitWriteLock();
        }
    }

    // lock individual cell with a timeout to allow concurrency and avoid deadlock
    private void LockCell(int row, int col)
    {
        ValidateIndices(row, col);
        var acquired = _cellLocks[row, col].WaitOne(1000); // wait up to 1000ms
        if (!acquired)
            throw new TimeoutException($"Lock on cell [{row},{col}] timed out");
    }

    //changed to public for testing purposes
    public void UnlockCell(int row, int col)
    {
        _cellLocks[row, col].ReleaseMutex();
    }

    private void LockRow(int row)
    {
        ValidateRow(row);
        var cells = new List<Tuple<int, int>>();
        for (int j = 0; j < _cols; j++)
            cells.Add(Tuple.Create(row, j));
        LockCellsInOrder(cells);
    }

    private void UnlockRow(int row)
    {
        var cells = new List<Tuple<int, int>>();
        for (int j = 0; j < _cols; j++)
            cells.Add(Tuple.Create(row, j));
        UnlockCellsInOrder(cells);
    }

    private void LockCol(int col)
    {
        ValidateCol(col);
        var cells = new List<Tuple<int, int>>();
        for (int i = 0; i < _rows; i++)
            cells.Add(Tuple.Create(i, col));
        LockCellsInOrder(cells);
    }

    private void UnlockCol(int col)
    {
        var cells = new List<Tuple<int, int>>();
        for (int i = 0; i < _rows; i++)
            cells.Add(Tuple.Create(i, col));
        UnlockCellsInOrder(cells);
    }

    private void LockCellsInOrder(List<Tuple<int, int>> cells)
    {
        cells.Sort(); // lexicographical order
        foreach (var cell in cells)
            LockCell(cell.Item1, cell.Item2);
    }

    private void UnlockCellsInOrder(List<Tuple<int, int>> cells)
    {
        cells.Sort(); // same order as locking
        cells.Reverse(); // unlock in reverse
        foreach (var cell in cells)
            UnlockCell(cell.Item1, cell.Item2);
    }
    internal bool TryLockCell(int row, int col, int timeoutMs = 1000)
    {
        ValidateIndices(row, col);
        return _cellLocks[row, col].WaitOne(timeoutMs);
    }
}
