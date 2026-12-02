using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using AgentBridge.Core;

public sealed class FakeGame : IGame
{
    public readonly ConcurrentQueue<string> Calls = new ConcurrentQueue<string>();
    public readonly ConcurrentQueue<int> CallThreads = new ConcurrentQueue<int>();
    public ClockSeen Clock = new ClockSeen { GameLoaded = true, Tick = 4135246, Day = 13, Quadrum = "Aprimay", Year = 5501, Hour = 14.2, Speed = "paused", PausedByAgent = true };
    public Func<string, Json, ToolResult> Answers = (tool, arguments) => ToolResult.Done(Json.Object(("tool", tool)));
    public Action<ToolResult>? HeldAnswer;
    public bool HoldAdvance;

    public ClockSeen ReadClock() => Clock;

    public void Run(string tool, Json arguments, Action<ToolResult> answer)
    {
        Calls.Enqueue(tool);
        CallThreads.Enqueue(Environment.CurrentManagedThreadId);
        if (tool == Tools.Advance && HoldAdvance)
        {
            HeldAnswer = answer;
            return;
        }
        answer(Answers(tool, arguments));
    }
}

public sealed class FakeMainThread : IDisposable
{
    private readonly WorkQueue queue;
    private readonly Thread thread;
    private volatile bool running = true;

    public FakeMainThread(WorkQueue queue)
    {
        this.queue = queue;
        thread = new Thread(Loop) { IsBackground = true, Name = "fake main thread" };
        thread.Start();
    }

    public readonly ConcurrentQueue<Exception> Crashes = new ConcurrentQueue<Exception>();

    public int ThreadId => thread.ManagedThreadId;

    public void Dispose()
    {
        running = false;
        thread.Join();
    }

    private void Loop()
    {
        while (running)
        {
            queue.RunWaiting(TimeSpan.FromMilliseconds(20), crash => Crashes.Enqueue(crash));
            Thread.Sleep(2);
        }
    }
}
