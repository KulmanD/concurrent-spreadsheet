namespace Threads_and_Synchronization;

public static class Simulator
{
    private static readonly string[] SampleWords =
    {
        "hello", "it's", "me", "IWas", "wondering", "if", "after", "all", "those", "years", "you", "would", "like",
        "to", "meet"
    };

    public static int Main(string[] args)
    {
        if (!TryParseArguments(args, out int rows, out int cols, out int threadCount, out int operationCount, out int sleepMilliseconds))
        {
            return 1;
        }

        var sheet = new SharableSpreadSheet(rows, cols, threadCount);
        PrepopulateSheet(sheet, rows, cols);

        Console.WriteLine(
            $"[Simulator] created spreadsheet {rows}x{cols}, {threadCount} users, " +
            $"{operationCount} ops/thread, sleep: {sleepMilliseconds}ms.");

        var errors = new System.Collections.Concurrent.ConcurrentQueue<Exception>();
        var tasks = new Task[threadCount];
        for (int threadIndex = 0; threadIndex < threadCount; threadIndex++)
        {
            int userId = threadIndex;
            tasks[threadIndex] = Task.Run(() =>
            {
                for (int operation = 0; operation < operationCount; operation++)
                {
                    try
                    {
                        PerformRandomOperation(sheet, userId);
                    }
                    catch (Exception exception)
                    {
                        errors.Enqueue(exception);
                        Console.Error.WriteLine($"User [{userId}] ERROR: {exception.Message}");
                    }

                    Thread.Sleep(sleepMilliseconds);
                }
            });
        }

        Task.WaitAll(tasks);
        if (!errors.IsEmpty)
        {
            Console.Error.WriteLine($"[Simulator] completed with {errors.Count} operation error(s).");
            return 2;
        }

        Console.WriteLine("--[Simulator]-- all user threads completed successfully.");
        return 0;
    }

    public static void PrepopulateSheet(SharableSpreadSheet sheet, int rows, int cols)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        Tuple<int, int> size = sheet.getSize();
        if (rows < 0 || rows > size.Item1)
        {
            throw new ArgumentOutOfRangeException(nameof(rows));
        }

        if (cols < 0 || cols > size.Item2)
        {
            throw new ArgumentOutOfRangeException(nameof(cols));
        }

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < cols; col++)
            {
                string word = SampleWords[Random.Shared.Next(SampleWords.Length)];
                string value = (row + col) % 4 == 0 ? word : $"{word}_{Random.Shared.Next(100)}";
                sheet.setCell(row, col, value);
            }
        }
    }

    private static bool TryParseArguments(
        string[] args,
        out int rows,
        out int cols,
        out int threadCount,
        out int operationCount,
        out int sleepMilliseconds)
    {
        rows = 0;
        cols = 0;
        threadCount = 0;
        operationCount = 0;
        sleepMilliseconds = 0;

        if (args.Length != 5)
        {
            WriteUsageError("Expected exactly five arguments.");
            return false;
        }

        if (!TryParsePositive(args[0], "rows", out rows) ||
            !TryParsePositive(args[1], "cols", out cols) ||
            !TryParsePositive(args[2], "nThreads", out threadCount) ||
            !TryParseNonNegative(args[3], "nOperations", out operationCount) ||
            !TryParseNonNegative(args[4], "msSleep", out sleepMilliseconds))
        {
            return false;
        }

        return true;
    }

    private static bool TryParsePositive(string value, string name, out int parsed)
    {
        if (!int.TryParse(value, out parsed) || parsed <= 0)
        {
            WriteUsageError($"{name} must be a positive integer.");
            return false;
        }

        return true;
    }

    private static bool TryParseNonNegative(string value, string name, out int parsed)
    {
        if (!int.TryParse(value, out parsed) || parsed < 0)
        {
            WriteUsageError($"{name} must be a non-negative integer.");
            return false;
        }

        return true;
    }

    private static void WriteUsageError(string message)
    {
        Console.Error.WriteLine($"Error: {message}");
        Console.Error.WriteLine("Usage: Simulator <rows> <cols> <nThreads> <nOperations> <msSleep>");
    }

    private static void PerformRandomOperation(SharableSpreadSheet sheet, int userId)
    {
        Tuple<int, int> size = sheet.getSize();
        int rows = size.Item1;
        int cols = size.Item2;
        int operation = Random.Shared.Next(12);

        switch (operation)
        {
            case 0:
                {
                    int row = Random.Shared.Next(rows);
                    int col = Random.Shared.Next(cols);
                    string word = SampleWords[Random.Shared.Next(SampleWords.Length)];
                    string value = Random.Shared.Next(3) == 0 ? word : $"{word}_{Random.Shared.Next(100)}";
                    sheet.setCell(row, col, value);
                    Console.WriteLine($"User [{userId}]: setCell({row},{col},\"{value}\")");
                    break;
                }
            case 1:
                {
                    int row = Random.Shared.Next(rows);
                    int col = Random.Shared.Next(cols);
                    string value = sheet.getCell(row, col);
                    Console.WriteLine($"User [{userId}]: getCell({row},{col}) = \"{value}\"");
                    break;
                }
            case 2:
                {
                    int row1 = Random.Shared.Next(rows);
                    int row2 = Random.Shared.Next(rows);
                    if (row1 != row2)
                    {
                        sheet.exchangeRows(row1, row2);
                        Console.WriteLine($"User [{userId}]: exchangeRows({row1},{row2})");
                    }

                    break;
                }
            case 3:
                {
                    int col1 = Random.Shared.Next(cols);
                    int col2 = Random.Shared.Next(cols);
                    if (col1 != col2)
                    {
                        sheet.exchangeCols(col1, col2);
                        Console.WriteLine($"User [{userId}]: exchangeCols({col1},{col2})");
                    }

                    break;
                }
            case 4:
                {
                    int after = Random.Shared.Next(rows);
                    sheet.addRow(after);
                    Console.WriteLine($"User [{userId}]: addRow({after})");
                    break;
                }
            case 5:
                {
                    int after = Random.Shared.Next(cols);
                    sheet.addCol(after);
                    Console.WriteLine($"User [{userId}]: addCol({after})");
                    break;
                }
            case 6:
                {
                    string value = SampleWords[Random.Shared.Next(SampleWords.Length)];
                    Tuple<int, int>? result = sheet.searchString(value);
                    string message = result is null ? "not found" : $"found at [{result.Item1},{result.Item2}]";
                    Console.WriteLine($"User [{userId}]: searchString(\"{value}\") => {message}");
                    break;
                }
            case 7:
                {
                    string oldValue = SampleWords[Random.Shared.Next(SampleWords.Length)];
                    string newValue = $"{SampleWords[Random.Shared.Next(SampleWords.Length)]}_upd";
                    sheet.setAll(oldValue, newValue, false);
                    Console.WriteLine($"User [{userId}]: setAll(\"{oldValue}\", \"{newValue}\", false)");
                    break;
                }
            case 8:
                {
                    string value = SampleWords[Random.Shared.Next(SampleWords.Length)];
                    bool caseSensitive = Random.Shared.Next(2) == 0;
                    Tuple<int, int>[] result = sheet.findAll(value, caseSensitive);
                    Console.WriteLine($"User [{userId}]: findAll(\"{value}\", caseSensitive={caseSensitive}) => count={result.Length}");
                    break;
                }
            case 9:
                {
                    int row = Random.Shared.Next(rows);
                    string value = SampleWords[Random.Shared.Next(SampleWords.Length)];
                    int col = sheet.searchInRow(row, value);
                    string message = col == -1 ? "not found" : $"found at col {col}";
                    Console.WriteLine($"User [{userId}]: searchInRow({row}, \"{value}\") => {message}");
                    break;
                }
            case 10:
                {
                    int col = Random.Shared.Next(cols);
                    string value = SampleWords[Random.Shared.Next(SampleWords.Length)];
                    int row = sheet.searchInCol(col, value);
                    string message = row == -1 ? "not found" : $"found at row {row}";
                    Console.WriteLine($"User [{userId}]: searchInCol({col}, \"{value}\") => {message}");
                    break;
                }
            case 11:
                {
                    int row1 = Random.Shared.Next(rows);
                    int row2 = Random.Shared.Next(rows);
                    int col1 = Random.Shared.Next(cols);
                    int col2 = Random.Shared.Next(cols);
                    if (row1 > row2)
                    {
                        (row1, row2) = (row2, row1);
                    }

                    if (col1 > col2)
                    {
                        (col1, col2) = (col2, col1);
                    }

                    string value = SampleWords[Random.Shared.Next(SampleWords.Length)];
                    Tuple<int, int>? result = sheet.searchInRange(col1, col2, row1, row2, value);
                    string message = result is null ? "not found" : $"found at [{result.Item1},{result.Item2}]";
                    Console.WriteLine(
                        $"User [{userId}]: searchInRange({col1},{col2},{row1},{row2}, \"{value}\") => {message}");
                    break;
                }
        }
    }
}
