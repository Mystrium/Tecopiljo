using System;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public class ClientConnection : IDisposable {
    private CancellationTokenSource connectCts;
    private ConnectedPeer peer;
    private bool isDisposed;

    public bool IsConnected => peer != null && peer.IsConnected;

    public event Action OnConnected;
    public event Action OnDisconnected;
    public event Action<NetMsg> OnMessageReceived;

    public async Task<bool> ConnectAsync(string host, int port, int connectTimeoutMs = 8000) {
        if (isDisposed) return false;

        Disconnect();
        connectCts = new CancellationTokenSource();

        var tcpClient = new TcpClient();
        try {
            var connectTask = tcpClient.ConnectAsync(host, port);
            var timeoutTask = Task.Delay(connectTimeoutMs, connectCts.Token);
            var completed = await Task.WhenAny(connectTask, timeoutTask);

            if (completed != connectTask) {
                tcpClient.Close();
                MainDispatcher.Enqueue(() => Debug.LogWarning("[ClientConnection] Connect timeout"));
                return false;
            }

            await connectTask; // прокидає виняток, якщо підключення впало
            tcpClient.NoDelay = true;

            ConnectedPeer newPeer = null;
            newPeer = new ConnectedPeer(
                tcpClient,
                onMessage: msg => MainDispatcher.Enqueue(() => OnMessageReceived?.Invoke(msg)),
                onDisconnected: () => MainDispatcher.Enqueue(() => HandlePeerDisconnected(newPeer))
            );

            peer = newPeer;

            peer.StartLoops();
            MainDispatcher.Enqueue(() => OnConnected?.Invoke());
            return true;
        }
        catch (OperationCanceledException) {
            try { tcpClient.Close(); } catch { }
            return false;
        }
        catch (Exception ex) {
            try { tcpClient.Close(); } catch { }
            MainDispatcher.Enqueue(() => Debug.LogWarning($"[ClientConnection] Connect error: {ex.Message}"));
            return false;
        }
    }

    public void Send(NetMsg msg) {
        if (isDisposed || peer == null || !peer.IsConnected) return;

        byte[] raw = NetMsg.Pack(msg);
        peer.Send(raw);
    }

    public void Disconnect() {
        try { connectCts?.Cancel(); } catch { }
        try { connectCts?.Dispose(); } catch { }
        connectCts = null;

        if (peer != null) {
            var currentPeer = peer;
            peer = null;
            currentPeer.Close();
        }
    }

    public void Dispose() {
        if (isDisposed) return;
        isDisposed = true;
        Disconnect();
    }

    private void HandlePeerDisconnected(ConnectedPeer closedPeer) {
        // A late notification from an old peer must not drop a newer live connection.
        if (peer != null && !ReferenceEquals(peer, closedPeer)) return;
        peer = null;
        OnDisconnected?.Invoke();
    }

    private sealed class ConnectedPeer {
        private readonly TcpClient client;
        private readonly NetworkStream stream;
        private readonly CancellationTokenSource peerCts = new CancellationTokenSource();
        private readonly ConcurrentQueue<byte[]> sendQueue = new ConcurrentQueue<byte[]>();
        private readonly SemaphoreSlim sendSignal = new SemaphoreSlim(0);

        private readonly Action<NetMsg> onMessage;
        private readonly Action onDisconnected;

        private int closedFlag;
        public bool IsConnected => Volatile.Read(ref closedFlag) == 0 && client.Connected;

        public ConnectedPeer(TcpClient client, Action<NetMsg> onMessage, Action onDisconnected) {
            this.client = client;
            this.stream = client.GetStream();
            this.onMessage = onMessage;
            this.onDisconnected = onDisconnected;
        }

        public void StartLoops() {
            _ = Task.Run(ReceiveLoopAsync);
            _ = Task.Run(SendLoopAsync);
        }

        public void Send(byte[] rawBytes) {
            if (!IsConnected || rawBytes == null || rawBytes.Length == 0) return;
            sendQueue.Enqueue(rawBytes);
            try { sendSignal.Release(); } catch { }
        }

        private async Task ReceiveLoopAsync() {
            try {
                while (!peerCts.IsCancellationRequested && client.Connected) {
                    byte[] headBuf = new byte[NetMsgHeader.Size];
                    int read = await ReadExactlyAsync(headBuf, 0, NetMsgHeader.Size, peerCts.Token);
                    if (read == 0) break;

                    if (!NetMsgHeader.TryUnpack(headBuf, out NetMsgHeader head)) {
                        Debug.LogWarning($"[ClientConnection] Payload is too big: {head.size}");
                        break;
                    }

                    byte[] payloadBuf = head.size > 0 ? new byte[head.size] : Array.Empty<byte>();

                    if (head.size > 0) {
                        read = await ReadExactlyAsync(payloadBuf, 0, (int)head.size, peerCts.Token);
                        if (read == 0) break;
                    }

                    var msg = new NetMsg {
                        header = head,
                        payload = payloadBuf
                    };

                    onMessage?.Invoke(msg);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) {
                if (!peerCts.IsCancellationRequested)
                    Debug.LogWarning($"[ClientConnection] Receive error: {ex.Message}");
            }
            finally {
                Close();
            }
        }

        private async Task SendLoopAsync() {
            try {
                while (!peerCts.IsCancellationRequested && client.Connected) {
                    await sendSignal.WaitAsync(100, peerCts.Token);

                    while (sendQueue.TryDequeue(out var bytes)) {
                        await stream.WriteAsync(bytes, 0, bytes.Length, peerCts.Token);
                    }
                    await stream.FlushAsync(peerCts.Token);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) {
                if (!peerCts.IsCancellationRequested)
                    Debug.LogWarning($"[ClientConnection] Send error: {ex.Message}");
            }
            finally {
                Close();
            }
        }

        private async Task<int> ReadExactlyAsync(byte[] buffer, int offset, int count, CancellationToken token) {
            int total = 0;
            while (total < count) {
                int r = await stream.ReadAsync(buffer, offset + total, count - total, token);
                if (r == 0) return 0;
                total += r;
            }
            return total;
        }

        public void Close() {
            if (Interlocked.Exchange(ref closedFlag, 1) == 1) return;

            try { peerCts.Cancel(); } catch { }
            try { stream?.Close(); } catch { }
            try { client?.Close(); } catch { }
            // peerCts / sendSignal are not disposed here: the other loop may still be using them.

            onDisconnected?.Invoke();
        }
    }
}