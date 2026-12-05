using System;
using System.Collections.Generic;
using System.Linq;
using ColonyAgents.Core;
using Verse;

namespace ColonyAgents.Game
{
    public static class OverseerOrders
    {
        public static ActionResult Order(Map map, List<Pawn> colonists, ColonistAction action)
        {
            return action switch
            {
                PlaceZone zone => ByFirstAbleColonist(colonists, actor => Placing.MakeZone(actor, zone)),
                SetAccepts accepts => Stockpiles.Accept(map, accepts),
                SetStockpilePriority priority => Stockpiles.SetPriority(map, priority),
                ShrinkZone shrink => ZoneChanges.Shrink(map, shrink),
                DeleteZone delete => ZoneChanges.Delete(map, delete),
                Unforbid unforbid => Allowing.Unforbid(map, unforbid),
                StartFarm => Farming.StartFarmNear(map, OverseerComponent.Center(colonists)),
                PlaceBuilding building => ByFirstAbleColonist(colonists, actor => Placing.Build(actor, building)),
                PlaceRoom room => RoomPlacing.Build(map, room),
                PlaceRoomRow row => RoomPlacing.BuildRow(map, row),
                LayFloor floor => Flooring.Lay(map, floor),
                InstallItem install => Installing.Install(map, install),
                ConnectPower connect => PowerLines.Connect(map, connect),
                Designate designate => ByFirstAbleColonist(colonists, actor => Designations.Mark(actor, designate)),
                HuntAnimals hunt => Hunting.Mark(map, colonists, hunt),
                DeconstructBuildings deconstruct => Undoing.MarkToDeconstruct(map, deconstruct),
                CancelPlans cancel => Undoing.Cancel(map, cancel),
                Unmark unmark => Undoing.RemoveMarks(map, unmark),
                QueueBill bill => ByFirstAbleColonist(colonists, actor => Bills.Queue(actor, bill)),
                StopBill stop => Bills.Stop(map, OverseerComponent.Center(colonists), stop),
                SetColonistWork setWork => SetWork(colonists, setWork),
                MarkMedicalBed bed => MedicalCare.MarkMedicalBed(map, bed),
                MarkPrisonBed prisonBed => Prisons.MarkPrisonBed(map, prisonBed),
                CapturePawn capture => Prisons.Capture(map, colonists, capture),
                SetPrisonerInteraction interaction => Prisons.SetInteraction(map, colonists, interaction),
                TameAnimal tame => Animals.Tame(map, colonists, tame),
                SlaughterAnimals slaughter => Animals.Slaughter(map, colonists, slaughter),
                ReleaseAnimal release => Animals.Release(map, colonists, release),
                PlacePen pen => PenPlacing.Build(map, pen),
                StartResearch research => Researching.Start(map, colonists, research),
                SetSchedule schedule => Routines.SetSchedule(colonists, schedule),
                AddToAllowedArea addToArea => Routines.AddToArea(map, addToArea),
                RestrictColonist restrict => Routines.Restrict(map, colonists, restrict),
                DeleteArea deleteArea => Undoing.DeleteArea(map, colonists, deleteArea),
                DefendCell defend => Defense.Defend(map, colonists, defend, Defenders()),
                MoveColonist move => Moving.Move(map, colonists, move, Defenders()),
                StandDown standDown when standDown.Colonist.Length > 0 => Moving.StandDownOne(colonists, standDown.Colonist, Defenders()),
                StandDown => Defense.StandDown(map, Defenders()),
                RescueColonist rescue => Caring.Rescue(colonists, rescue),
                TendColonist tend => Caring.Tend(colonists, tend),
                ArmColonist arm => Arming.Arm(colonists, arm),
                DressColonist dress => Clothing.Dress(colonists, dress),
                ChangeApparelPolicy policy => Clothing.ChangePolicy(policy),
                TradeGoods trade => Trading.Trade(map, colonists, trade),
                AnswerEvent answer => ChoiceLetters.Answer(answer),
                TellColonists tell => Telling.Tell(colonists, tell),
                SetGoal goal => Overseer().ChangeGoals(goal),
                CloseGoal goal => Overseer().ChangeGoals(goal),
                Wait => new Done("no new orders"),
                _ => NoHandler(action),
            };
        }

        private static ActionResult NoHandler(ColonistAction action)
        {
            Log.Error("[ColonyAgents] the overseer has no handler for " + action.GetType().Name);
            return new Refused("the overseer cannot order " + action.Line);
        }

        private static HashSet<int> Defenders()
        {
            return Current.Game.GetComponent<OverseerComponent>().Defenders;
        }

        private static OverseerComponent Overseer()
        {
            return Current.Game.GetComponent<OverseerComponent>();
        }

        private static ActionResult SetWork(List<Pawn> colonists, SetColonistWork setWork)
        {
            Pawn? colonist = Colonists.Named(colonists, setWork.Colonist);
            if (colonist == null)
                return Colonists.NoneNamed(colonists, setWork.Colonist);
            return WorkSettings.SetPriority(colonist, setWork.WorkType, setWork.Priority);
        }

        private static ActionResult ByFirstAbleColonist(List<Pawn> colonists, Func<Pawn, ActionResult> order)
        {
            ActionResult? firstRefusal = null;
            foreach (Pawn actor in colonists.Where(each => Hands.CannotActNow(each) == null))
            {
                ActionResult result = order(actor);
                if (result is Done)
                    return result;
                firstRefusal ??= result;
            }
            return firstRefusal ?? new Refused("no colonist can act now");
        }
    }
}
