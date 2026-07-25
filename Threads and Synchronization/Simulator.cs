namespace Threads_and_Synchronization
{
    public class Simulator
    {
        private static string[] sampleWords =
        {
            "hello", "it's", "me", "IWas", "wondering", "if", "after", "all", "those", "years", "you", "would", "like",
            "to", "meet"
        };
        static readonly Random _rndm = new Random();

        public static void Main(string[] args)
        {
            if (args.Length < 5)
            {
                Console.WriteLine("Usage: Simulator <rows> <cols> <nThreads> <nOperations> <msSleep>");
                return;
            }

            int rows = int.Parse(args[0]);
            int cols = int.Parse(args[1]);
            int nThreads = int.Parse(args[2]);
            int nOps = int.Parse(args[3]);
            int msSleep = int.Parse(args[4]);

            var sheet = new SharableSpreadSheet(rows, cols, nThreads);

            //  Toggle prepopulation here
            bool doPrepopulate = true;
            if (doPrepopulate)
                PrepopulateSheet(sheet, rows, cols);

            Console.WriteLine($"[Simulator] created spreadsheet {rows}x{cols}, {nThreads} users, {nOps} ops/thread, sleep: {msSleep}ms.");

            var tasks = new Task[nThreads];
            for (int t = 0; t < nThreads; t++)
            {
                int userId = t;
                tasks[t] = Task.Run(() =>
                {
                    for (int op = 0; op < nOps; op++)
                    {
                        PerformRandomOperation(sheet, userId, rows, cols);
                        Thread.Sleep(msSleep);
                    }
                });
            }

            Task.WaitAll(tasks);
            Console.WriteLine(" --[Simulator]-- all user threads completed succesfuly.");
        }

        /// <summary>
        /// Prepopulate the sheet with a mix of sampleWords and suffixed sampleWords.
        /// for testing purposes.
        /// </summary>
        public static void PrepopulateSheet(SharableSpreadSheet sheet, int rows, int cols)
        {
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
            {
                // 1 in 4 cells get a plain sampleWord
                if ((i + j) % 4 == 0)
                    sheet.setCell(i, j, sampleWords[_rndm.Next(sampleWords.Length)]);
                else
                    sheet.setCell(i, j, sampleWords[_rndm.Next(sampleWords.Length)] + "_" + _rndm.Next(100));
            }
        }

        static void PerformRandomOperation(SharableSpreadSheet sheet, int userId, int rows, int cols)
        {
            int op = _rndm.Next(12);
            try
            {
                switch (op)
                {
                    case 0: // setCell
                    {
                        int r = _rndm.Next(rows);
                        int c = _rndm.Next(cols);
                        // 1 in 3 chance for plain word, rest suffixed
                        string val;
                        if (_rndm.Next(3) == 0)
                        {
                            val = sampleWords[_rndm.Next(sampleWords.Length)];
                        }
                        else
                        {
                            val = sampleWords[_rndm.Next(sampleWords.Length)] + "_" + _rndm.Next(100);
                        }
                        sheet.setCell(r, c, val);
                        Console.WriteLine($"User [{userId}]: setCell({r},{c},\"{val}\")");
                        break;
                    }
                    case 1: // getCell
                    {
                        int r = _rndm.Next(rows);
                        int c = _rndm.Next(cols);
                        string val = sheet.getCell(r, c);
                        Console.WriteLine($"User [{userId}]: getCell({r},{c}) = \"{val}\"");
                        break;
                    }
                    case 2: // exchangeRows
                    {
                        int r1 = _rndm.Next(rows);
                        int r2 = _rndm.Next(rows);
                        if (r1 != r2)
                        {
                            sheet.exchangeRows(r1, r2);
                            Console.WriteLine($"User [{userId}]: exchangeRows({r1},{r2})");
                        }
                        break;
                    }
                    case 3: // exchangeCols
                    {
                        int c1 = _rndm.Next(cols);
                        int c2 = _rndm.Next(cols);
                        if (c1 != c2)
                        {
                            sheet.exchangeCols(c1, c2);
                            Console.WriteLine($"User [{userId}]: exchangeCols({c1},{c2})");
                        }
                        break;
                    }
                    case 4: // addRow
                    {
                        int after = _rndm.Next(rows);
                        sheet.addRow(after);
                        rows++; // Spreadsheet grows, update upper bound
                        Console.WriteLine($"User [{userId}]: addRow({after})");
                        break;
                    }
                    case 5: // addCol
                    {
                        int after = _rndm.Next(cols);
                        sheet.addCol(after);
                        cols++;
                        Console.WriteLine($"User [{userId}]: addCol({after})");
                        break;
                    }
                    case 6: // searchString
                    {
                        string str = sampleWords[_rndm.Next(sampleWords.Length)];
                        var res = sheet.searchString(str);
                        string msg;
                        if (res == null)
                        {
                            msg = "not found";
                        }
                        else
                        {
                            msg = $"found at [{res.Item1},{res.Item2}]";
                        }
                        Console.WriteLine($"User [{userId}]: searchString(\"{str}\") => {msg}");
                        break;
                    }
                    case 7: // setAll
                    {
                        string oldStr = sampleWords[_rndm.Next(sampleWords.Length)];
                        string newStr = sampleWords[_rndm.Next(sampleWords.Length)] + "_upd";
                        sheet.setAll(oldStr, newStr, false);
                        Console.WriteLine($"User [{userId}]: setAll(\"{oldStr}\", \"{newStr}\", false)");
                        break;
                    }
                    case 8: // findAll
                    {
                        string str = sampleWords[_rndm.Next(sampleWords.Length)];
                        bool exact = _rndm.Next(2) == 0;
                        Tuple<int,int>[] res = sheet.findAll(str, exact);
                        Console.WriteLine($"User [{userId}]: findAll(\"{str}\", exact={exact}) => count={res.Length}");
                        break;
                    }
                    case 9: // searchInRow
                    {
                        int row = _rndm.Next(rows);
                        string str = sampleWords[_rndm.Next(sampleWords.Length)];
                        int colIdx = sheet.searchInRow(row, str);
                        string msg = colIdx == -1 ? "not found" : $"found at col {colIdx}";
                        Console.WriteLine($"User [{userId}]: searchInRow({row}, \"{str}\") => {msg}");
                        break;
                    }
                    case 10: // searchInCol
                    {
                        int col = _rndm.Next(cols);
                        string str = sampleWords[_rndm.Next(sampleWords.Length)];
                        int rowIdx = sheet.searchInCol(col, str);
                        string msg = rowIdx == -1 ? "not found" : $"found at row {rowIdx}";
                        Console.WriteLine($"User [{userId}]: searchInCol({col}, \"{str}\") => {msg}");
                        break;
                    }
                    case 11: // searchInRange
                    {
                        int r1 = _rndm.Next(rows);
                        int r2 = _rndm.Next(rows);
                        int c1 = _rndm.Next(cols);
                        int c2 = _rndm.Next(cols);
                        if (r1 > r2)
                        {
                            (r1, r2) = (r2, r1);
                        }

                        if (c1 > c2)
                        {
                            (c1, c2) = (c2, c1);
                        }
                        string str = sampleWords[_rndm.Next(sampleWords.Length)];
                        Tuple<int,int> res = sheet.searchInRange(r1, r2, c1, c2, str);
                        string msg;
                        if (res == null)
                        {
                            msg = "not found";
                        }
                        else
                        {
                            msg = $"found at [{res.Item1},{res.Item2}]";
                        }
                        Console.WriteLine($"User [{userId}]: searchInRange({r1},{r2},{c1},{c2}, \"{str}\") => {msg}");
                        break;
                    }
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"User [{userId}] ERROR: {e.Message}");
            }
        }
    }
}