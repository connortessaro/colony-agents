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
            TakeCoverAtTool.Definition,
            RetreatToTool.Definition,
            UndraftTool.Definition,
            RescueTool.Definition,
            TendTool.Definition,
            FightFireTool.Definition,
            SayTool.Definition,
            EquipTool.Definition,
            WearTool.Definition,
            SetWorkPriorityTool.Definition,
            SetScheduleTool.Definition,
            PlaceZoneTool.Definition,
            BuildTool.Definition,
            BuildRoomTool.Definition,
            PlaceHeaterTool.Definition,
            AddBillTool.Definition,
            StartResearchTool.Definition,
            KeepGoingTool.Definition,
        });
    }
}
