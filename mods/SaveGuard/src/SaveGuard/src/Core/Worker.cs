using System;
using System.Collections.Generic;
using System.Threading;

namespace SaveGuard.Core
{
    internal sealed class WorkItem
    {
        public Action Work;
        public bool IsJob;
    }

    // One thread. Jobs and restores stop between files; marks and deletions always finish.
    internal sealed class Worker
    {
        private readonly object _lock;
        private readonly Func<bool> _paused;
        private readonly Action<string> _log;
        private readonly LinkedList<WorkItem> _queue = new LinkedList<WorkItem>();
        private Thread _thread;
        private volatile bool _stop;
        private bool _busy;

        public Worker(object lockObject, Func<bool> paused, Action<string> log)
        {
            _lock = lockObject;
            _paused = paused;
            _log = log;
        }

        public void Start()
        {
            _thread = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }

        public void Enqueue(WorkItem item, bool first = false)
        {
            lock (_lock)
            {
                if (first) _queue.AddFirst(item);
                else _queue.AddLast(item);
                Monitor.PulseAll(_lock);
            }
        }

        public void Checkpoint()
        {
            while (_paused() && !_stop) Thread.Sleep(50);
            if (_stop) throw new StopRequested();
        }

        public void RequestStop()
        {
            lock (_lock)
            {
                _stop = true;
                Monitor.PulseAll(_lock);
            }
        }

        public bool Join(int milliseconds)
        {
            return _thread == null || _thread.Join(milliseconds);
        }

        public bool WaitIdle(int milliseconds)
        {
            var deadline = DateTime.UtcNow.AddMilliseconds(milliseconds);
            lock (_lock)
            {
                while (_queue.Count > 0 || _busy)
                {
                    var left = deadline - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero) return false;
                    Monitor.Wait(_lock, left);
                }
                return true;
            }
        }

        private void Loop()
        {
            while (true)
            {
                WorkItem item;
                lock (_lock)
                {
                    while (_queue.Count == 0 && !_stop) Monitor.Wait(_lock);
                    if (_queue.Count == 0) return;
                    item = _queue.First.Value;
                    _queue.RemoveFirst();
                    if (_stop && item.IsJob) continue;
                    _busy = true;
                }
                try
                {
                    item.Work();
                }
                catch (StopRequested) { }
                catch (Exception ex)
                {
                    try { _log("Worker: " + ex); } catch (Exception) { }
                }
                finally
                {
                    lock (_lock)
                    {
                        _busy = false;
                        Monitor.PulseAll(_lock);
                    }
                }
            }
        }
    }
}
