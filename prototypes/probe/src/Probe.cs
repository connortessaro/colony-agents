using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using RimWorld;
using UnityEngine;
using Verse;

namespace ColonyAgentsProbe
{
    public class ProbeSettings
    {
        public string BaseUrl = "https://api.openai.com/v1";
        public string ApiKey = "";
        public string Model = "gpt-4o-mini";

        public static string Path_()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".colony-agents.conf");
        }

        public static ProbeSettings Read()
        {
            var settings = new ProbeSettings();
            if (!File.Exists(Path_())) return settings;
            foreach (string line in File.ReadAllLines(Path_()))
            {
                int split = line.IndexOf('=');
                if (split < 1) continue;
                string key = line.Substring(0, split).Trim();
                string value = line.Substring(split + 1).Trim();
                if (key == "baseUrl") settings.BaseUrl = value.TrimEnd('/');
                if (key == "apiKey") settings.ApiKey = value;
                if (key == "model") settings.Model = value;
            }
            return settings;
        }
    }

    public class ProbeCall
    {
        public volatile bool Done;
        public bool Logged;
        public string Summary = "";
        public long ElapsedMs;
        public readonly List<float> FrameMsDuring = new List<float>();
        public float BaselineMaxFrameMs;
        public float BaselineAverageFrameMs;
    }

    public static class ModelCaller
    {
        const string SystemPrompt = "You are a colonist in RimWorld. Reply in two short sentences: what you want to do next, and why.";

        public static void Start(ProbeSettings settings, string perception, ProbeCall call)
        {
            var thread = new Thread(() => Run(settings, perception, call));
            thread.IsBackground = true;
            thread.Start();
        }

        static void Run(ProbeSettings settings, string perception, ProbeCall call)
        {
            var timer = Stopwatch.StartNew();
            try
            {
                bool hasKey = settings.ApiKey.Length > 0;
                string url = hasKey ? settings.BaseUrl + "/chat/completions" : settings.BaseUrl + "/models";
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Timeout = 60000;
                request.ReadWriteTimeout = 60000;
                if (hasKey)
                {
                    request.Method = "POST";
                    request.ContentType = "application/json";
                    request.Headers["Authorization"] = "Bearer " + settings.ApiKey;
                    byte[] body = Encoding.UTF8.GetBytes(BuildBody(settings.Model, perception));
                    using (Stream stream = request.GetRequestStream()) stream.Write(body, 0, body.Length);
                }
                int status;
                string text;
                try
                {
                    using (var response = (HttpWebResponse)request.GetResponse())
                    {
                        status = (int)response.StatusCode;
                        text = new StreamReader(response.GetResponseStream()).ReadToEnd();
                    }
                }
                catch (WebException error) when (error.Response != null)
                {
                    var response = (HttpWebResponse)error.Response;
                    status = (int)response.StatusCode;
                    text = new StreamReader(response.GetResponseStream()).ReadToEnd();
                }
                call.Summary = "HTTP " + status + " from " + url + "\n" +
                    (hasKey ? ExtractReply(text) : "No key in " + ProbeSettings.Path_() + ", so this only proves HTTPS works. A 401 here is a pass.\n" + Shorten(text));
            }
            catch (Exception error)
            {
                call.Summary = "FAILED: " + error.GetType().Name + ": " + error.Message;
            }
            call.ElapsedMs = timer.ElapsedMilliseconds;
            call.Done = true;
        }

        static string Escape(string text)
        {
            return text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", "\\t");
        }

        static string BuildBody(string model, string perception)
        {
            return "{\"model\":\"" + Escape(model) + "\",\"max_tokens\":160,\"messages\":[" +
                "{\"role\":\"system\",\"content\":\"" + Escape(SystemPrompt) + "\"}," +
                "{\"role\":\"user\",\"content\":\"" + Escape(perception) + "\"}]}";
        }

        static string ExtractReply(string json)
        {
            Match match = Regex.Match(json, "\"content\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return match.Success ? Regex.Unescape(match.Groups[1].Value) : Shorten(json);
        }

        static string Shorten(string text)
        {
            return text.Length > 400 ? text.Substring(0, 400) + "..." : text;
        }
    }

    public static class PerceptionSample
    {
        public static Pawn PickColonist()
        {
            Pawn selected = Find.Selector.SingleSelectedThing as Pawn;
            if (selected != null && selected.IsColonist) return selected;
            return Find.CurrentMap == null ? null : Find.CurrentMap.mapPawns.FreeColonists.FirstOrDefault();
        }

        public static string Build(Pawn pawn)
        {
            var text = new StringBuilder();
            text.AppendLine("You are " + pawn.Name.ToStringShort + ", age " + pawn.ageTracker.AgeBiologicalYears + ", standing at cell (" + pawn.Position.x + "," + pawn.Position.z + ").");
            text.AppendLine("You are now: " + (pawn.CurJob != null && pawn.jobs.curDriver != null ? pawn.jobs.curDriver.GetReport() : "doing nothing"));
            text.AppendLine("Needs:");
            foreach (Need need in pawn.needs.AllNeeds)
                text.AppendLine("  " + need.LabelCap + " " + (need.CurLevelPercentage * 100f).ToString("0") + "%");
            text.AppendLine("Health:");
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
                text.AppendLine("  " + hediff.LabelCap + " on " + (hediff.Part != null ? hediff.Part.Label : "whole body"));
            text.AppendLine("Skills:");
            foreach (SkillRecord skill in pawn.skills.skills)
                text.AppendLine("  " + skill.def.LabelCap + " " + skill.Level);
            text.AppendLine("Traits:");
            foreach (Trait trait in pawn.story.traits.allTraits)
                text.AppendLine("  " + trait.LabelCap);
            if (pawn.needs.mood != null)
            {
                text.AppendLine("Thoughts:");
                foreach (Thought_Memory memory in pawn.needs.mood.thoughts.memories.Memories)
                    text.AppendLine("  " + memory.LabelCap + " (" + memory.MoodOffset().ToString("+0;-0") + ")");
            }
            return text.ToString();
        }
    }

    public class ProbeComponent : GameComponent
    {
        readonly float[] recentFrameMs = new float[300];
        int frameCount;
        ProbeCall call;

        public ProbeComponent(Game game)
        {
        }

        public override void GameComponentUpdate()
        {
            float frameMs = Time.unscaledDeltaTime * 1000f;
            if (call != null && !call.Done)
            {
                call.FrameMsDuring.Add(frameMs);
                return;
            }
            if (call != null && call.Done && !call.Logged)
            {
                call.Logged = true;
                File.AppendAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "colony-agents-probe.log"),
                    DateTime.Now.ToString("s") + "\n" + ProbeWindow.ReportText(call) + "\n\n");
            }
            recentFrameMs[frameCount % recentFrameMs.Length] = frameMs;
            frameCount++;
        }

        public override void GameComponentOnGUI()
        {
            Event current = Event.current;
            if (current.type == EventType.KeyDown && current.control && current.shift && current.keyCode == KeyCode.M)
            {
                current.Use();
                Trigger();
            }
        }

        void Trigger()
        {
            if (call != null && !call.Done) return;
            Pawn pawn = PerceptionSample.PickColonist();
            if (pawn == null)
            {
                Messages.Message("Probe: no colonist to ask for", MessageTypeDefOf.RejectInput, false);
                return;
            }
            string perception = PerceptionSample.Build(pawn);
            int filled = Math.Min(frameCount, recentFrameMs.Length);
            call = new ProbeCall();
            call.BaselineMaxFrameMs = recentFrameMs.Take(filled).DefaultIfEmpty(0f).Max();
            call.BaselineAverageFrameMs = recentFrameMs.Take(filled).DefaultIfEmpty(0f).Average();
            ModelCaller.Start(ProbeSettings.Read(), perception, call);
            Find.WindowStack.Add(new ProbeWindow(pawn.Name.ToStringShort, perception, call));
        }
    }

    public class ProbeWindow : Window
    {
        readonly string colonistName;
        readonly string perception;
        readonly ProbeCall call;
        readonly Stopwatch clock = Stopwatch.StartNew();
        Vector2 scroll;

        public ProbeWindow(string colonistName, string perception, ProbeCall call)
        {
            this.colonistName = colonistName;
            this.perception = perception;
            this.call = call;
            doCloseX = true;
            draggable = true;
            resizeable = true;
            absorbInputAroundWindow = false;
            closeOnClickedOutside = false;
            preventCameraMotion = false;
        }

        public override Vector2 InitialSize
        {
            get { return new Vector2(680f, 600f); }
        }

        public static string ReportText(ProbeCall call)
        {
            float maxDuring = call.FrameMsDuring.Count == 0 ? 0f : call.FrameMsDuring.Max();
            float averageDuring = call.FrameMsDuring.Count == 0 ? 0f : call.FrameMsDuring.Average();
            return call.Summary + "\n\nLatency: " + call.ElapsedMs + " ms" +
                "\nFrames during the call: " + call.FrameMsDuring.Count +
                "\nFrame time during the call: average " + averageDuring.ToString("0.0") + " ms, worst " + maxDuring.ToString("0.0") + " ms" +
                "\nFrame time before the call: average " + call.BaselineAverageFrameMs.ToString("0.0") + " ms, worst " + call.BaselineMaxFrameMs.ToString("0.0") + " ms";
        }

        public override void DoWindowContents(Rect inRect)
        {
            string report = call.Done ? ReportText(call) : "Waiting for the model... " + clock.ElapsedMilliseconds + " ms (the game keeps running)";
            string body = "Colonist: " + colonistName + "\n\n" + report + "\n\n--- perception sent ---\n" + perception;
            float width = inRect.width - 20f;
            var view = new Rect(0f, 0f, width, Text.CalcHeight(body, width) + 10f);
            Widgets.BeginScrollView(inRect, ref scroll, view);
            Widgets.Label(view, body);
            Widgets.EndScrollView();
        }
    }
}
