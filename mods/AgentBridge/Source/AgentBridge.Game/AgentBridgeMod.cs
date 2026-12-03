using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AgentBridge.Core;
using RimWorld;
using Verse;

namespace AgentBridge.Game
{
    // Entry point. Starts the HTTP listener and the frame pump as soon as the
    // mod assemblies load, and adds a TickWatcher to every game that loads.
    [StaticConstructorOnStartup]
    public static class AgentBridgeMod
    {
        public static readonly string LogTag = "[AgentBridge] ";

        public static void Log(string message)
        {
            Verse.Log.Message(LogTag + message);
        }

        static AgentBridgeMod()
        {
            var queue = new WorkQueue();
            Queue = queue;
            var game = new BridgeGame(queue);
            var server = new McpServer(queue, game, TimeSpan.FromSeconds(10));
            var http = new HttpServer(server, 8788, message => Log(message));
            try
            {
                http.Start();
                Log("listening on http://127.0.0.1:8788/mcp");
            }
            catch (Exception failed)
            {
                Log("could not start the listener: " + failed.Message);
                throw;
            }

            DisableAppNap();
            PatchFrameDrain();
        }

        public static WorkQueue Queue { get; private set; } = null!;

        private const ulong NSActivityUserInitiatedAllowingIdleSystemSleep = 0x00EFFFFF;

        [DllImport("/usr/lib/libobjc.A.dylib")]
        private static extern IntPtr objc_getClass(string name);

        [DllImport("/usr/lib/libobjc.A.dylib")]
        private static extern IntPtr sel_registerName(string name);

        [DllImport("/usr/lib/libobjc.A.dylib")]
        private static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);

        [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
        private static extern IntPtr objc_msgSend_options_reason(IntPtr receiver, IntPtr selector, ulong options, IntPtr reason);

        [DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
        private static extern IntPtr objc_msgSend_text(IntPtr receiver, IntPtr selector, string text);

        // macOS suspends a fully occluded app (App Nap), which stops the game
        // loop and deafens every tool call until the window is uncovered. An
        // activity asserted by the process itself switches App Nap off for
        // RimWorld, so the loop runs no matter what covers the window.
        private static void DisableAppNap()
        {
            IntPtr nsProcessInfoClass = objc_getClass("NSProcessInfo");
            if (nsProcessInfoClass == IntPtr.Zero)
            {
                throw new InvalidOperationException("NSProcessInfo was not found; App Nap cannot be disabled");
            }
            IntPtr processInfo = objc_msgSend(nsProcessInfoClass, sel_registerName("processInfo"));
            if (processInfo == IntPtr.Zero)
            {
                throw new InvalidOperationException("NSProcessInfo.processInfo was null; App Nap cannot be disabled");
            }
            IntPtr nsStringClass = objc_getClass("NSString");
            IntPtr reason = objc_msgSend_text(nsStringClass, sel_registerName("stringWithUTF8String:"),
                "AgentBridge keeps the game loop running for tool calls");
            IntPtr activity = objc_msgSend_options_reason(processInfo,
                sel_registerName("beginActivityWithOptions:reason:"), NSActivityUserInitiatedAllowingIdleSystemSleep, reason);
            if (activity == IntPtr.Zero)
            {
                throw new InvalidOperationException("beginActivityWithOptions returned null; App Nap cannot be disabled");
            }
            UnityEngine.Application.runInBackground = true;
            Log("App Nap disabled for this process; runInBackground on");
        }

        // The frame drain runs on RimWorld's per-frame Root.Update, which fires
        // at the main menu and in game alike and cannot be lost across load
        // transitions the way a GameObject Update can. A failure to patch must
        // throw here: a bridge that accepts calls and never answers them is
        // worse than a bridge that never starts.
        private static void PatchFrameDrain()
        {
            var harmony = new HarmonyLib.Harmony("rimworldagent.agentbridge");
            System.Reflection.MethodInfo? update = typeof(Verse.Root).GetMethod(
                "Update",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null);
            if (update == null)
            {
                throw new InvalidOperationException("Verse.Root.Update was not found; the frame drain has no hook to patch");
            }
            harmony.Patch(update, postfix: new HarmonyLib.HarmonyMethod(typeof(AgentBridgeMod).GetMethod(nameof(DrainFrame),
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)));
            Log("frame drain patched onto Verse.Root.Update");
        }

        private static void DrainFrame()
        {
            Queue.RunWaiting(TimeSpan.FromMilliseconds(20), crash => Log("a call crashed: " + crash));
            Verse.Game? game = Current.Game;
            if (game != null && game.GetComponent<TickWatcher>() == null)
            {
                game.components.Add(new TickWatcher(game));
                Log("TickWatcher added to the loaded game");
            }
        }
    }
}
