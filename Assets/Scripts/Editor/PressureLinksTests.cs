using System.Collections.Generic;
using NUnit.Framework;

public class PressureLinksTests
{
    const int Exit = 0, Left = 1, Right = 2, Snow = 3, Crate = 4;
    List<PlacedPiece> pieces;
    PieceSync[] states;
    bool gateReady;
    bool crateAvailable;
    PressureLinks links;

    [SetUp]
    public void SetUp()
    {
        pieces = new List<PlacedPiece>
        {
            new PlacedPiece { kind = PieceKind.Gate, x = 5, y = 1, connectionId = "Stall", stayOpenAfterCrossing = true },
            new PlacedPiece { kind = PieceKind.PressurePlate, x = 3, y = 4, connectionId = "stall",
                plateWeights = PlateWeight.Present | PlateWeight.LooseItems },
            new PlacedPiece { kind = PieceKind.PressurePlate, x = 7, y = 4, connectionId = " Stall ",
                plateWeights = PlateWeight.FallenObstacles },
            new PlacedPiece { kind = PieceKind.FutureFall, x = 7, y = 4 },
            new PlacedPiece { kind = PieceKind.LostItem, look = PieceKind.Crate }
        };
        states = new PieceSync[pieces.Count];
        states[Crate] = new PieceSync { flags = PieceFlags.Materialized, x = 3.5f, y = 4.5f };
        gateReady = true;
        crateAvailable = true;
        links = new PressureLinks(pieces, i => states[i], (i, state) => states[i] = state,
            i => i == Exit ? gateReady : crateAvailable);
    }

    bool Tick(float x = 5.5f, float y = 3.5f, bool reset = false)
    {
        links.Evaluate(x, y, 0.28f, reset);
        return (states[Exit].flags & PieceFlags.LinkOpen) != 0;
    }

    [Test]
    public void OnlyAvailableGroundedItemsAndFallenSnowCount()
    {
        Assert.IsFalse(Tick());
        states[Snow].flags = PieceFlags.Triggered;
        Assert.IsTrue(Tick());
        states[Snow].flags |= PieceFlags.Open;
        Assert.IsFalse(Tick());
        states[Snow].flags = PieceFlags.Triggered | PieceFlags.Moved;
        states[Crate].flags |= PieceFlags.Carried;
        Assert.IsFalse(Tick());
        Assert.IsTrue(Tick(3.5f, 4.5f));
        states[Crate].flags = PieceFlags.Materialized;
        crateAvailable = false;
        Assert.IsFalse(Tick());
    }

    [Test]
    public void LatchSurvivesLeavingAndRebuildingFromSavedFlags()
    {
        pieces[Left].latchPlate = true;
        pieces[Exit].anyPlate = true;
        Assert.IsTrue(Tick());
        states[Crate].flags = 0;
        links = new PressureLinks(pieces, i => states[i], (i, state) => states[i] = state, i => true);
        Assert.IsTrue(Tick(reset: true));
    }

    [Test]
    public void OnlyAFullCrossingLocksTheExitOpen()
    {
        states[Snow].flags = PieceFlags.Triggered;
        Assert.IsTrue(Tick());
        Tick(y: 1.5f);
        states[Crate].flags = 0;
        Assert.IsTrue(Tick(y: 1.5f));
        Assert.IsFalse(Tick());
        states[Crate].flags = PieceFlags.Materialized;
        Tick();
        Tick(y: 1.5f);
        Tick(y: 0.5f);
        states[Snow].flags = 0;
        Assert.IsTrue(Tick(reset: true));
    }

    [Test]
    public void PlateCanReopenASpentPassageWithoutUsingPastsTimer()
    {
        pieces[Exit].kind = PieceKind.FallenObstacle;
        pieces[Exit].anyPlate = true;
        states[Exit].flags = PieceFlags.Moved;
        Assert.IsTrue(Tick());
        Assert.IsTrue(PieceRules.PassageOpen(pieces[Exit].kind, states[Exit].flags));
        Assert.IsFalse(PieceRules.CanPastWind(pieces[Exit].kind, states[Exit].flags));
        states[Crate].flags = 0;
        Assert.IsFalse(Tick());
        Assert.AreEqual(PieceFlags.Moved, states[Exit].flags);
    }

    [Test]
    public void ReversedSignalStillNeedsTaskAndValidInputs()
    {
        pieces[Exit].closeWhenPressed = true;
        gateReady = false;
        Assert.IsFalse(Tick());
        gateReady = true;
        Assert.IsTrue(Tick());
        states[Snow].flags = PieceFlags.Triggered;
        Assert.IsFalse(Tick());
        Assert.IsFalse(PressureLinks.SignalOpens(pieces[Exit], 0, 0));
    }
}
