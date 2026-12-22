using System.Collections.Concurrent;
using System.Threading.Tasks;
using System.Net.Sockets;
using System.Threading;
using UnityEngine;
using System.Net;
using System;

public class ServerConnection {
    public int id;
    public TcpClient client;
    public NetworkStream stream;
    public Task recvTask;

    public CancellationTokenSource cts;

    // Messages are written from several threads (main thread, accept thread),
    // so writes into one stream must not interleave.
    public readonly object sendLock = new object();
};

public struct ServerConnectionMsg {
    public int connId;
    public NetMsg msg;
};

public class Server : IDisposable, IServerOutbox {
    private ServerLogic logic;

    private CancellationTokenSource serverCTS;

    private TcpListener listener;
    private Task listenerTask;

    // ID -> connection
    private ConcurrentDictionary<int, ServerConnection> connDict;
    // connection id == player id: a returning player gets his old id (see PlayerRegistry)
    private PlayerRegistry registry;

    // Here the first task will be listener,
    // other tasks will be stored for reading from connections
    private ConcurrentQueue<ServerConnectionMsg> recvQueue;
    private AutoResetEvent recvSignal;

    private Task procTask;

    private bool recvExactly(ServerConnection conn, byte[] buffer) {
        int alreadyRead = 0;

        while (alreadyRead < buffer.Length) {
            int r = conn.stream.Read(buffer, alreadyRead, buffer.Length - alreadyRead);
            if (r == 0)
                return false;

            alreadyRead += r;
        }

        return true;
    }

    // Probably should implement a timeout with a heartbeat for connections...
    public void recvLoop(ServerConnection conn, CancellationToken token) {
        try {
            byte[] headBuf = new byte[NetMsgHeader.Size];

            while (!token.IsCancellationRequested) {
                if (!recvExactly(conn, headBuf))
                    break;

                if (!NetMsgHeader.TryUnpack(headBuf, out NetMsgHeader head)) {
                    Debug.LogWarning($"[ServerConnection] Client {conn.id} sent too big payload ({head.size}), disconnecting");
                    break;
                }

                byte[] msgBuf = new byte[head.size];

                if (!recvExactly(conn, msgBuf))
                    break;

                NetMsg nmsg = new NetMsg {
                    header = head,
                    payload = msgBuf,
                };

                ServerConnectionMsg cmsg = new ServerConnectionMsg {
                    connId = conn.id,
                    msg = nmsg,
                };

                Debug.Log($"[ServerConnection] Received message: connId = {cmsg.connId}, type = {cmsg.msg.header.type}");
                recvQueue.Enqueue(cmsg);
                recvSignal.Set();
            }
        } catch (Exception ex) {
            if (!token.IsCancellationRequested)
                Debug.LogWarning($"[ServerConnection] Receive error for client {conn.id}: {ex.Message}");
        }

        Debug.Log($"[ServerConnection] Stopped receiving for client {conn.id}");
        removeConnection(conn.id);
    }

    public void Broadcast(NetMsg msg) {
        Debug.Log($"[Server] Broadcasting message with type = {msg.header.type}");
        foreach (var conn in connDict.Values) {
            sendMsg(conn, msg);
        }
    }

    public void SendTo(int connId, NetMsg msg) {
        if (connDict.TryGetValue(connId, out ServerConnection conn)) {
            sendMsg(conn, msg);
        }
    }

    public void sendMsg(ServerConnection conn, NetMsg msg) {
        byte[] raw = NetMsg.Pack(msg); // header + payload in one buffer -> one write

        try {
            lock (conn.sendLock) {
                conn.stream.Write(raw, 0, raw.Length);
            }
        } catch (Exception ex) {
            // A dead client must not break sending to the others.
            Debug.LogWarning($"[Server] Send to client {conn.id} failed: {ex.Message}");
            removeConnection(conn.id);
        }
    }

    public void processMsg(ServerConnectionMsg cmsg) {
        Debug.Log($"[Server] Processing message: connId = {cmsg.connId}, type = {cmsg.msg.header.type}");

        // The logic answers through this server: events -> Broadcast, errors -> SendTo(sender).
        logic.ProcessRequest(cmsg.connId, cmsg.msg, this);
    }

    public void processLoop(CancellationToken token) {
        while (!token.IsCancellationRequested) {
            recvSignal.WaitOne();
            while (recvQueue.TryDequeue(out ServerConnectionMsg msg)) {
                MainDispatcher.Enqueue(() => processMsg(msg));
            }
        }
    }

    public void printConnections() {
        foreach(var entry in connDict) {
            Debug.Log($"Active client id = {entry.Key}");
        }
    }

    public void startConnection(TcpClient client) {
        client.NoDelay = true;
        var stream = client.GetStream();
        stream.WriteTimeout = 3000; // a stuck client must not freeze the host for long

        bool returning;
        int connId = registry.Connect(AddressKey(client), out returning);

        var newConn = new ServerConnection {
            id = connId,
            client = client,
            stream = stream,
            cts = new CancellationTokenSource()
        };

        connDict.TryAdd(connId, newConn);
        newConn.recvTask = Task.Run(() => recvLoop(newConn, newConn.cts.Token));

        string how = returning ? "returned as" : "connected with";
        Debug.Log($"[Server] Client {how} ID {connId}");

        // The new client learns its own id from a private Welcome, everybody else gets PlayerJoined.
        var playerInfo = new PlayerPayload { playerId = connId };
        SendTo(connId, NetMsg.Create(NetType.Welcome, playerInfo));
        Broadcast(NetMsg.Create(NetType.PlayerJoined, playerInfo));

        // The game state belongs to the main thread: the map + units snapshot is sent from there.
        MainDispatcher.Enqueue(() => logic.OnPlayerConnected(connId, this));
    }

    // The player is recognised by the IP address (the game is played in a local network).
    // TODO: a token from the client instead of the IP (several instances on one PC,
    // the phone got a new IP from DHCP, playing over the internet).
    private static string AddressKey(TcpClient client) {
        try {
            var endPoint = client.Client.RemoteEndPoint as IPEndPoint;
            if (endPoint == null) return null;

            IPAddress ip = endPoint.Address;
            if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
            return ip.ToString();
        } catch {
            return null;
        }
    }

    private void removeConnection(int connId) {
        if (!connDict.TryRemove(connId, out ServerConnection conn)) return;

        stopConnection(conn);
        registry.Disconnect(connId); // after TryRemove: the id is free only when the old connection is gone

        if (serverCTS == null || serverCTS.IsCancellationRequested) return;

        NetMsg left = NetMsg.Create(NetType.PlayerDisconnected, new PlayerPayload { playerId = connId });

        // Sends are done from the main thread only (plus accept thread under sendLock).
        MainDispatcher.Enqueue(() => Broadcast(left));
    }

    private void acceptLoop(CancellationToken token) {
        while (!token.IsCancellationRequested) {
            TcpClient client;
            try {
                client = listener.AcceptTcpClient();
            }
            catch (Exception ex) {
                if (!token.IsCancellationRequested)
                    Debug.LogError("[Server] AcceptLoop loop error: " + ex.Message);
                break;
            }

            try {
                startConnection(client);
            } catch (Exception ex) {
                // One bad connection must not stop the server from accepting others.
                Debug.LogError("[Server] Failed to start connection: " + ex.Message);
                try { client.Close(); } catch { }
            }
        }
    }

    // The clock of the server: the host calls it every frame (the main thread).
    public void Tick(float dt) {
        if (logic != null) logic.Tick(dt, this);
    }

    public void start(int port) {
        serverCTS = new CancellationTokenSource();
        listener = new TcpListener(IPAddress.Any, port);
        connDict = new ConcurrentDictionary<int, ServerConnection>();
        recvQueue = new ConcurrentQueue<ServerConnectionMsg>();
        recvSignal = new AutoResetEvent(false);
        logic = new ServerLogic(); // TODO: Remove this
        registry = new PlayerRegistry();

        listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        listener.Start();

        listenerTask = Task.Run(() => acceptLoop(serverCTS.Token));
        procTask = Task.Run(() => processLoop(serverCTS.Token));
    }

    public void stopConnection(ServerConnection conn) {
        try { conn.cts.Cancel(); } catch { }
        try { conn.stream.Close(); } catch { }
        try { conn.client.Close(); } catch { }

        Debug.Log($"[Server] Stopped connection with id {conn.id}");
    }

    public void stop() {
        serverCTS?.Cancel();
        recvSignal?.Set(); // wake up processLoop, otherwise it waits forever
        listener?.Stop();

        if (connDict != null) {
            foreach (var conn in connDict.Values) {
                stopConnection(conn);
            }
            connDict.Clear();
        }
    }

    public void Dispose() {
        stop();
    }
}
