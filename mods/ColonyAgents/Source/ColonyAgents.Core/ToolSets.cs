namespace ColonyAgents.Core
{
    public static class ToolSets
    {
        public static readonly ToolSet Pawn = new ToolSet(new[]
        {
            EatTool.Definition,
            RestTool.Definition,
            FleeTool.Definition,
            TakeShelterTool.Definition,
            AttackTool.Definition,
            UndraftTool.Definition,
            SayTool.Definition,
            TellOverseerTool.Definition,
            EquipTool.Definition,
            WearTool.Definition,
            KeepGoingTool.Definition,
        });

        public static readonly ToolSet Overseer = new ToolSet(new[]
        {
            ZoneTool.Definition,
            AcceptTool.Definition,
            StockpilePriorityTool.Definition,
            ShrinkZoneTool.Definition,
            DeleteZoneTool.Definition,
            UnforbidTool.Definition,
            StartFarmTool.Definition,
            BuildTool.Definition,
            BuildRoomTool.Definition,
            BuildRoomRowTool.Definition,
            LayFloorTool.Definition,
            InstallTool.Definition,
            ConnectPowerTool.Definition,
            DesignateTool.Definition,
            DeconstructTool.Definition,
            CancelTool.Definition,
            UnmarkTool.Definition,
            BillTool.Definition,
            SetWorkTool.Definition,
            MedicalBedTool.Definition,
            PrisonBedTool.Definition,
            CaptureTool.Definition,
            PrisonerInteractionTool.Definition,
            TameTool.Definition,
            SlaughterTool.Definition,
            ReleaseAnimalTool.Definition,
            BuildPenTool.Definition,
            ResearchTool.Definition,
            ScheduleTool.Definition,
            AllowedAreaTool.Definition,
            RestrictTool.Definition,
            DeleteAreaTool.Definition,
            DefendTool.Definition,
            MoveTool.Definition,
            StandDownTool.Definition,
            RescueTool.Definition,
            TendTool.Definition,
            ArmTool.Definition,
            DressTool.Definition,
            ApparelPolicyTool.Definition,
            TradeTool.Definition,
            AnswerEventTool.Definition,
            TellTool.Definition,
            SetGoalTool.Definition,
            CloseGoalTool.Definition,
            WaitTool.Definition,
        }, offersPlan: false);

        private static readonly ToolSet OverseerWithoutPawnMinds = Overseer.Without(TellTool.Definition.Name);

        public static ToolSet ForOverseer(bool pawnMindsPlay)
        {
            return pawnMindsPlay ? Overseer : OverseerWithoutPawnMinds;
        }
    }
}
