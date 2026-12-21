using System;
using System.Linq;
using Xunit;

public class SnapshotTests {
    [Fact]
    public void NewPlayer_WithoutMap_GetsNothing() {
        var logic = new ServerLogic(new Random(1));
        var outbox = new FakeOutbox();

        logic.OnPlayerConnected(3, outbox);

        Assert.Empty(outbox.broadcasts);
        Assert.Empty(outbox.direct);
    }

    [Fact]
    public void NewPlayer_GetsMapAndCurrentUnits_OnlyHim() {
        var g = new Game(8, 6);
        NetUnit a = g.Start(0, 2, 2);
        NetUnit b = g.Start(1, 3, 2);
        g.Attack(0, a, b); // b: 75 hp
        var joiner = new FakeOutbox();

        g.logic.OnPlayerConnected(5, joiner);

        Assert.Empty(joiner.broadcasts);
        Assert.All(joiner.direct, d => Assert.Equal(5, d.Key));

        NetType[] types = joiner.direct.Select(d => d.Value.header.type).ToArray();
        Assert.Equal(new[] { NetType.MapCreated, NetType.UnitSpawned, NetType.UnitSpawned }, types);

        LocalMap map = joiner.direct[0].Value.Read<MapPayload>().map;
        Assert.Equal(8, map.w);
        Assert.Equal(6, map.h);

        var units = joiner.direct.Skip(1).Select(d => d.Value.Read<NetUnit>()).ToList();
        Assert.Equal(new[] { a.unitId, b.unitId }, units.Select(u => u.unitId).ToArray());
        Assert.Equal(75, units[1].curHealth);
    }

    [Fact]
    public void Snapshot_DoesNotContainDeadUnits() {
        var g = new Game();
        NetUnit a = g.Start(0, 2, 2);
        NetUnit b = g.Start(1, 3, 2);
        for (int i = 0; i < 4; i++) g.Attack(0, a, b); // b is dead
        var joiner = new FakeOutbox();

        g.logic.OnPlayerConnected(7, joiner);

        var ids = joiner.direct.Skip(1).Select(d => d.Value.Read<NetUnit>().unitId).ToArray();
        Assert.Equal(new[] { a.unitId }, ids);
    }

    [Fact]
    public void Joiner_CanGetStartUnit_AfterTheSnapshot() {
        var g = new Game();
        g.Start(0, 2, 2);

        g.logic.OnPlayerConnected(1, new FakeOutbox());
        NetUnit joinerUnit = g.Start(1, 6, 6);

        Assert.NotNull(joinerUnit);
        Assert.Equal(2, g.World.Units.Count());
    }

    [Fact]
    public void StartUnit_OnlyOncePerPlayer_SecondRequestIsIgnored() {
        var g = new Game();

        g.Start(0, 1, 1);
        g.Start(0, 4, 4); // e.g. a returning player: the client asks again

        Assert.Single(g.World.Units);
        Assert.Single(g.outbox.Broadcasts(NetType.UnitSpawned));
        Assert.Equal(0, g.outbox.ErrorCount()); // not an error, just nothing to do
    }
}

public class ReconnectTests {
    [Fact]
    public void ReturningPlayer_GetsHisUnitsBack_AndNoSecondStartUnit() {
        var g = new Game();
        NetUnit a = g.Start(0, 2, 2);
        g.Place(UnitType.Fighter, 0, 3, 2);
        g.Start(1, 6, 6);

        // player 0 left and came back with the same id: the server does not remove anything
        var back = new FakeOutbox();
        g.logic.OnPlayerConnected(0, back);
        g.logic.ProcessRequest(0, NetMsg.Create(NetType.StartUnitRequest, new StartUnitPayload { x = 1, y = 1 }), back);

        var mine = back.direct.Skip(1).Select(d => d.Value.Read<NetUnit>()).Where(u => u.playerIdx == 0).ToList();
        Assert.Equal(2, mine.Count);
        Assert.Equal(3, g.World.Units.Count());      // nothing was added
        Assert.Equal(0, back.ErrorCount());
        Assert.Empty(back.broadcasts);
    }

    [Fact]
    public void ReturningPlayer_CanControlHisUnitsAgain() {
        var g = new Game();
        NetUnit a = g.Start(0, 2, 2);

        g.Use(0, a.unitId, AbilityId.Move, x: 3, y: 2); // same id after the reconnect

        Assert.Equal(3, a.x);
        Assert.Equal(0, g.outbox.ErrorCount());
    }

    [Fact]
    public void UnitsOfOfflinePlayer_StayOnTheMap() {
        var g = new Game();
        NetUnit a = g.Start(0, 2, 2);
        NetUnit b = g.Start(1, 3, 2);

        // player 0 is offline: nothing happens to his unit on the server, others can still interact with it
        g.Attack(1, b, a);

        Assert.Equal(75, a.curHealth);
        Assert.Same(a, g.World.UnitAt(2, 2));
    }
}

public class PlayerRegistryTests {
    [Fact]
    public void DifferentKeys_GetDifferentIds() {
        var r = new PlayerRegistry();
        bool back;

        Assert.Equal(0, r.Connect("10.0.0.1", out back));
        Assert.Equal(1, r.Connect("10.0.0.2", out back));
        Assert.False(back);
        Assert.Equal(2, r.Connect("10.0.0.3", out back));
    }

    [Fact]
    public void SameKey_AfterDisconnect_GetsTheSameId() {
        var r = new PlayerRegistry();
        bool back;
        r.Connect("host", out back);
        int phone = r.Connect("10.0.0.5", out back);
        Assert.False(back);

        r.Disconnect(phone);
        Assert.False(r.IsOnline(phone));

        int again = r.Connect("10.0.0.5", out back);
        Assert.Equal(phone, again);
        Assert.True(back);
        Assert.True(r.IsOnline(phone));
    }

    [Fact]
    public void SameKey_WhileOnline_IsAnotherPlayer_AndLaterBothComeBack() {
        var r = new PlayerRegistry();
        bool back;
        int first = r.Connect("pc", out back);
        int second = r.Connect("pc", out back); // e.g. the editor and a build on one PC

        Assert.NotEqual(first, second);
        Assert.False(back);

        r.Disconnect(first);
        r.Disconnect(second);

        Assert.Equal(first, r.Connect("pc", out back));
        Assert.Equal(second, r.Connect("pc", out back));
    }

    [Fact]
    public void UnknownKey_IsAlwaysANewPlayer() {
        var r = new PlayerRegistry();
        bool back;

        int a = r.Connect(null, out back);
        r.Disconnect(a);
        int b = r.Connect(null, out back);

        Assert.NotEqual(a, b);
        Assert.False(back);
    }

    [Fact]
    public void Disconnect_OfUnknownId_DoesNotThrow() {
        var r = new PlayerRegistry();
        r.Disconnect(42);
        Assert.False(r.IsOnline(42));
    }
}

public class FireflyTests {
    [Fact]
    public void Barracks_SpawnsFirefly() {
        var g = new Game();
        NetUnit rax = g.Place(UnitType.Barracks, 2, 3, 3);

        g.Use(2, rax.unitId, AbilityId.SpawnFirefly, x: 4, y: 3);

        NetUnit firefly = g.World.UnitAt(4, 3);
        Assert.NotNull(firefly);
        Assert.Equal(UnitType.Firefly, firefly.type);
        Assert.Equal(40, firefly.curHealth);
        Assert.Equal(2, firefly.playerIdx);
    }

    [Fact]
    public void Firefly_CanMove_ButNotAttack() {
        var g = new Game();
        NetUnit firefly = g.Place(UnitType.Firefly, 0, 2, 2);
        NetUnit enemy = g.Place(UnitType.Worker, 1, 5, 5);

        g.Use(0, firefly.unitId, AbilityId.Move, x: 3, y: 2);
        Assert.Equal(3, firefly.x);
        Assert.Equal(0, g.outbox.ErrorCount());

        g.Use(0, firefly.unitId, AbilityId.Attack, x: enemy.x, y: enemy.y);
        Assert.Equal(1, g.outbox.ErrorCount());
        Assert.Equal(100, enemy.curHealth);
    }

    [Fact]
    public void Firefly_SeesFurtherThanAnyOtherUnit() {
        UnitDef firefly = UnitDefs.Get(UnitType.Firefly);
        Assert.Equal(3f, firefly.visionRadius);

        foreach (UnitType type in Enum.GetValues(typeof(UnitType)).Cast<UnitType>().Where(t => t != UnitType.NULL && t != UnitType.Firefly))
            Assert.True(firefly.visionRadius > UnitDefs.Get(type).visionRadius, type.ToString());
    }

    [Fact]
    public void EveryUnit_HasPositiveVisionRadius() {
        foreach (UnitType type in Enum.GetValues(typeof(UnitType)).Cast<UnitType>().Where(t => t != UnitType.NULL))
            Assert.True(UnitDefs.Get(type).visionRadius > 0f, type.ToString());
    }
}