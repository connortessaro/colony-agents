using ColonyAgents.Core;
using UnityEngine;
using Verse;

namespace ColonyAgents.Game
{
    public class OverseerStrip : Window
    {
        public const string PlayButton = "Play";
        public const string TakeControlButton = "Take control";
        private const float Width = 460f;
        private const float Height = 36f;
        private const float ButtonWidth = 110f;

        public OverseerStrip()
        {
            layer = WindowLayer.GameUI;
            closeOnAccept = false;
            closeOnCancel = false;
            preventCameraMotion = false;
            focusWhenOpened = false;
            drawShadow = false;
            drawInScreenshotMode = false;
        }

        public override Vector2 InitialSize => new Vector2(Width, Height);

        protected override float Margin => 4f;

        protected override void SetInitialSizeAndPosition()
        {
            windowRect = new Rect((UI.screenWidth - Width) / 2f, 0f, Width, Height);
        }

        public override void DoWindowContents(Rect inRect)
        {
            OverseerComponent? overseer = Current.Game?.GetComponent<OverseerComponent>();
            if (overseer == null)
                return;
            StatusView status = overseer.Status();
            Rect buttonRect = new Rect(inRect.xMax - ButtonWidth, inRect.y, ButtonWidth, inRect.height);
            Rect textRect = new Rect(inRect.x + 4f, inRect.y, inRect.width - ButtonWidth - 8f, inRect.height);
            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(textRect, StatusLine(status).Truncate(textRect.width));
            Text.Anchor = TextAnchor.UpperLeft;
            if (status.Reason.Length > 0)
                TooltipHandler.TipRegion(textRect, "Overseer stopped: " + status.Reason);
            if (Widgets.ButtonText(buttonRect, overseer.Plays ? TakeControlButton : PlayButton))
            {
                if (overseer.Plays)
                    overseer.TakeControl();
                else
                    overseer.PressPlay();
            }
        }

        private static string StatusLine(StatusView status)
        {
            return status.Kind switch
            {
                StatusKind.Stopped => "Overseer stopped: " + status.Reason,
                StatusKind.Thinking => "Overseer plays: thinking",
                StatusKind.Retrying => "Overseer plays: cannot reach the model, trying again in " + status.Number + " s",
                StatusKind.Waiting => "Overseer plays: next look in " + status.Number + " h",
                _ => "Overseer is off: you play",
            };
        }
    }
}
