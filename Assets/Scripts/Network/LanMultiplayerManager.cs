using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Battleship.Network
{
    [Serializable]
    public class NetPacket
    {
        public string type; // SYNC_ADMIN, READY, FIRE, SHOT_RESULT, REMATCH
        public int x;
        public int y;
        public int outcome;
        public int sunkShipType;
        public int sunkOriginX;
        public int sunkOriginY;
        public int sunkOrientation;
        public string payload;
    }

    /// <summary>
    /// Lightweight zero-dependency TCP LAN / Direct IP Multiplayer manager.
    /// Host listens on port (default 7777), Client connects to Host IP:Port.
    /// </summary>
    public class LanMultiplayerManager : MonoBehaviour
    {
        public bool IsHost { get; private set; }
        public bool IsConnected { get; private set; }
        public bool IsListening { get; private set; }
        public string StatusText { get; private set; } = "Disconnected";
        public string LocalIPAddress { get; private set; } = "127.0.0.1";

        public event Action OnPeerConnected;
        public event Action<string> OnPeerDisconnected;
        public event Action<NetPacket> OnPacketReceived;

        private TcpListener _listener;
        private TcpClient _client;
        private StreamWriter _writer;
        private Thread _netThread;
        private volatile bool _running;

        private readonly ConcurrentQueue<Action> _mainThreadActions = new ConcurrentQueue<Action>();

        private void Awake()
        {
            LocalIPAddress = DetectLocalIPv4();
        }

        private void Update()
        {
            while (_mainThreadActions.TryDequeue(out var action))
            {
                action?.Invoke();
            }
        }

        public void StartHost(int port = 7777)
        {
            Disconnect();
            IsHost = true;
            _running = true;
            StatusText = $"Waiting for friend on {LocalIPAddress}:{port}...";

            _netThread = new Thread(() => HostLoop(port)) { IsBackground = true };
            _netThread.Start();
        }

        public void ConnectToHost(string ip, int port = 7777)
        {
            Disconnect();
            IsHost = false;
            _running = true;
            StatusText = $"Connecting to {ip}:{port}...";

            _netThread = new Thread(() => ClientLoop(ip, port)) { IsBackground = true };
            _netThread.Start();
        }

        public void SendPacket(NetPacket packet)
        {
            if (!IsConnected || _writer == null) return;
            try
            {
                string json = JsonUtility.ToJson(packet);
                lock (_writer)
                {
                    _writer.WriteLine(json);
                    _writer.Flush();
                }
            }
            catch (Exception ex)
            {
                EnqueueDisconnect($"Send error: {ex.Message}");
            }
        }

        public void Disconnect()
        {
            _running = false;
            IsConnected = false;
            IsListening = false;

            try { _writer?.Close(); } catch { }
            try { _client?.Close(); } catch { }
            try { _listener?.Stop(); } catch { }

            _writer = null;
            _client = null;
            _listener = null;
            StatusText = "Disconnected";
        }

        private void HostLoop(int port)
        {
            try
            {
                _listener = new TcpListener(IPAddress.Any, port);
                _listener.Start();
                IsListening = true;

                _client = _listener.AcceptTcpClient();
                _client.NoDelay = true;
                IsListening = false;

                HandleConnectedStream(_client);
            }
            catch (Exception ex)
            {
                if (_running)
                    EnqueueDisconnect($"Host stopped: {ex.Message}");
            }
        }

        private void ClientLoop(string ip, int port)
        {
            try
            {
                _client = new TcpClient();
                _client.Connect(ip.Trim(), port);
                _client.NoDelay = true;
                HandleConnectedStream(_client);
            }
            catch (Exception ex)
            {
                if (_running)
                    EnqueueDisconnect($"Cannot connect: {ex.Message}");
            }
        }

        private void HandleConnectedStream(TcpClient client)
        {
            var stream = client.GetStream();
            _writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
            using var reader = new StreamReader(stream, Encoding.UTF8);

            IsConnected = true;
            _mainThreadActions.Enqueue(() =>
            {
                StatusText = IsHost ? "Friend connected! (Host)" : "Connected to Host!";
                OnPeerConnected?.Invoke();
            });

            while (_running && client.Connected)
            {
                string line = reader.ReadLine();
                if (line == null) break;

                try
                {
                    var packet = JsonUtility.FromJson<NetPacket>(line);
                    if (packet != null)
                    {
                        _mainThreadActions.Enqueue(() => OnPacketReceived?.Invoke(packet));
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[LAN] Bad packet: {ex.Message}");
                }
            }

            if (_running)
                EnqueueDisconnect("Opponent disconnected.");
        }

        private void EnqueueDisconnect(string reason)
        {
            _running = false;
            IsConnected = false;
            IsListening = false;
            _mainThreadActions.Enqueue(() =>
            {
                StatusText = reason;
                OnPeerDisconnected?.Invoke(reason);
            });
        }

        private static string DetectLocalIPv4()
        {
            try
            {
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip))
                        return ip.ToString();
                }
            }
            catch { }
            return "127.0.0.1";
        }

        private void OnDestroy() => Disconnect();
        private void OnApplicationQuit() => Disconnect();
    }
}
