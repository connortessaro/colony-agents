using System;
using System.Collections.Generic;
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
                return;
            }

            var pumpObject = new UnityEngine.GameObject("AgentBridgePump");
            UnityEngine.Object.DontDestroyOnLoad(pumpObject);
            pumpObject.AddComponent<Pump>().Queue = queue;

            LongEventHandler.ExecuteWhenFinished(AddTickWatcherOnce);
        }

        // Adds one TickWatcher per loaded game. Called again after every save
        // load and world change, so each Game carries its own watcher.
        private static void AddTickWatcherOnce()
        {
            Verse.Game game = Current.Game;
            if (game == null)
            {
                return;
            }
            if (game.GetComponent<TickWatcher>() != null)
            {
                return;
            }
            var watcher = new TickWatcher(game);
            game.components.Add(watcher);
            Log("TickWatcher added to the loaded game");
        }
    }
}
