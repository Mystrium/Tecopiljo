using System;
using Xunit;

public class ProtocolTests {
    [Fact]
    public void UseAbilityPayload_RoundTrip() {
        var src = new UseAbilityPayload { unitId = 7, ability = AbilityId.Attack, x = -3, y = 12 };

        var dst = NetMsg.Create(NetType.UseAbilityRequest, src).Read<UseAbilityPayload>();

        Assert.Equal(src.unitId, dst.unitId);
        Assert.Equal(src.ability, dst.ability);
        Assert.Equal(src.x, dst.x);
        Assert.Equal(src.y, dst.y);
    }

    [Fact]
    public void NetUnit_RoundTrip() {
        var src = new NetUnit(5, UnitType.Fighter, 2, 3, 4, 120, 5);

        var dst = NetMsg.Create(NetType.UnitSpawned, src).Read<NetUnit>();

        Assert.Equal(5, dst.unitId);
        Assert.Equal(UnitType.Fighter, dst.type);
        Assert.Equal(2, dst.playerIdx);
        Assert.Equal(3, dst.x);
        Assert.Equal(4, dst.y);
        Assert.Equal(120, dst.curHealth);
        Assert.Equal(5, dst.curMobility);
    }

    [Fact]
    public void Map_RoundTrip() {
        var world = new ServerWorld();
        LocalMap map = world.CreateMap(9, 7, new Random(3));

        var back = NetMsg.Create(NetType.MapCreated, new MapPayload { map = map }).Read<MapPayload>().map;

        Assert.Equal(9, back.w);
        Assert.Equal(7, back.h);
        for (int x = 0; x < 9; x++)
            for (int y = 0; y < 7; y++)
                Assert.Equal(map.tileArr[x, y].landType, back.tileArr[x, y].landType);
    }

    [Fact]
    public void Error_RoundTrip() {
        var back = NetMsg.Create(NetType.Error, new ErrorPayload { message = "Помилка / error" }).Read<ErrorPayload>();
        Assert.Equal("Помилка / error", back.message);
    }

    [Fact]
    public void Pack_ThenTryUnpack_HeaderMatches() {
        NetMsg msg = NetMsg.Create(NetType.Error, new ErrorPayload { message = "x" });

        byte[] raw = NetMsg.Pack(msg);

        Assert.Equal(NetMsgHeader.Size + msg.payload.Length, raw.Length);
        byte[] head = new byte[NetMsgHeader.Size];
        Array.Copy(raw, head, head.Length);

        Assert.True(NetMsgHeader.TryUnpack(head, out NetMsgHeader h));
        Assert.Equal(NetType.Error, h.type);
        Assert.Equal((uint)msg.payload.Length, h.size);
    }

    [Fact]
    public void TryUnpack_RejectsHugePayload() {
        byte[] head = NetMsgHeader.Pack(new NetMsgHeader { size = NetMsgHeader.MaxPayloadSize + 1, type = NetType.Error });

        Assert.False(NetMsgHeader.TryUnpack(head, out NetMsgHeader _));
    }

    [Fact]
    public void HeaderSize_IsEightBytes() {
        Assert.Equal(NetMsgHeader.Size, NetMsgHeader.Pack(new NetMsgHeader()).Length);
    }

    [Theory]
    [InlineData(0, 0, 0, 0, 0)]
    [InlineData(0, 0, 1, 0, 1)]
    [InlineData(0, 0, 0, 1, 1)]
    [InlineData(0, 0, 1, 1, 1)]
    [InlineData(0, 0, -1, -1, 1)]
    [InlineData(0, 0, 1, -1, 2)]
    [InlineData(0, 0, 3, 3, 3)]
    [InlineData(2, 2, 5, 3, 3)]
    public void HexDistance(int x1, int y1, int x2, int y2, int expected) {
        Assert.Equal(expected, HexMath.Distance(x1, y1, x2, y2));
        Assert.Equal(expected, HexMath.Distance(x2, y2, x1, y1));
    }
}