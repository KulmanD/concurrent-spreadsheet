namespace Threads_and_Synchronization;

// Educational example only. This implementation is intentionally excluded from the application build.
internal class MySemaphore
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
}
