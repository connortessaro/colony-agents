using AgentBridge.Core;
using Xunit;

public class JobTargetTests
{
    private static JobTargetSeen ThingAt(string id, int x, int z) => new JobTargetSeen { ThingId = id, Cell = new Cell(x, z) };

    private static JobTargetSeen BareCell(int x, int z) => new JobTargetSeen { Cell = new Cell(x, z) };

    private static readonly JobTargetSeen Empty = new JobTargetSeen();

    [Fact]
    public void AHaulReplyNamesTheItemAndTheStockpileCell()
    {
        JobSeen job = JobTargets.Read("HaulToCell", ThingAt("Steel1", 119, 108), BareCell(133, 115));

        Json after = OrderRules.Reply(new OrderDone { Action = "haul", Changed = true, JobAfter = job }).Get("after")!;

        Assert.Equal("Steel1", after.TextOrNull("targetId"));
        Assert.Equal(133, after.Get("targetCell")!.NumberOrNull("x"));
        Assert.Equal(115, after.Get("targetCell")!.NumberOrNull("z"));
    }

    [Fact]
    public void AHaulIntoAContainerNamesTheContainerCell()
    {
        JobSeen job = JobTargets.Read("HaulToContainer", ThingAt("Steel1", 119, 108), ThingAt("Shelf3", 130, 112));

        Assert.Equal("Steel1", job.TargetId);
        Assert.Equal(new Cell(130, 112), job.TargetCell);
    }

    [Fact]
    public void ARescueNamesThePatientAndTheBedCell()
    {
        JobSeen job = JobTargets.Read("Rescue", ThingAt("Human5", 10, 10), ThingAt("Bed7", 20, 21));

        Assert.Equal("Human5", job.TargetId);
        Assert.Equal(new Cell(20, 21), job.TargetCell);
    }

    [Fact]
    public void AGotoNamesItsDestinationAndNoThing()
    {
        JobSeen job = JobTargets.Read("Goto", BareCell(121, 108), Empty);

        Assert.Null(job.TargetId);
        Assert.Equal(new Cell(121, 108), job.TargetCell);
    }

    [Theory]
    [InlineData("AttackStatic")]
    [InlineData("AttackMelee")]
    [InlineData("Equip")]
    [InlineData("TendPatient")]
    public void AJobOnOneThingNamesThatThingAndItsCell(string jobDef)
    {
        JobSeen job = JobTargets.Read(jobDef, ThingAt("Human9", 30, 31), ThingAt("MedicineHerbal2", 29, 31));

        Assert.Equal("Human9", job.TargetId);
        Assert.Equal(new Cell(30, 31), job.TargetCell);
    }

    [Fact]
    public void AShotAtTheGroundNamesTheCellAndNoThing()
    {
        JobSeen job = JobTargets.Read("AttackStatic", BareCell(5, 6), Empty);

        Assert.Null(job.TargetId);
        Assert.Equal(new Cell(5, 6), job.TargetCell);
    }

    [Fact]
    public void AnUnlistedJobReadsTheFirstTarget()
    {
        JobSeen job = JobTargets.Read("Ingest", ThingAt("MealSimple5", 40, 41), BareCell(1, 1));

        Assert.Equal("MealSimple5", job.TargetId);
        Assert.Equal(new Cell(40, 41), job.TargetCell);
    }
}
