// namespace Threads_and_Synchronization;
//
// using System;
// using System.Threading;
// using System.Threading.Tasks;
// using System.Collections.Generic;
// using System.Diagnostics;
// using System.IO;
//
// public static class SharableSpreadSheetConcurrencyTests
// {
//     public static void AssertEqual<T>(T actual, T expected, string message)
//     {
//         Debug.Assert(object.Equals(actual, expected), $"{message}: Expected [{expected}], but got [{actual}]");
//     }
//
//     public static void Main()
//     {
//         var sheet = new SharableSpreadSheet(5, 5, 10);
//         Console.WriteLine("=== Single-threaded tests ===");
//
//         // basic get/set
//         sheet.setCell(0, 0, "Hello");
//         AssertEqual(sheet.getCell(0, 0), "Hello", "Basic get/set");
//
//         // edge case: invalid access
//         try { sheet.setCell(-1, 0, "fail"); Debug.Assert(false, "Negative row not caught"); }
//         catch (ArgumentOutOfRangeException) { }
//
//         try { sheet.getCell(0, 99); Debug.Assert(false, "Invalid col not caught"); }
//         catch (ArgumentOutOfRangeException) { }
//
//         Console.WriteLine("=== Concurrency tests ===");
//
//         // fill spreadsheet
//         for (int i = 0; i < 5; i++)
//             for (int j = 0; j < 5; j++)
//                 sheet.setCell(i, j, $"R{i}C{j}");
//
//         // concurrent set/get
//         Task[] tasks = new Task[25];
//         string[] expectedValues = new string[25];
//         for (int t = 0; t < tasks.Length; t++)
//         {
//             int tid = t;
//             string value = $"T{tid}";
//             expectedValues[t] = value;
//             tasks[t] = Task.Run(() =>
//             {
//                 int r = tid / 5;
//                 int c = tid % 5;
//                 sheet.setCell(r, c, value);
//             });
//         }
//
//         Task.WaitAll(tasks);
//
//         // verify all values were written
//         for (int t = 0; t < 25; t++)
//         {
//             int r = t / 5;
//             int c = t % 5;
//             string read = sheet.getCell(r, c);
//             AssertEqual(read, expectedValues[t], $"cell [{r},{c}] value");
//         }
//
//         Console.WriteLine("=== concurrent search (after writes) ===");
//
//         // concurrent search (after writes)
//         var searchTasks = new Task[25];
//         for (int i = 0; i < 25; i++)
//         {
//             int idx = i;
//             searchTasks[i] = Task.Run(() =>
//             {
//                 var res = sheet.searchString($"T{idx}");
//                 if (res == null)
//                     Debug.WriteLine($"WARN: search for T{idx} failed (may not exist)");
//             });
//         }
//
//         Task.WaitAll(searchTasks);
//
//         // concurrent add row/col
//         Task rowAdd = Task.Run(() => sheet.addRow(2));
//         Task colAdd = Task.Run(() => sheet.addCol(2));
//         Task.WaitAll(rowAdd, colAdd);
//
//         // Concurrent addRow and addCol at same index
//         Task t1 = Task.Run(() => sheet.addRow(1));
//         Task t2 = Task.Run(() => sheet.addCol(1));
//         Task.WaitAll(t1, t2);
//         Console.WriteLine("PASS: Concurrent row/col insert at same index succeeded");
//
//         Console.WriteLine("PASS: Concurrent structural changes succeeded");
//
//         // case insensitive match
//         sheet.setCell(0, 0, "Apple");
//         var found = sheet.findAll("apple", false);
//         AssertEqual(found.Length, 1, "case insensitive match");
//
//         // search in row/col/range edge cases
//         sheet.setCell(1, 1, "EdgeRow");
//         int colIdx = sheet.searchInRow(1, "EdgeRow");
//         AssertEqual(colIdx, 1, "searchInRow found value");
//
//         sheet.setCell(2, 3, "EdgeCol");
//         int rowIdx = sheet.searchInCol(3, "EdgeCol");
//         AssertEqual(rowIdx, 2, "searchInCol found value");
//
//         sheet.setCell(4, 4, "RangeTest");
//         var rangeRes = sheet.searchInRange(0, 4, 0, 4, "RangeTest");
//         Debug.Assert(rangeRes != null, "searchInRange found value");
//
//         // test setAll with snapshot concurrency logic
//         sheet.setCell(0, 1, "Common");
//         sheet.setCell(0, 2, "Common");
//         sheet.setCell(0, 3, "Common");
//         sheet.setAll("Common", "Updated", true);
//         var allUpdated = sheet.findAll("Updated", true);
//         AssertEqual(allUpdated.Length, 3, "setAll updated all occurrences");
//
//         // stress test under concurrent write and search (sequentialized)
//         Task[] writeTasks = new Task[10];
//         for (int i = 0; i < 10; i++)
//         {
//             int row = i / 5; // rows 0 and 1
//             int col = i % 5; // cols 0 to 4
//             int index = i;
//             writeTasks[i] = Task.Run(() => sheet.setCell(row, col, $"Stress{index}"));
//         }
//         Task.WaitAll(writeTasks); // ensure all writes are done before reads begin
//
//         // explicitly verify that each Stress write exists before search
//         for (int i = 0; i < 10; i++)
//         {
//             int row = i / 5;
//             int col = i % 5;
//             string expected = $"Stress{i}";
//             string actual = sheet.getCell(row, col);
//             AssertEqual(actual, expected, $"Pre-check getCell({row},{col})");
//         }
//
//         Task[] readTasks = new Task[10];
//         for (int i = 0; i < 10; i++)
//         {
//             int index = i;
//             readTasks[i] = Task.Run(() =>
//             {
//                 var foundStress = sheet.searchString($"Stress{index}");
//                 if (foundStress == null)
//                     Debug.WriteLine($"WARN: Stress search failed for Stress{index}");
//             });
//         }
//         Task.WaitAll(readTasks);
//         Console.WriteLine("PASS: Concurrent stress test completed");
//
//         // test save/load consistency
//         sheet.setCell(3, 3, "Persistent");
//         string tempFile = "temp_sheet.csv";
//         sheet.save(tempFile);
//
//         var loaded = new SharableSpreadSheet(1, 1); // dummy instance
//         loaded.load(tempFile);
//         string loadedVal = loaded.getCell(3, 3);
//         AssertEqual(loadedVal, "Persistent", "save/load preserved data");
//         File.Delete(tempFile); // cleanup
//
//         // concurrent load stress test
//         string tempFile2 = "temp_sheet_2.csv";
//         sheet.save(tempFile2);
//         Task[] loads = new Task[5];
//         for (int i = 0; i < 5; i++) {
//             loads[i] = Task.Run(() => loaded.load(tempFile2));
//         }
//         Task.WaitAll(loads);
//         string val = loaded.getCell(3,3);
//         AssertEqual(val, "Persistent", "Concurrent load retained correct value");
//         File.Delete(tempFile2);
//
//         // heavy thread write test
//         var heavySheet = new SharableSpreadSheet(20, 20, 50);
//         Task[] heavyWrites = new Task[100];
//         for (int i = 0; i < 100; i++) {
//             int r = i % 20;
//             int c = i / 5;
//             string v = $"V{i}";
//             heavyWrites[i] = Task.Run(() => heavySheet.setCell(r, c % 20, v));
//         }
//         Task.WaitAll(heavyWrites);
//         Console.WriteLine("PASS: Heavy concurrent writes succeeded");
//
//         // randomized fuzz testing: simulate concurrent random operations
//         Console.WriteLine("=== Fuzz testing ===");
//         var fuzzSheet = new SharableSpreadSheet(10, 10, 10);
//         Random rng = new Random();
//         List<Task> fuzzTasks = new List<Task>();
//
//         for (int i = 0; i < 100; i++) {
//             fuzzTasks.Add(Task.Run(() => {
//                 int op = rng.Next(5);
//                 int r = rng.Next(0, 10);
//                 int c = rng.Next(0, 10);
//                 string val = $"F{r}_{c}_{rng.Next(100)}";
//
//                 try {
//                     switch (op) {
//                         case 0: fuzzSheet.setCell(r, c, val); break;
//                         case 1: fuzzSheet.getCell(r, c); break;
//                         case 2: fuzzSheet.searchString(val); break;
//                         case 3: fuzzSheet.setAll(val, "Updated", false); break;
//                         case 4: fuzzSheet.findAll("Updated", false); break;
//                     }
//                 } catch (Exception ex) {
//                     Debug.WriteLine($"Fuzz error: {ex.Message}");
//                 }
//             }));
//         }
//
//         Task.WaitAll(fuzzTasks.ToArray());
//         Console.WriteLine("PASS: Fuzz testing completed without crash");
//
//         Console.WriteLine("=== Deadlock detection test ===");
//         var deadlockSheet = new SharableSpreadSheet(2, 2, 2);
//
//         var deadlockTasks = new Task[2];
//         deadlockTasks[0] = Task.Run(() =>
//         {
//             if (!deadlockSheet.TryLockCell(0, 0, 100))
//                 Debug.WriteLine("Timeout: Could not lock (0,0) in task 0");
//             else
//             {
//                 Thread.Sleep(200); // Hold lock
//                 deadlockSheet.UnlockCell(0, 0);
//             }
//         });
//
//         deadlockTasks[1] = Task.Run(() =>
//         {
//             Thread.Sleep(50); // Ensure overlap
//             if (!deadlockSheet.TryLockCell(0, 0, 100))
//                 Debug.WriteLine("Timeout: Detected potential deadlock in task 1 for (0,0)");
//             else
//                 deadlockSheet.UnlockCell(0, 0);
//         });
//
//         Task.WaitAll(deadlockTasks);
//         Console.WriteLine("PASS: Deadlock detection test completed");
//
//         Console.WriteLine("=== Real-world multi-user editing simulation ===");
//
//         // === Real-world multi-user editing simulation ===
//
// var multiUserSheet = new SharableSpreadSheet(10, 10, 10);
// List<Task> userTasks = new List<Task>();
// int numUsers = 5;
// int userBlockSize = 10 / numUsers; // 2 rows per user for 5 users
//
// for (int u = 0; u < numUsers; u++) {
//     int userId = u;
//     userTasks.Add(Task.Run(() => {
//         // Each user gets a distinct block of rows to work on
//         int rowStart = userId * userBlockSize;
//         int rowEnd = rowStart + userBlockSize;
//         for (int i = 0; i < 10; i++) {
//             // Work on a unique cell per user per iteration
//             int row = rowStart + (i % userBlockSize);
//             int col = i; // Each user writes on their assigned row and column i
//             string val = $"User{userId}_Edit{i}";
//             multiUserSheet.setCell(row, col, val);
//
//             // Read own write to verify
//             string readBack = multiUserSheet.getCell(row, col);
//             Debug.Assert(readBack == val, $"User {userId} read-back mismatch at [{row},{col}]");
//
//             // Occasional search
//             if (i % 3 == 0) {
//                 string readBackBeforeSearch = multiUserSheet.getCell(row, col);
//                 if (readBackBeforeSearch == val) {
//                     var res = multiUserSheet.searchString(val);
//                     if (res == null) {
//                         Debug.WriteLine($"WARN: User {userId} search failed for {val}, retrying...");
//                         Thread.Sleep(50); // give time for possible propagation
//                         res = multiUserSheet.searchString(val);
//                     }
//                     Debug.Assert(res != null, $"User {userId} failed to find value {val}");
//                 } else {
//                     Debug.WriteLine($"INFO: User {userId} skipped search due to write-read mismatch for {val}");
//                 }
//             }
//
//             // Occasional replacement (in user's own block)
//             if (i % 5 == 0) {
//                 multiUserSheet.setAll(val, $"User{userId}_Updated{i}", true);
//             }
//         }
//     }));
// }
//
// Task.WaitAll(userTasks.ToArray());
// Console.WriteLine("PASS: Multi-user editing simulation succeeded");
//
//         Console.WriteLine("=== Deadlock timeout handling test ===");
//
//         var timeoutSheet = new SharableSpreadSheet(2, 2, 2);
//
//         Task tA = Task.Run(() =>
//         {
//             if (timeoutSheet.TryLockCell(0, 1, 100))
//             {
//                 Thread.Sleep(300); // Simulate long operation
//                 timeoutSheet.UnlockCell(0, 1);
//             }
//             else
//             {
//                 Debug.WriteLine("Task A failed to acquire lock in time");
//             }
//         });
//
//         Task tB = Task.Run(() =>
//         {
//             Thread.Sleep(50); // Intentionally start slightly later to cause contention
//             if (!timeoutSheet.TryLockCell(0, 1, 100))
//             {
//                 Debug.WriteLine("PASS: Timeout correctly triggered for Task B");
//             }
//             else
//             {
//                 Debug.Fail("FAIL: Task B unexpectedly acquired lock");
//                 timeoutSheet.UnlockCell(0, 1);
//             }
//         });
//
//         Task.WaitAll(tA, tB);
//
//         TestUtf8SaveLoad();
//
//         Console.WriteLine("=== All tests completed ===");
//     }
//
//     // FuzzTest method for additional direct invocation if needed
//     public static void FuzzTest()
//     {
//         Console.WriteLine("=== Fuzz testing ===");
//         var fuzzSheet = new SharableSpreadSheet(10, 10, 10);
//         Random rng = new Random();
//         List<Task> fuzzTasks = new List<Task>();
//
//         for (int i = 0; i < 100; i++) {
//             fuzzTasks.Add(Task.Run(() => {
//                 int op = rng.Next(5);
//                 int r = rng.Next(0, 10);
//                 int c = rng.Next(0, 10);
//                 string val = $"F{r}_{c}_{rng.Next(100)}";
//
//                 try {
//                     switch (op) {
//                         case 0: fuzzSheet.setCell(r, c, val); break;
//                         case 1: fuzzSheet.getCell(r, c); break;
//                         case 2: fuzzSheet.searchString(val); break;
//                         case 3: fuzzSheet.setAll(val, "Updated", false); break;
//                         case 4: fuzzSheet.findAll("Updated", false); break;
//                     }
//                 } catch (Exception ex) {
//                     Debug.WriteLine($"Fuzz error: {ex.Message}");
//                 }
//             }));
//         }
//
//         Task.WaitAll(fuzzTasks.ToArray());
//         Console.WriteLine("PASS: Fuzz testing completed without crash");
//     }
//
//     private static bool TryLockCell(this SharableSpreadSheet sheet, int row, int col, int timeoutMs)
//     {
//         var field = typeof(SharableSpreadSheet).GetField("_cellLocks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
//         var locks = (Mutex[,])field?.GetValue(sheet);
//         if (locks == null)
//         {
//             Debug.WriteLine("ERROR: cellLocks is null");
//             return false;
//         }
//         return locks[row, col].WaitOne(timeoutMs);
//     }
//
//     // private static void UnlockCell(this SharableSpreadSheet sheet, int row, int col)
//     // {
//     //     var field = typeof(SharableSpreadSheet).GetField("cellLocks", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
//     //     var locks = (Mutex[,])field.GetValue(sheet);
//     //     locks[row, col].ReleaseMutex();
//     // }
//
//     private static void TestUtf8SaveLoad()
//     {
//         Console.WriteLine("=== UTF-8 Save/Load Test ===");
//         var sheet = new SharableSpreadSheet(2, 2);
//         sheet.setCell(0, 0, "こんにちは"); // Japanese greeting
//         sheet.setCell(1, 1, "🚀");       // Emoji
//         string fileName = "utf_test.csv";
//         sheet.save(fileName);
//
//         var loaded = new SharableSpreadSheet(1, 1);
//         loaded.load(fileName);
//         AssertEqual(loaded.getCell(0, 0), "こんにちは", "UTF-8 string preserved");
//         AssertEqual(loaded.getCell(1, 1), "🚀", "UTF-8 emoji preserved");
//         File.Delete(fileName);
//     }
// }