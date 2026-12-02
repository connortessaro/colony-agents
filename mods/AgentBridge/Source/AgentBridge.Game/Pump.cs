using System;
using System.Diagnostics;
using AgentBridge.Core;
using UnityEngine;

namespace AgentBridge.Game
{
    // Runs work items on the main game thread, at most 20 milliseconds per
    // frame. RimWorld objects may only be touched here, so every tool body
    // runs inside this drain.
    public class Pump : MonoBehaviour
    {
        public WorkQueue? Queue { get; set; }

        private static readonly TimeSpan FrameBudget = TimeSpan.FromMilliseconds(20);

        public void Update()
        {
            if (Queue == null)
            {
                return;
            }
            Queue.RunWaiting(FrameBudget, crash => AgentBridgeMod.Log("a call crashed: " + crash));
        }
    }
}
