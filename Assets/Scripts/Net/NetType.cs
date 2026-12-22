// One byte of the message header.
//   1..99    client -> server (requests, the server validates them)
//   100..254 server -> client (events, the result of a validated request)
public enum NetType : byte {
    // ---- client -> server ----
    MapInitRequest = 1,
    StartUnitRequest = 2,   // the first unit of a player
    UseAbilityRequest = 3,  // move / attack / spawn / ... (see AbilityId)

    // ---- server -> client ----
    Welcome = 100,          // only to the new client: its player id
    PlayerJoined = 101,
    PlayerDisconnected = 102,

    MapCreated = 110,

    UnitSpawned = 120,
    UnitMoved = 121,
    UnitAttacked = 122,
    UnitRemoved = 123,      // the owner left the game
    TileFlashed = 124,      // a Flash lit a tile: only for the owner of the unit
    CloudCreated = 125, // a fog cloud appeared (for everybody; also in the snapshot for a late joiner)
    CloudRemoved = 126, // a fog cloud expired
    AreaAttacked = 127, // an area ability hit several units at once

    Error = 255,            // only to the sender of the failed request
}