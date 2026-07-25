using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

//TODO: this is redundent code this is second implementation of ShrableSpreadSheet using only Mutex and Semaphore

public class Mutex_Semaphore
{
    private string[,] _data;
    private Mutex[,] _cellLocks;

    private readonly Mutex
        _structureMutex = new Mutex(); // mutex to protect structural changes like adding/removing rows or cols

    private readonly Semaphore _searchLimiter; // semaphore to limit concurrent searches
    private int _rows;
    private int _cols;

    public Mutex_Semaphore(int nRows, int nCols, int nUsers = -1)
    {
        _rows = nRows;
        _cols = nCols;
        _data = new string[_rows, _cols];
        _cellLocks = new Mutex[_rows, _cols];

        // initialize a mutex for each cell to allow fine-grained locking
        for (int i = 0; i < _rows; i++)
        for (int j = 0; j < _cols; j++)
            _cellLocks[i, j] = new Mutex();

        // if a positive user limit is provided, initialize a semaphore to limit concurrent searches
        if (nUsers > 0)
            _searchLimiter = new Semaphore(nUsers, nUsers);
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

    public void setCell(int row, int col, string str)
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

    public string getCell(int row, int col)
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

    public Tuple<int, int> searchString(string str)
    {
        if (_searchLimiter != null) _searchLimiter.WaitOne();

        int localRows, localCols;
        _structureMutex.WaitOne();
        try
        {
            localRows = _rows;
            localCols = _cols;
        }
        finally
        {
            _structureMutex.ReleaseMutex();
        }

        try
        {
            Tuple<int, int> result = null;

            Parallel.For(0, localRows, (i, state) =>
            {
                for (int j = 0; j < localCols; j++)
                {
                    if (state.ShouldExitCurrentIteration) return;
                    Thread.Yield();
                    LockCell(i, j);
                    try
                    {
                        if (string.Equals(Volatile.Read(ref _data[i, j]), str))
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
            if (_searchLimiter != null) _searchLimiter.Release();
        }
    }
    public int searchInRow(int row, string str)
    {
        ValidateRow(row);
        if (_searchLimiter != null) _searchLimiter.WaitOne(); // limit concurrent searches if limiter is set
        // Snapshot _cols under _structureMutex
        int localCols;
        _structureMutex.WaitOne();
        try { localCols = _cols; }
        finally { _structureMutex.ReleaseMutex(); }
        try
        {
            int result = -1;
            for (int j = 0; j < localCols; j++)
            {
                Thread.Yield();
                LockCell(row, j); // lock each cell before checking
                try
                {
                    if (Volatile.Read(ref _data[row, j]) == str)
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
            if (_searchLimiter != null) _searchLimiter.Release();
        }
    }

    public int searchInCol(int col, string str)
    {
        ValidateCol(col);
        if (_searchLimiter != null) _searchLimiter.WaitOne(); // limit concurrent searches if limiter is set
        // Snapshot _rows under _structureMutex
        int localRows;
        _structureMutex.WaitOne();
        try { localRows = _rows; }
        finally { _structureMutex.ReleaseMutex(); }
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
            if (_searchLimiter != null) _searchLimiter.Release();
        }
    }

    public Tuple<int, int> searchInRange(int col1, int col2, int row1, int row2, string str)
    {
        if (_searchLimiter != null) _searchLimiter.WaitOne(); // limit concurrent searches if limiter is set

        int localRows, localCols;
        _structureMutex.WaitOne();
        try
        {
            localRows = _rows;
            localCols = _cols;
        }
        finally
        {
            _structureMutex.ReleaseMutex();
        }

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
                foreach (var cell in cells)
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
            if (_searchLimiter != null) _searchLimiter.Release();
        }
    }

    public void exchangeRows(int row1, int row2)
    {
        ValidateRow(row1);
        ValidateRow(row2);

        if (row1 > row2) (row1, row2) = (row2, row1); // enforce order

        _structureMutex.WaitOne(); // hold throughout the whole operation
        try
        {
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
            _structureMutex.ReleaseMutex();
        }
    }
    public void exchangeCols(int col1, int col2)
    {
        ValidateCol(col1);
        ValidateCol(col2);

        if (col1 > col2) (col1, col2) = (col2, col1); // enforce order

        _structureMutex.WaitOne(); // hold throughout the whole operation
        try
        {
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
            _structureMutex.ReleaseMutex();
        }
    }

    public void addRow(int row1)
    {
        // lock structure mutex to safely resize data and locks arrays
        _structureMutex.WaitOne();
        try
        {
            string[,] newData = new string[_rows + 1, _cols];
            Mutex[,] newLocks = new Mutex[_rows + 1, _cols];

            // copy existing data and insert new empty row after row1
            for (int i = 0, ni = 0; i <= _rows; i++, ni++)
            {
                if (i == row1 + 1) ni--; // keep ni at previous row to insert empty row
                for (int j = 0; j < _cols; j++)
                {
                    newData[i, j] = (i == row1 + 1) ? "" : _data[ni, j];
                    newLocks[i, j] = new Mutex(); // initialize new mutex for each cell
                }
            }

            _data = newData;
            _cellLocks = newLocks;
            _rows++;
        }
        finally
        {
            _structureMutex.ReleaseMutex();
        }
    }

    public void addCol(int col1)
    {
        // lock structure mutex to safely resize data and locks arrays
        _structureMutex.WaitOne();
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
                    newData[i, j] = (j == col1 + 1) ? "" : _data[i, nj];
                    newLocks[i, j] = new Mutex(); // initialize new mutex for each cell
                }
            }

            _data = newData;
            _cellLocks = newLocks;
            _cols++;
        }
        finally
        {
            _structureMutex.ReleaseMutex();
        }
    }

    public Tuple<int, int>[] findAll(string str, bool caseSensitive)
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
                    bool match = caseSensitive
                        ? cell == str
                        : string.Equals(cell, str, StringComparison.OrdinalIgnoreCase);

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
            if (_searchLimiter != null) _searchLimiter.Release();
        }
    }

    public void setAll(string oldStr, string newStr, bool caseSensitive)
    {
        _structureMutex.WaitOne();
        try
        {
            for (int i = 0; i < _rows; i++)
            for (int j = 0; j < _cols; j++)
            {
                LockCell(i, j); // lock each cell before reading and potentially writing
                try
                {
                    string cell = Volatile.Read(ref _data[i, j]);
                    bool match = caseSensitive
                        ? cell == oldStr
                        : string.Equals(cell, oldStr, StringComparison.OrdinalIgnoreCase);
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
            _structureMutex.ReleaseMutex();
        }
    }

    public Tuple<int, int> getSize()
    {
        return Tuple.Create(_rows, _cols);
    }

    public void save(string fileName)
    {
        string[,] snapshot;
        int localRows, localCols;

        // Take a snapshot under structure mutex to ensure consistent save without holding lock for I/O
        _structureMutex.WaitOne();
        try
        {
            localRows = _rows;
            localCols = _cols;
            snapshot = (string[,])_data.Clone(); // Shallow copy: contents are strings, so this is safe
        }
        finally
        {
            _structureMutex.ReleaseMutex();
        }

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
    //public void save(string fileName)
    // {
    //     _structureMutex.WaitOne();
    //     try
    //     {
    //         using StreamWriter sw = new StreamWriter(fileName);
    //         for (int i = 0; i < _rows; i++)
    //         {
    //             string[] line = new string[_cols];
    //             for (int j = 0; j < _cols; j++)
    //                 line[j] = _data[i, j];
    //             sw.WriteLine(string.Join(",", line));
    //         }
    //     }
    //     finally
    //     {
    //         _structureMutex.ReleaseMutex();
    //     }
    // }

    public void load(string fileName)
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

        // replace the spreadsheet under structure mutex to prevent concurrent structural changes
        _structureMutex.WaitOne();
        try
        {
            _data = newData;
            _cellLocks = newLocks;
            _rows = newRows;
            _cols = newCols;
        }
        finally
        {
            _structureMutex.ReleaseMutex();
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

    //TODO replace back to private unlcockCell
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