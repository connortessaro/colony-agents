using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AgentBridge.Core;
using Xunit;

public class WorkQueueTests
{
    [Fact]
    public void RunsWorkOnTheMainThreadAndHandsBackTheAnswer()
    {
        WorkQueue queue = new WorkQueue();
        using FakeMainThread main = new FakeMainThread(queue);
        int ranOn = 0;

        WorkItem item = queue.Post(work =>
        {
            ranOn = Environment.CurrentManagedThreadId;
            work.Answer(Json.Text("done"));
        });

        Assert.True(item.WaitUntilTaken(TimeSpan.FromSeconds(5)));
        Assert.Equal("done", item.WaitForAnswer(TimeSpan.FromSeconds(5))!.AsText);
        Assert.Equal(main.ThreadId, ranOn);
    }

    [Fact]
    public void WorkThatNobodyTookInTimeNeverRuns()
    {
        WorkQueue queue = new WorkQueue();
        bool ran = false;

        WorkItem item = queue.Post(work => ran = true);
        bool taken = item.WaitUntilTaken(TimeSpan.FromMilliseconds(20));
        queue.RunWaiting(TimeSpan.FromSeconds(1), crash => { });

        Assert.False(taken);
        Assert.False(ran);
    }

    [Fact]
    public void AnAnswerMayComeOnALaterFrame()
    {
        WorkQueue queue = new WorkQueue();
        WorkItem? held = null;

        WorkItem item = queue.Post(work => held = work);
        queue.RunWaiting(TimeSpan.FromSeconds(1), crash => { });
        Assert.True(item.WaitUntilTaken(TimeSpan.Zero));
        Assert.Null(item.WaitForAnswer(TimeSpan.FromMilliseconds(10)));

        held!.Answer(Json.Text("later"));

        Assert.Equal("later", item.WaitForAnswer(TimeSpan.Zero)!.AsText);
    }

    [Fact]
    public void OnlyTheFirstAnswerCounts()
    {
        WorkQueue queue = new WorkQueue();
        WorkItem item = queue.Post(work =>
        {
            work.Answer(Json.Text("first"));
            work.Answer(Json.Text("second"));
        });

        queue.RunWaiting(TimeSpan.FromSeconds(1), crash => { });

        Assert.Equal("first", item.WaitForAnswer(TimeSpan.Zero)!.AsText);
    }

    [Fact]
    public void ACrashIsReportedAndTheNextItemStillRuns()
    {
        WorkQueue queue = new WorkQueue();
        List<Exception> crashes = new List<Exception>();
        queue.Post(work => throw new InvalidOperationException("boom"));
        WorkItem second = queue.Post(work => work.Answer(Json.Text("ok")));

        queue.RunWaiting(TimeSpan.FromSeconds(1), crashes.Add);

        Assert.Single(crashes);
        Assert.Equal("ok", second.WaitForAnswer(TimeSpan.Zero)!.AsText);
    }

    [Fact]
    public void AFrameStopsTakingWorkWhenItsBudgetIsSpent()
    {
        WorkQueue queue = new WorkQueue();
        List<int> ran = new List<int>();
        queue.Post(work => { ran.Add(1); Thread.Sleep(30); });
        queue.Post(work => ran.Add(2));

        queue.RunWaiting(TimeSpan.FromMilliseconds(20), crash => { });
        Assert.Equal(new[] { 1 }, ran);

        queue.RunWaiting(TimeSpan.FromMilliseconds(20), crash => { });
        Assert.Equal(new[] { 1, 2 }, ran);
    }

    [Fact]
    public void ManyCallersEachGetTheirOwnAnswer()
    {
        WorkQueue queue = new WorkQueue();
        using FakeMainThread main = new FakeMainThread(queue);

        Task<double>[] callers = new Task<double>[20];
        for (int i = 0; i < callers.Length; i++)
        {
            int number = i;
            callers[i] = Task.Run(() =>
            {
                WorkItem item = queue.Post(work => work.Answer(Json.Number(number)));
                item.WaitUntilTaken(TimeSpan.FromSeconds(5));
                return item.WaitForAnswer(TimeSpan.FromSeconds(5))!.AsNumber;
            });
        }

        for (int i = 0; i < callers.Length; i++)
        {
            Assert.Equal(i, callers[i].Result);
        }
    }
}
