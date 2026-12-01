using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimMolt.Bridge;
using Verse;

namespace RimMoltGuard
{
    public static class WaitGuard
    {
        private static readonly object? WaitLock = AccessTools.Field(typeof(WaitController), "Gate")?.GetValue(null);
        private static readonly MethodInfo? CompleteWait = AccessTools.Method(typeof(WaitController), "Complete", new[] { typeof(Dictionary<string, object>), typeof(bool) });

        private static GameView? start;
        private static int startTick;

        public static bool RimMoltPartsFound()
        {
            return WaitLock != null && CompleteWait != null;
        }

        public static void RememberWaitStart()
        {
            try
            {
                start = GameViewReader.Read();
                startTick = Find.TickManager.TicksGame;
            }
            catch (Exception error)
            {
                start = null;
                Log.ErrorOnce("[RimMoltGuard] Could not read the game at the start of a wait: " + error, 61021);
            }
        }

        public static void StopWaitIfNeeded()
        {
            if (start == null || !WaitController.Active || LongEventHandler.AnyEventNowOrWaiting)
            {
                return;
            }
            try
            {
                GameView now = GameViewReader.Read();
                WaitStop? stop = WaitStopRules.Check(start, now, GuardMod.Settings.TurnedOff);
                if (stop == null)
                {
                    return;
                }
                lock (WaitLock!)
                {
                    if (WaitController.Active)
                    {
                        CompleteWait!.Invoke(null, new object[] { Reply(stop, now), true });
                    }
                }
                start = null;
            }
            catch (Exception error)
            {
                start = null;
                Log.ErrorOnce("[RimMoltGuard] Could not check the wait: " + error, 61022);
            }
        }

        private static Dictionary<string, object> Reply(WaitStop stop, GameView now)
        {
            Dictionary<string, object> reply = new Dictionary<string, object>
            {
                ["ok"] = true,
                ["event"] = true,
                ["cause"] = stop.Cause,
                ["hostileCount"] = now.HostileCount,
                ["ticksWaited"] = Find.TickManager.TicksGame - startTick,
                ["stoppedBy"] = "RimMoltGuard",
            };
            if (stop.Colonist != null)
            {
                reply["colonist"] = stop.Colonist.Name;
                reply["colonistId"] = stop.Colonist.Id;
            }
            return reply;
        }
    }

    [HarmonyPatch(typeof(WaitController), nameof(WaitController.Begin))]
    public static class WaitBeginPatch
    {
        public static void Postfix(Dictionary<string, object> __result)
        {
            if (__result == null)
            {
                WaitGuard.RememberWaitStart();
            }
        }
    }

    [HarmonyPatch(typeof(WaitController), nameof(WaitController.Tick))]
    public static class WaitTickPatch
    {
        public static void Postfix()
        {
            WaitGuard.StopWaitIfNeeded();
        }
    }
}
