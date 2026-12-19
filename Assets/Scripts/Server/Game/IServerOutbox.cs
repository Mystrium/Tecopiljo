// Where the game logic puts the messages for the clients.
// Server (TCP) implements it for the game, tests implement it with a list.
public interface IServerOutbox {
    void Broadcast(NetMsg msg);
    void SendTo(int connId, NetMsg msg);
}