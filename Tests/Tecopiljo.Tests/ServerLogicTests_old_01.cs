using System;
using System.Linq;
using Xunit;

public class MapTests {
    [Fact]
    public void MapInit_CreatesMapOnce() {
        var logic = new ServerLogic(new Random(1));
        var outbox = new FakeOutbox();

        logic.ProcessRequest(0, NetMsg.Create(NetType.MapInitRequest, new MapInitPayload { w = 10, h = 12 }), outbox);

        Assert.True(logic.world.HasMap);
        Assert.Single(outbox.Broadcasts(NetType.MapCreated));
        Assert.Equal(0, outbox.ErrorCount());

        logic.ProcessRequest(1, NetMsg.Create(NetType.MapInitRequest, new MapInitPayload { w = 10, h = 12 }), outbox);

        Assert.Single(outbox.Broadcasts(NetType.MapCreated)); // no second map
        Assert.NotNull(outbox.LastError(1));
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(10, 1)]
    [InlineData(129, 10)]
    [InlineData(10, 100000)]
    [InlineData(-5, 10)]
    public void MapInit_RejectsBadSize(int w, int h) {
        var logic = new ServerLogic(new Random(1));
        var outbox = new FakeOutbox();

        logic.ProcessRequest(0, NetMsg.Create(NetType.MapInitRequest, new MapInitPayload { w = w, h = h }), outbox);

        Assert.False(logic.world.HasMap);
        Assert.NotNull(outbox.LastError(0));
        Assert.Empty(outbox.broadcasts);
    }

    [Fact]
    public void Requests_WithoutMap_AreRejected() {
        var logic = new ServerLogic(new Random(1));
        var outbox = new FakeOutbox();

        logic.ProcessRequest(0, NetMsg.Create(NetType.StartUnitRequest, new StartUnitPayload { x = 1, y = 1 }), outbox);
        logic.ProcessRequest(0, NetMsg.Create(NetType.UseAbilityRequest, new UseAbilityPayload { unitId = 1, ability = AbilityId.Move }), outbox);

        Assert.Equal(2, outbox.ErrorCount());
        Assert.Empty(outbox.broadcasts);
    }

    [Fact]
    public void MapGenerator_SameSeed_SameMap() {
        var a = new ServerWorld().CreateMap(16, 16, new Random(42));
        var b = new ServerWorld().CreateMap(16, 16, new Random(42));

        for (int x = 0; x < 16; x++)
            for (int y = 0; y < 16; y++)
                Assert.Equal(a.tileArr[x, y].landType, b.tileArr[x, y].landType);
    }
}

public class StartUnitTests {
    [Fact]
    public void StartUnit_SpawnsWorkerForSender() {
        var g = new Game();

        NetUnit u = g.Start(player: 3, x: 2, y: 2);

        Assert.NotNull(u);
        Assert.Equal(UnitType.Worker, u.type);
        Assert.Equal(3, u.playerIdx);
        Assert.Equal(2, u.x);
        Assert.Equal(2, u.y);
        Assert.Equal(100, u.curHealth);
        Assert.Single(g.outbox.Broadcasts(NetType.UnitSpawned));
    }

    [Fact]
    public void StartUnit_OnWater_MovesToNearestLand() {
        var g = new Game();
        g.World.Map.tileArr[0, 0].landType = TileLandType.WATER;

        NetUnit u = g.Start(0, 0, 0);

        Assert.NotNull(u);
        Assert.False(u.x == 0 && u.y == 0);
        Assert.Equal(1, HexMath.Distance(0, 0, u.x, u.y));
    }

    [Fact]
    public void StartUnit_OnOccupiedTile_MovesToNeighbour() {
        var g = new Game();
        g.Start(0, 2, 2);

        NetUnit second = g.Start(1, 2, 2);

        Assert.NotNull(second);
        Assert.Equal(1, HexMath.Distance(2, 2, second.x, second.y));
    }

    [Fact]
    public void StartUnit_NoLandAtAll_ReturnsErrorAndAllowsRetry() {
        var g = new Game(2, 2);
        for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                g.World.Map.tileArr[x, y].landType = TileLandType.WATER;

        Assert.Null(g.Start(0, 0, 0));
        Assert.NotNull(g.outbox.LastError(0));

        g.World.Map.tileArr[1, 1].landType = TileLandType.HILL; // land appeared -> the player may try again
        Assert.NotNull(g.Start(0, 0, 0));
    }
}

public class MoveTests {
    [Fact]
    public void Move_ToNeighbour_Works() {
        var g = new Game();
        NetUnit u = g.Start(0, 2, 2);

        g.Use(0, u.unitId, AbilityId.Move, x: 3, y: 2);

        Assert.Equal(3, u.x);
        Assert.Equal(2, u.y);
        Assert.Null(g.World.UnitAt(2, 2));
        Assert.Same(u, g.World.UnitAt(3, 2));

        var moved = g.outbox.Broadcasts(NetType.UnitMoved);
        Assert.Single(moved);
        Assert.Equal(3, moved[0].Read<MoveUnitPayload>().x);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(-1, -1)]
    public void Move_AllSixNeighbours_Work(int dx, int dy) {
        var g = new Game();
        NetUnit u = g.Start(0, 3, 3);

        g.Use(0, u.unitId, AbilityId.Move, x: 3 + dx, y: 3 + dy);

        Assert.Equal(3 + dx, u.x);
        Assert.Equal(3 + dy, u.y);
    }

    [Theory]
    [InlineData(1, -1)] // not a neighbour in this hex grid
    [InlineData(-1, 1)]
    [InlineData(2, 0)]
    [InlineData(0, 0)]
    public void Move_ToNotNeighbour_IsRejected(int dx, int dy) {
        var g = new Game();
        NetUnit u = g.Start(0, 3, 3);

        g.Use(0, u.unitId, AbilityId.Move, x: 3 + dx, y: 3 + dy);

        Assert.Equal(3, u.x);
        Assert.Equal(3, u.y);
        Assert.NotNull(g.outbox.LastError(0));
        Assert.Empty(g.outbox.Broadcasts(NetType.UnitMoved));
    }

    [Fact]
    public void Move_ToOccupiedWaterOrOutside_IsRejected() {
        var g = new Game();
        NetUnit a = g.Start(0, 2, 2);
        g.Start(1, 3, 2);
        g.World.Map.tileArr[2, 3].landType = TileLandType.WATER;

        g.Use(0, a.unitId, AbilityId.Move, x: 3, y: 2);  // occupied
        g.Use(0, a.unitId, AbilityId.Move, x: 2, y: 3);  // water

        Assert.Equal(2, g.outbox.ErrorCount());

        NetUnit corner = g.Start(2, 0, 0);
        g.Use(2, corner.unitId, AbilityId.Move, x: -1, y: 0); // outside
        Assert.Equal(3, g.outbox.ErrorCount());
        Assert.Equal(0, corner.x);
    }

    [Fact]
    public void Move_NotYourUnit_IsRejected() {
        var g = new Game();
        NetUnit mine = g.Start(0, 2, 2);

        g.Use(1, mine.unitId, AbilityId.Move, x: 3, y: 2); // player 1 tries to move the unit of player 0

        Assert.Equal(2, mine.x);
        Assert.NotNull(g.outbox.LastError(1));
        Assert.Null(g.outbox.LastError(0));
    }

    [Fact]
    public void Move_UnknownUnit_IsRejected() {
        var g = new Game();
        g.Use(0, 777, AbilityId.Move, x: 1, y: 1);
        Assert.NotNull(g.outbox.LastError(0));
    }
}

public class AttackTests {
    private static Game TwoPlayers(out NetUnit a, out NetUnit b) {
        var g = new Game();
        a = g.Start(0, 2, 2);
        b = g.Start(1, 3, 2);
        return g;
    }

    [Fact]
    public void Attack_FourHitsKillWorker() {
        NetUnit a, b;
        var g = TwoPlayers(out a, out b);

        for (int i = 0; i < 3; i++)
            g.Use(0, a.unitId, AbilityId.Attack, b.x, b.y);

        Assert.Equal(25, b.curHealth);
        Assert.NotNull(g.World.GetUnit(b.unitId));

        g.Use(0, a.unitId, AbilityId.Attack, b.x, b.y);

        var hits = g.outbox.Broadcasts(NetType.UnitAttacked);
        Assert.Equal(4, hits.Count);
        Assert.Equal(0, hits.Last().Read<AttackResultPayload>().newHp);
        Assert.Null(g.World.GetUnit(b.unitId));
        Assert.Null(g.World.UnitAt(3, 2));
        Assert.Equal(0, g.outbox.ErrorCount());
    }

    [Fact]
    public void Attack_DeadUnitCannotBeAttackedAgain() {
        NetUnit a, b;
        var g = TwoPlayers(out a, out b);
        for (int i = 0; i < 4; i++)
            g.Use(0, a.unitId, AbilityId.Attack, b.x, b.y);

        g.Use(0, a.unitId, AbilityId.Attack, b.x, b.y);

        Assert.NotNull(g.outbox.LastError(0));
    }

    [Fact]
    public void Attack_OutOfRange_IsRejected() {
        var g = new Game();
        NetUnit a = g.Start(0, 1, 1);
        NetUnit b = g.Start(1, 5, 5);

        g.Use(0, a.unitId, AbilityId.Attack, b.x, b.y);

        Assert.Equal(100, b.curHealth);
        Assert.NotNull(g.outbox.LastError(0));
    }

    [Fact]
    public void Attack_Self_IsRejected() {
        NetUnit a, b;
        var g = TwoPlayers(out a, out b);

        g.Use(0, a.unitId, AbilityId.Attack, a.x, a.y);

        Assert.Equal(100, a.curHealth);
        Assert.NotNull(g.outbox.LastError(0));
    }

    [Fact]
    public void Attack_NotYourUnit_IsRejected() {
        NetUnit a, b;
        var g = TwoPlayers(out a, out b);

        g.Use(1, a.unitId, AbilityId.Attack, b.x, b.y); // player 1 orders the unit of player 0

        Assert.Equal(100, b.curHealth);
        Assert.NotNull(g.outbox.LastError(1));
    }

    [Fact]
    public void Attack_FriendlyFire_FollowsTheFlag() {
        var g = new Game();
        NetUnit a = g.Start(0, 2, 2);
        NetUnit ally = g.Place(UnitType.Fighter, 0, 3, 2);

        g.World.allowFriendlyFire = false;
        g.Use(0, a.unitId, AbilityId.Attack, ally.x, ally.y);
        Assert.Equal(120, ally.curHealth);
        Assert.NotNull(g.outbox.LastError(0));

        g.World.allowFriendlyFire = true;
        g.Use(0, a.unitId, AbilityId.Attack, ally.x, ally.y);
        Assert.Equal(95, ally.curHealth);
    }
}
public class SpawnTests {
    [Fact]
    public void Barracks_SpawnsEachUnitType_NextToItself() {
        var g = new Game();
        NetUnit rax = g.Place(UnitType.Barracks, 4, 3, 3);

        g.Use(4, rax.unitId, AbilityId.SpawnWorker, x: 3, y: 4);
        g.Use(4, rax.unitId, AbilityId.SpawnFighter, x: 4, y: 3);
        g.Use(4, rax.unitId, AbilityId.SpawnArcher, x: 2, y: 3);

        Assert.Equal(0, g.outbox.ErrorCount());
        Assert.Equal(3, g.outbox.Broadcasts(NetType.UnitSpawned).Count);

        Assert.Equal(UnitType.Worker, g.World.UnitAt(3, 4).type);
        Assert.Equal(UnitType.Fighter, g.World.UnitAt(4, 3).type);
        NetUnit archer = g.World.UnitAt(2, 3);
        Assert.Equal(UnitType.Archer, archer.type);
        Assert.Equal(70, archer.curHealth);
        Assert.Equal(4, archer.playerIdx); // the owner of the new unit is the owner of the barracks
    }

    [Fact]
    public void Worker_BuildsBarracks_NextToItself() {
        var g = new Game();
        NetUnit worker = g.Start(0, 2, 2);

        g.Use(0, worker.unitId, AbilityId.BuildBarracks, x: 3, y: 2);

        NetUnit rax = g.World.UnitAt(3, 2);
        Assert.NotNull(rax);
        Assert.Equal(UnitType.Barracks, rax.type);
        Assert.Equal(200, rax.curHealth);
        Assert.Equal(0, g.outbox.ErrorCount());
    }

    [Fact]
    public void Spawn_NotNextToCaster_IsRejected() {
        var g = new Game();
        NetUnit rax = g.Place(UnitType.Barracks, 0, 2, 2);

        g.Use(0, rax.unitId, AbilityId.SpawnFighter, x: 4, y: 2);

        Assert.Single(g.World.Units);
        Assert.NotNull(g.outbox.LastError(0));
    }

    [Fact]
    public void Spawn_OnOccupiedTile_IsRejected() {
        var g = new Game();
        NetUnit rax = g.Place(UnitType.Barracks, 0, 2, 2);
        g.Start(1, 3, 2);

        g.Use(0, rax.unitId, AbilityId.SpawnFighter, x: 3, y: 2);

        Assert.Equal(2, g.World.Units.Count());
        Assert.NotNull(g.outbox.LastError(0));
    }

    [Fact]
    public void Spawn_NotYourUnit_IsRejected() {
        var g = new Game();
        NetUnit rax = g.Place(UnitType.Barracks, 0, 2, 2);

        g.Use(1, rax.unitId, AbilityId.SpawnFighter, x: 3, y: 2);

        Assert.Single(g.World.Units);
        Assert.NotNull(g.outbox.LastError(1));
    }

    [Fact]
    public void UnitsCannotUseAbilitiesOfOtherTypes() {
        var g = new Game();
        NetUnit worker = g.Start(0, 2, 2);
        NetUnit fighter = g.Place(UnitType.Fighter, 0, 5, 5);

        g.Use(0, worker.unitId, AbilityId.SpawnFighter, x: 3, y: 2);   // a worker does not produce fighters
        g.Use(0, fighter.unitId, AbilityId.BuildBarracks, x: 5, y: 4); // a fighter does not build

        Assert.Equal(2, g.outbox.ErrorCount());
        Assert.Equal(2, g.World.Units.Count());
    }
}

public class BuildingTests {
    [Fact]
    public void Barracks_CannotMoveOrAttack() {
        var g = new Game();
        NetUnit rax = g.Place(UnitType.Barracks, 0, 2, 2);
        NetUnit enemy = g.Place(UnitType.Worker, 1, 3, 2);

        g.Use(0, rax.unitId, AbilityId.Move, x: 2, y: 3);
        g.Attack(0, rax, enemy);

        Assert.Equal(2, g.outbox.ErrorCount());
        Assert.Equal(2, rax.x);
        Assert.Equal(100, enemy.curHealth);
    }

    [Fact]
    public void Barracks_CanBeAttackedAndDestroyed() {
        var g = new Game();
        NetUnit fighter = g.Place(UnitType.Fighter, 0, 2, 2);
        NetUnit rax = g.Place(UnitType.Barracks, 1, 3, 2);

        for (int i = 0; i < 8; i++) g.Attack(0, fighter, rax); // 200 hp / 25

        Assert.Equal(0, g.outbox.ErrorCount());
        Assert.Null(g.World.GetUnit(rax.unitId));
        Assert.Null(g.World.UnitAt(3, 2));
    }
}

public class ArcherTests {
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Archer_ShootsUpToRange3_With20Damage(int distance) {
        var g = new Game();
        NetUnit archer = g.Place(UnitType.Archer, 0, 1, 1);
        NetUnit target = g.Place(UnitType.Worker, 1, 1 + distance, 1);

        g.Attack(0, archer, target);

        Assert.Equal(0, g.outbox.ErrorCount());
        Assert.Equal(80, target.curHealth);
    }

    [Fact]
    public void Archer_CannotShootFurtherThan3() {
        var g = new Game();
        NetUnit archer = g.Place(UnitType.Archer, 0, 1, 1);
        NetUnit target = g.Place(UnitType.Worker, 1, 5, 1);

        g.Attack(0, archer, target);

        Assert.Equal(100, target.curHealth);
        Assert.NotNull(g.outbox.LastError(0));
    }

    [Fact]
    public void Fighter_StillShootsOnlyAtDistance1() {
        var g = new Game();
        NetUnit fighter = g.Place(UnitType.Fighter, 0, 1, 1);
        NetUnit target = g.Place(UnitType.Worker, 1, 3, 1);

        g.Attack(0, fighter, target);

        Assert.Equal(100, target.curHealth);
        Assert.NotNull(g.outbox.LastError(0));
    }
}
public class AbilityValidationTests {
    [Fact]
    public void Ability_ThatUnitDoesNotHave_IsRejected() {
        var g = new Game();
        NetUnit u = g.Start(0, 2, 2);

        g.Use(0, u.unitId, AbilityId.None);
        g.Use(0, u.unitId, (AbilityId)200);

        Assert.Equal(2, g.outbox.ErrorCount());
    }

    private static UnitType[] AllUnitTypes() {
        return Enum.GetValues(typeof(UnitType)).Cast<UnitType>().Where(t => t != UnitType.NULL).ToArray();
    }

    [Fact]
    public void EveryUnitType_HasADefinition() {
        // A new value in UnitType without a row in UnitDefs fails here, not in the game.
        foreach (UnitType type in AllUnitTypes())
            Assert.NotNull(UnitDefs.Get(type));
    }

    [Fact]
    public void EveryAbility_BelongsToSomeUnit() {
        foreach (AbilityDef def in AbilityDefs.All)
            Assert.True(AllUnitTypes().Any(t => UnitDefs.Get(t).Has(def.id)), def.id + " is not used by any unit");
    }

    [Fact]
    public void UnitDefs_UseOnlyKnownAbilities() {
        foreach (UnitType type in AllUnitTypes()) {
            UnitDef def = UnitDefs.Get(type);
            Assert.NotNull(def);
            Assert.True(def.hp > 0);
            Assert.True(def.abilities.Length > 0);

            foreach (AbilityId id in def.abilities)
                Assert.NotNull(AbilityDefs.Get(id));
        }
    }

    [Fact]
    public void SpawnAbilities_PointToUnitsThatExist() {
        foreach (AbilityDef def in AbilityDefs.All) {
            if (def.spawnType == UnitType.NULL) continue;

            Assert.NotNull(UnitDefs.Get(def.spawnType));
            Assert.Equal(def.id, AbilityDefs.SpawnAbilityFor(def.spawnType));
        }
    }

    [Fact]
    public void EveryAbilityFromTheTable_IsImplementedOnTheServer() {
        // The unit that owns the ability uses it with wrong arguments: the answer may be an error,
        // but never "is not implemented" (a row in AbilityDefs without a class / registry line).
        foreach (AbilityDef def in AbilityDefs.All) {
            UnitType owner = AllUnitTypes().First(t => UnitDefs.Get(t).Has(def.id));

            var g = new Game();
            NetUnit u = g.Place(owner, 0, 3, 3);
            g.Use(0, u.unitId, def.id, x: 99, y: 99);

            string err = g.outbox.LastError(0);
            Assert.False(err != null && err.Contains("not implemented"), def.id + ": " + err);
        }
    }
}

public class RobustnessTests {
    [Fact]
    public void EventTypeSentAsRequest_IsRejected() {
        var g = new Game();

        g.logic.ProcessRequest(0, NetMsg.Create(NetType.UnitMoved, new MoveUnitPayload { unitId = 1, x = 1, y = 1 }), g.outbox);
        g.logic.ProcessRequest(0, NetMsg.Create(NetType.Welcome, new PlayerPayload { playerId = 5 }), g.outbox);
        g.logic.ProcessRequest(0, NetMsg.Create((NetType)77), g.outbox);

        Assert.Equal(3, g.outbox.ErrorCount());
        Assert.Empty(g.outbox.broadcasts);
    }

    [Fact]
    public void GarbagePayload_DoesNotThrow_AndGivesError() {
        var g = new Game();

        g.logic.ProcessRequest(0, NetMsg.Create(NetType.UseAbilityRequest), g.outbox);   // empty body
        g.logic.ProcessRequest(0, NetMsg.Create(NetType.StartUnitRequest), g.outbox);
        g.logic.ProcessRequest(0, NetMsg.Create(NetType.MapInitRequest), g.outbox);

        Assert.Equal(3, g.outbox.ErrorCount());
    }

    [Fact]
    public void Errors_GoOnlyToTheSender() {
        var g = new Game();

        g.Use(5, 123, AbilityId.Move, x: 1, y: 1);

        Assert.NotNull(g.outbox.LastError(5));
        Assert.Null(g.outbox.LastError(0));
        Assert.Empty(g.outbox.broadcasts);
    }
}