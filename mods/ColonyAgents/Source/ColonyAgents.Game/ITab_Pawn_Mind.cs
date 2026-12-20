using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ColonyAgents.Game
{
    public class ITab_Pawn_Mind : ITab
    {
        private const float Margin = 12f;
        private const float CloseButtonClearance = 18f;
        private const float RowGap = 8f;
        private const float ResumeButtonWidth = 140f;
        private const float ResumeButtonHeight = 30f;
        private const float PreferredWidth = 480f;
        private const float PreferredHeight = 520f;
        private const float TabStripHeight = 30f;
        private static readonly Color Quiet = ColoredText.SubtleGrayColor;
        private static readonly Color Refusal = ColorLibrary.RedReadable;

        private Vector2 scroll;
        private float contentHeight;

        public ITab_Pawn_Mind()
        {
            size = new Vector2(PreferredWidth, PreferredHeight);
            labelKey = "ColonyAgentsTabMind";
        }

        protected override void UpdateSize()
        {
            size = new Vector2(PreferredWidth, Mathf.Min(PreferredHeight, PaneTopY - TabStripHeight));
        }

        public override bool IsVisible => SelPawn is { IsFreeColonist: true };

        protected override void FillTab()
        {
            Pawn? pawn = SelPawn;
            MindsComponent? minds = Current.Game?.GetComponent<MindsComponent>();
            if (pawn == null || minds == null)
                return;
            Mind? mind = minds.KnownMind(pawn);
            Rect inner = new Rect(0f, CloseButtonClearance, size.x, size.y - CloseButtonClearance).ContractedBy(Margin);
            Widgets.BeginGroup(inner);
            FillInner(inner.width, inner.height, pawn, minds, mind);
            Widgets.EndGroup();
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
        }

        private void FillInner(float width, float height, Pawn pawn, MindsComponent minds, Mind? mind)
        {
            Text.Font = GameFont.Small;
            float statusBottom = DrawStatus(0f, 0f, width, pawn, minds, mind) + RowGap;
            Rect outRect = new Rect(0f, statusBottom, width, height - statusBottom);
            float viewWidth = width - GenUI.ScrollBarWidth - 4f;
            Rect viewRect = new Rect(0f, 0f, viewWidth, Math.Max(contentHeight, outRect.height));
            Widgets.BeginScrollView(outRect, ref scroll, viewRect);
            contentHeight = DrawMemory(viewWidth, pawn, mind);
            Widgets.EndScrollView();
        }

        private static float DrawMemory(float width, Pawn pawn, Mind? mind)
        {
            float y = 0f;
            Widgets.ListSeparator(ref y, width, "Last thought");
            y = Paragraph(0f, y, width, mind?.Thoughts.All.LastOrDefault() is string thought && thought.Length > 0 ? thought : "No thought yet.", mind?.Thoughts.All.Count > 0 ? Color.white : Quiet);

            Widgets.ListSeparator(ref y, width, "Plan note");
            y = Paragraph(0f, y, width, mind != null && mind.PlanNote.Length > 0 ? mind.PlanNote : "No plan yet.", mind != null && mind.PlanNote.Length > 0 ? Color.white : Quiet);

            Widgets.ListSeparator(ref y, width, "Heard lately");
            IReadOnlyList<HeardWord> heard = mind?.HeardLately.All ?? Array.Empty<HeardWord>();
            if (heard.Count == 0)
                y = Paragraph(0f, y, width, "Nothing heard yet.", Quiet);
            foreach (HeardWord word in heard.Reverse())
                y = Paragraph(0f, y, width, word.Speaker + ": " + word.Text, Color.white);

            Widgets.ListSeparator(ref y, width, "Decisions, newest first");
            return DrawDecisions(y, width, pawn, mind);
        }

        private static float DrawStatus(float x, float y, float width, Pawn pawn, MindsComponent minds, Mind? mind)
        {
            string name = pawn.Name.ToStringShort;
            if (!ColonyAgentsMod.Settings.PawnMindsPlay)
                return Paragraph(x, y, width, "AI minds are off. Turn on Let AI minds play the colonists in Options, Mod settings, Colony Agents.", Quiet);
            if (minds.StoppedBecause.Length > 0)
            {
                y = Paragraph(x, y, width, "AI minds stopped in this game: " + minds.StoppedBecause, Refusal);
                if (Widgets.ButtonText(new Rect(x, y + 4f, ResumeButtonWidth, ResumeButtonHeight), "Resume minds"))
                    minds.ResumeInThisGame();
                return y + ResumeButtonHeight + RowGap;
            }
            if (Hands.CannotActNow(pawn) is JobRefused cannotAct)
                return Paragraph(x, y, width, name + "'s mind waits: " + cannotAct.Reason + ".", Quiet);
            if (!pawn.Awake())
                return Paragraph(x, y, width, name + "'s mind waits: " + name + " is asleep.", Quiet);
            if (mind == null)
                return Paragraph(x, y, width, name + "'s mind starts when the game runs.", Quiet);
            Job? playerOrder = PlayerOrderWatcher.Waiting(pawn, mind.JobOrderedByMindId);
            if (playerOrder != null)
                return Paragraph(x, y, width, "Following the player's order: " + PlayerOrderWatcher.Describe(pawn, playerOrder) + ". The mind waits until it ends.", Color.white);
            if (minds.AsksTheModelFor(pawn))
                return Paragraph(x, y, width, "Asking the model what to do next\u2026", Color.white);
            return Paragraph(x, y, width, "Next turn in about " + SecondsUntilWake(mind) + " seconds, or sooner if something happens.", Quiet);
        }

        private static int SecondsUntilWake(Mind mind)
        {
            int gameSeconds = (mind.NextWakeTick - Find.TickManager.TicksGame) / 60;
            int realSeconds = (int)((mind.NextWakeRealMilliseconds - Environment.TickCount64) / 1000L);
            return Math.Max(0, Math.Max(gameSeconds, realSeconds));
        }

        private static float DrawDecisions(float y, float width, Pawn pawn, Mind? mind)
        {
            IReadOnlyList<ShownDecision> decisions = mind?.Shown.NewestFirst ?? Array.Empty<ShownDecision>();
            if (decisions.Count == 0)
                return Paragraph(0f, y, width, "No decisions yet. " + pawn.Name.ToStringShort + "'s mind asks the model when something happens to them, and every 10 to 30 seconds.", Quiet);
            foreach (ShownDecision decision in decisions)
            {
                y = DrawDecision(y, width, decision, pawn);
                Widgets.DrawLineHorizontal(0f, y + RowGap / 2f, width, Widgets.SeparatorLineColor);
                y += RowGap;
            }
            return y;
        }

        private static float DrawDecision(float y, float width, ShownDecision decision, Pawn pawn)
        {
            string when = WhenText(decision.Tick, pawn);
            string action = decision.Action.Length > 0 ? decision.Action : "no action";
            y = Paragraph(0f, y, width, when + "   " + action, ColoredText.DateTimeColor);
            string result = decision.Ending.Length > 0 ? decision.Result + ". Outcome: " + decision.Ending : decision.Result;
            y = Paragraph(0f, y, width, result, ResultColor(decision.Result));
            if (decision.Thought.Length > 0)
                y = Paragraph(0f, y, width, "\u201c" + decision.Thought + "\u201d", Quiet);
            return y;
        }

        private static Color ResultColor(string result)
        {
            if (result.StartsWith(ActionText.RefusedPrefix, StringComparison.Ordinal))
                return Refusal;
            return result.StartsWith(ActionText.DonePrefix, StringComparison.Ordinal) ? Color.white : Quiet;
        }

        private static string WhenText(int tick, Pawn pawn)
        {
            long absoluteTick = Find.TickManager.gameStartAbsTick + tick;
            float longitude = pawn.Tile >= 0 ? Find.WorldGrid.LongLatOf(pawn.Tile).x : 0f;
            return "Day " + GameTime.DayNumber(tick) + ", " + GenDate.HourOfDay(absoluteTick, longitude) + "h";
        }

        private static float Paragraph(float x, float y, float width, string text, Color color)
        {
            float height = Text.CalcHeight(text, width);
            GUI.color = color;
            Widgets.Label(new Rect(x, y, width, height), text);
            GUI.color = Color.white;
            return y + height;
        }
    }
}
