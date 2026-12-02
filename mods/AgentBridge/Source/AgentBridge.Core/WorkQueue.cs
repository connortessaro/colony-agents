using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;

namespace AgentBridge.Core
{
    public sealed class WorkItem
    {
        private const int Waiting = 0;
        private const int Taken = 1;
        private const int Abandoned = 2;

        private readonly ManualResetEventSlim takenSignal = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim answeredSignal = new ManualResetEventSlim(false);
        private int state = Waiting;
        private int answered;
        private Json? answer;

        public WorkItem(Action<WorkItem> job)
        {
            Job = job;
        }

        public Action<WorkItem> Job { get; }

        public void Answer(Json value)
        {
            if (Interlocked.Exchange(ref answered, 1) == 1)
            {
                return;
            }
            answer = value;
            answeredSignal.Set();
        }

        public bool WaitUntilTaken(TimeSpan limit)
        {
            if (takenSignal.Wait(limit))
            {
                return true;
            }
            return Interlocked.CompareExchange(ref state, Abandoned, Waiting) != Waiting;
        }

        public Json? WaitForAnswer(TimeSpan limit)
        {
            return answeredSignal.Wait(limit) ? answer : null;
        }

        internal bool TryTake()
        {
            if (Interlocked.CompareExchange(ref state, Taken, Waiting) != Waiting)
            {
                return false;
            }
            takenSignal.Set();
            return true;
        }
    }

    public sealed class WorkQueue
    {
        private readonly ConcurrentQueue<WorkItem> waiting = new ConcurrentQueue<WorkItem>();

        public WorkItem Post(Action<WorkItem> job)
        {
            WorkItem item = new WorkItem(job);
            waiting.Enqueue(item);
            return item;
        }

        public void RunWaiting(TimeSpan budget, Action<Exception> reportCrash)
        {
            Stopwatch spent = Stopwatch.StartNew();
            while (waiting.TryDequeue(out WorkItem? item))
            {
                if (item.TryTake())
                {
                    try
                    {
                        item.Job(item);
                    }
                    catch (Exception crash)
                    {
                        reportCrash(crash);
                    }
                }
                if (spent.Elapsed >= budget)
                {
                    return;
                }
            }
        }
    }
}
