namespace Threads_and_Synchronization;
//TODO remove this class before submission (already included in report.pdf )
class MySemaphore
{
    private int _count;
    private readonly int _maxCount;
    private readonly object mutex = new object();

    public MySemaphore(int starting, int max)
    {
        if (starting < 0 || max <= 0 || starting > max)
            throw new ArgumentException("Invalid initial or max count");
        _count = starting;
        _maxCount = max;
    }

    public bool WaitOne()
    {
        lock (mutex)
        {
            while (_count == 0)
            {
                Monitor.Wait(mutex);
            }

            _count--;
            return true;
        }
    }

    public bool Release(int num = 1)
    {
        if (num <= 0) return false;

        lock (mutex)
        {
            if (_count + num > _maxCount)
                throw new InvalidOperationException("Release would exceed max count");

            _count += num;
            for (int i = 0; i < num; i++)
                Monitor.Pulse(mutex);
            return true;
        }
    }
    public void RunThreads()
    {
        Semaphore second = new Semaphore(0, 1);
        Semaphore third = new Semaphore(0, 1);

        void CreateThread(Action action) {
            new Thread(() => action()).Start();
        }

        CreateThread(() => {
            Console.WriteLine("S1");
            second.Release();
        });

        CreateThread(() => {
            second.WaitOne();
            Console.WriteLine("S2");
            third.Release();
        });

        CreateThread(() => {
            third.WaitOne();
            Console.WriteLine("S3");
        });
    }
}

// class Program
//     {
//         static MySemaphore semaphore = new MySemaphore(3, 3); // Max 3 threads concurrently
//         static Random rand = new Random();
//
//         static void Worker(int id)
//         {
//             Console.WriteLine($"Thread {id} waiting to enter...");
//             semaphore.WaitOne(); // Acquire permit
//
//             Console.WriteLine($"Thread {id} entered.");
//             Thread.Sleep(rand.Next(1000, 3000)); // Simulate work
//
//             Console.WriteLine($"Thread {id} leaving.");
//             semaphore.Release(); // Release permit
//         }
//
//         static void Main(string[] args)
//         {
//             Thread[] threads = new Thread[10];
//             for (int i = 0; i < threads.Length; i++)
//             {
//                 int capture = i;
//                 threads[i] = new Thread(() => Worker(capture));
//                 threads[i].Start();
//             }
//
//             foreach (var thread in threads)
//             {
//                 thread.Join();
//             }
//
//             Console.WriteLine("All threads completed.");
//         }
//     }