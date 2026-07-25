using System.Collections.Concurrent;

public class ConcurrencyTests
{
    [Fact]
    public async Task SameCellAccessCompletesWithoutUnexpectedErrors()
    {
        var sheet = new SharableSpreadSheet(1, 1);
        var errors = new ConcurrentQueue<Exception>();

        Task[] workers = Enumerable.Range(0, 8).Select(worker => Task.Run(() =>
        {
            try
            {
                for (int iteration = 0; iteration < 100; iteration++)
                {
                    sheet.setCell(0, 0, $"{worker}:{iteration}");
                    _ = sheet.getCell(0, 0);
                }
            }
            catch (Exception exception)
            {
                errors.Enqueue(exception);
            }
        })).ToArray();

        await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Empty(errors);
        Assert.Contains(':', sheet.getCell(0, 0));
    }

    [Fact]
    public async Task DisjointCellOperationsPreserveEachWorkersFinalValue()
    {
        var sheet = new SharableSpreadSheet(4, 4);

        Task[] workers = Enumerable.Range(0, 16).Select(index => Task.Run(() =>
        {
            int row = index / 4;
            int col = index % 4;
            for (int iteration = 0; iteration < 100; iteration++)
            {
                sheet.setCell(row, col, $"{index}:{iteration}");
            }
        })).ToArray();

        await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(10));

        for (int index = 0; index < 16; index++)
        {
            Assert.Equal($"{index}:99", sheet.getCell(index / 4, index % 4));
        }
    }

    [Fact]
    public async Task SimultaneousSearchesReturnValidMatches()
    {
        var sheet = new SharableSpreadSheet(10, 10, 3);
        for (int index = 0; index < 10; index++)
        {
            sheet.setCell(index, index, "match");
        }

        Task[] searches = Enumerable.Range(0, 30).Select(_ => Task.Run(() =>
        {
            Tuple<int, int>? result = sheet.searchString("MATCH");
            Assert.NotNull(result);
            Assert.Equal("match", sheet.getCell(result.Item1, result.Item2));
        })).ToArray();

        await Task.WhenAll(searches).WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task StructuralUpdatesAndSizeReadsRemainConsistent()
    {
        var sheet = new SharableSpreadSheet(2, 2);
        Task rowUpdates = Task.Run(() =>
        {
            for (int index = 0; index < 20; index++)
            {
                sheet.addRow(0);
            }
        });
        Task colUpdates = Task.Run(() =>
        {
            for (int index = 0; index < 20; index++)
            {
                sheet.addCol(0);
            }
        });
        Task sizeReads = Task.Run(() =>
        {
            for (int index = 0; index < 500; index++)
            {
                Tuple<int, int> size = sheet.getSize();
                Assert.True(size.Item1 >= 2);
                Assert.True(size.Item2 >= 2);
            }
        });

        await Task.WhenAll(rowUpdates, colUpdates, sizeReads).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(Tuple.Create(22, 22), sheet.getSize());
    }

    [Fact]
    public async Task RepeatedMixedOperationsFinishWithoutDeadlocksOrCorruption()
    {
        var sheet = new SharableSpreadSheet(8, 8, 4);
        for (int row = 0; row < 8; row++)
        {
            for (int col = 0; col < 8; col++)
            {
                sheet.setCell(row, col, (row + col) % 2 == 0 ? "even" : "odd");
            }
        }

        Task[] workers = Enumerable.Range(0, 8).Select(worker => Task.Run(() =>
        {
            for (int iteration = 0; iteration < 100; iteration++)
            {
                Tuple<int, int> size = sheet.getSize();
                int row = (worker + iteration) % size.Item1;
                int col = (worker * 3 + iteration) % size.Item2;

                switch (iteration % 6)
                {
                    case 0:
                        sheet.setCell(row, col, $"worker-{worker}");
                        break;
                    case 1:
                        _ = sheet.getCell(row, col);
                        break;
                    case 2:
                        _ = sheet.searchInRow(row, "even");
                        break;
                    case 3:
                        _ = sheet.searchInCol(col, "odd");
                        break;
                    case 4:
                        _ = sheet.findAll("even", false);
                        break;
                    case 5:
                        sheet.setAll("missing", "replacement", false);
                        break;
                }
            }
        })).ToArray();

        await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(15));

        Tuple<int, int> finalSize = sheet.getSize();
        Assert.Equal(Tuple.Create(8, 8), finalSize);
        for (int row = 0; row < finalSize.Item1; row++)
        {
            for (int col = 0; col < finalSize.Item2; col++)
            {
                Assert.NotNull(sheet.getCell(row, col));
            }
        }
    }

    [Fact]
    public async Task OrderedLockFailureReleasesCellsAlreadyAcquired()
    {
        var sheet = new SharableSpreadSheet(1, 2);
        using var blockerReady = new ManualResetEventSlim();
        using var releaseBlocker = new ManualResetEventSlim();
        Exception? blockerError = null;

        var blocker = new Thread(() =>
        {
            try
            {
                Assert.True(sheet.TryLockCell(0, 1));
                blockerReady.Set();
                releaseBlocker.Wait(TimeSpan.FromSeconds(5));
                sheet.UnlockCell(0, 1);
            }
            catch (Exception exception)
            {
                blockerError = exception;
                blockerReady.Set();
            }
        });

        blocker.Start();
        Assert.True(blockerReady.Wait(TimeSpan.FromSeconds(2)));

        try
        {
            await Assert.ThrowsAsync<TimeoutException>(
                () => Task.Run(() => sheet.searchInRange(0, 1, 0, 0, "missing")));

            Assert.True(sheet.TryLockCell(0, 0, 100));
            sheet.UnlockCell(0, 0);
        }
        finally
        {
            releaseBlocker.Set();
            Assert.True(blocker.Join(TimeSpan.FromSeconds(2)));
        }

        Assert.Null(blockerError);
    }
}
