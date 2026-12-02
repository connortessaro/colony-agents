using System;
using System.Collections.Generic;
using System.Linq;

namespace AgentBridge.Core
{
    public static class StopReason
    {
        public const string HoursDone = "hours_done";
        public const string RealTimeLimit = "real_time_limit";
        public const string Replaced = "replaced";
        public const string PlayerPaused = "player_paused";
        public const string PauseCalled = "pause_called";
        public const string GameUnloaded = "game_unloaded";
        public const string DialogOpened = "dialog_opened";
    }

    public sealed class AdvanceRequest
    {
        public const double DefaultMaxRealSeconds = 90;

        public AdvanceRequest(double hours, string speed, double maxRealSeconds, List<StopRule> rules)
        {
            Hours = hours;
            Speed = speed;
            MaxRealSeconds = maxRealSeconds;
            Rules = rules;
        }

        public double Hours { get; }

        public string Speed { get; }

        public double MaxRealSeconds { get; }

        public List<StopRule> Rules { get; }

        public static AdvanceRequest FromArguments(Json arguments)
        {
            Json? stopWhen = arguments.Get("stopWhen");
            List<StopRule> rules = stopWhen == null
                ? StopKinds.DefaultList()
                : stopWhen.Items.Select(item => StopKinds.Create(item.Get("kind")!.AsText, item)).ToList();
            return new AdvanceRequest(
                arguments.Get("hours")!.AsNumber,
                arguments.TextOrNull("speed") ?? "fast",
                arguments.NumberOrNull("maxRealSeconds") ?? DefaultMaxRealSeconds,
                rules);
        }
    }

    public sealed class AdvanceStop
    {
        public AdvanceStop(string because, long atTick, double gameHoursRun, double realSecondsRun, Json facts, List<string> alsoFired, Json alreadyTrueAtStart)
        {
            Because = because;
            AtTick = atTick;
            GameHoursRun = gameHoursRun;
            RealSecondsRun = realSecondsRun;
            Facts = facts;
            AlsoFired = alsoFired;
            AlreadyTrueAtStart = alreadyTrueAtStart;
        }

        public string Because { get; }

        public long AtTick { get; }

        public double GameHoursRun { get; }

        public double RealSecondsRun { get; }

        public Json Facts { get; }

        public List<string> AlsoFired { get; }

        public Json AlreadyTrueAtStart { get; }

        public Json ToJson()
        {
            return Json.Object(
                ("stopped", Json.Object(
                    ("because", Because),
                    ("atTick", AtTick),
                    ("gameHoursRun", GameHoursRun),
                    ("realSecondsRun", RealSecondsRun))),
                ("facts", Facts),
                ("alsoFired", Json.TextList(AlsoFired)),
                ("alreadyTrueAtStart", AlreadyTrueAtStart));
        }
    }

    public sealed class AdvanceRun
    {
        private readonly AdvanceRequest request;
        private readonly long startTick;
        private readonly double startRealSeconds;
        private readonly long ticksToRun;
        private readonly Json alreadyTrueAtStart;

        private AdvanceRun(AdvanceRequest request, long startTick, double startRealSeconds, Json alreadyTrueAtStart)
        {
            this.request = request;
            this.startTick = startTick;
            this.startRealSeconds = startRealSeconds;
            this.alreadyTrueAtStart = alreadyTrueAtStart;
            ticksToRun = Math.Max(1, (long)Math.Round(request.Hours * Facts.TicksPerHour));
        }

        public string Speed => request.Speed;

        public static AdvanceRun? Start(AdvanceRequest request, Observation start, DialogSeen? openDialog, double realSeconds, out Refusal? refusal)
        {
            refusal = RefuseStart(request, start, openDialog);
            if (refusal != null)
            {
                return null;
            }
            Json alreadyTrue = Json.List();
            foreach (StopRule rule in request.Rules)
            {
                string? detail = rule.Begin(start);
                if (detail != null)
                {
                    alreadyTrue.Add(Json.Object(("kind", rule.Kind.Name), ("detail", detail)));
                }
            }
            return new AdvanceRun(request, start.Tick, realSeconds, alreadyTrue);
        }

        public Sections Due(long tick)
        {
            long ticksRun = tick - startTick;
            List<StopRule> due = request.Rules.Where(rule => IsDue(rule, ticksRun)).ToList();
            return new Sections
            {
                FiresAndBeds = due.Any(rule => rule.Kind.Needs.FiresAndBeds),
                Food = due.Any(rule => rule.Kind.Needs.Food),
            };
        }

        public AdvanceStop? OnTick(Observation now, double realSeconds)
        {
            long ticksRun = now.Tick - startTick;
            AdvanceStop? fired = CheckRules(now, realSeconds, rule => IsDue(rule, ticksRun));
            if (fired != null)
            {
                return fired;
            }
            if (ticksRun >= ticksToRun)
            {
                return Stop(StopReason.HoursDone, now.Tick, realSeconds, Json.Object());
            }
            return null;
        }

        public AdvanceStop? OnFrame(FrameSeen frame, long tick, double realSeconds, Func<Observation> readEverything)
        {
            if (frame.GameChanged)
            {
                return Stop(StopReason.GameUnloaded, tick, realSeconds, Json.Object());
            }
            if (frame.Dialog != null)
            {
                return Stop(StopReason.DialogOpened, tick, realSeconds, Json.Object(("dialog", Dialogs.ToJson(frame.Dialog))));
            }
            if (frame.PausedBySomeoneElse)
            {
                Observation now = readEverything();
                return CheckRules(now, realSeconds, rule => true)
                    ?? Stop(StopReason.PlayerPaused, now.Tick, realSeconds, Json.Object());
            }
            if (realSeconds - startRealSeconds >= request.MaxRealSeconds)
            {
                return Stop(StopReason.RealTimeLimit, tick, realSeconds, Json.Object(("maxRealSeconds", request.MaxRealSeconds)));
            }
            return null;
        }

        public AdvanceStop Stop(string because, long tick, double realSeconds, Json facts)
        {
            return Stop(because, tick, realSeconds, facts, new List<string>());
        }

        private AdvanceStop? CheckRules(Observation now, double realSeconds, Func<StopRule, bool> due)
        {
            List<(StopRule Rule, Json Facts)> fired = new List<(StopRule, Json)>();
            foreach (StopRule rule in request.Rules.Where(due))
            {
                Json? facts = rule.Check(now);
                if (facts != null)
                {
                    fired.Add((rule, facts));
                }
            }
            if (fired.Count == 0)
            {
                return null;
            }
            List<string> alsoFired = fired.Skip(1).Select(pair => pair.Rule.Kind.Name).Distinct().ToList();
            return Stop(fired[0].Rule.Kind.Name, now.Tick, realSeconds, fired[0].Facts, alsoFired);
        }

        private AdvanceStop Stop(string because, long tick, double realSeconds, Json facts, List<string> alsoFired)
        {
            double gameHours = Facts.Round((tick - startTick) / Facts.TicksPerHour, 2);
            double realRun = Facts.Round(realSeconds - startRealSeconds, 1);
            return new AdvanceStop(because, tick, gameHours, realRun, facts, alsoFired, alreadyTrueAtStart);
        }

        private static bool IsDue(StopRule rule, long ticksRun) => ticksRun % rule.Kind.EveryTicks == 0;

        private static Refusal? RefuseStart(AdvanceRequest request, Observation start, DialogSeen? openDialog)
        {
            if (openDialog != null)
            {
                return new Refusal(
                    RefusalCode.NotNow,
                    "A dialog force-pauses the game: " + (openDialog.Title ?? openDialog.Kind) + ".",
                    "Answer or close the dialog in the game first. Time cannot run while it is open.",
                    Json.Object(("dialog", Dialogs.ToJson(openDialog))));
            }
            if (start.Colonists.Count == 0)
            {
                return new Refusal(
                    RefusalCode.NotNow,
                    "No colonist is on the current map.",
                    "Switch the game to a map with colonists before you advance.");
            }
            return request.Rules.Select(rule => rule.Refuse(start)).FirstOrDefault(refusal => refusal != null);
        }
    }
}
