using System;
using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Battleship.Network
{
    /// <summary>
    /// Internet Multiplayer manager using .NET ClientWebSocket (supports wss:// and ws://).
    /// Works behind home routers / NAT without port forwarding via the Battleship Relay Server.
    /// Supports Room Code (Create / Join) and automatic Quick Match.
    /// </summary>
    public class OnlineRelayManager : MonoBehaviour
    {
        private const string ServerUrlPrefKey = "Battleship_OnlineRelayUrl";
        public const string DefaultRelayUrl = "ws://127.0.0.1:8765";

        public bool IsConnectedToServer { get; private set; }
        public bool IsMatched { get; private set; }
        public bool IsHostRole { get; private set; }
        public string CurrentRoomCode { get; private set; } = "";
        public string StatusText { get; private set; } = "ยังไม่เชื่อมต่อเซิร์ฟเวอร์ออนไลน์";
        public string SavedServerUrl
        {
            get => PlayerPrefs.GetString(ServerUrlPrefKey, DefaultRelayUrl);
            set
            {
                PlayerPrefs.SetString(ServerUrlPrefKey, value.Trim());
                PlayerPrefs.Save();
            }
        }

        public event Action<string> OnRoomCreated;
        public event Action<bool, string> OnMatchFound; // (isHost, roomCode)
        public event Action<string> OnErrorOrDisconnected;
        public event Action<NetPacket> OnPacketReceived;

        private ClientWebSocket _ws;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);

        private void Update()
        {
            while (_mainThreadQueue.TryDequeue(out var act))
            {
                act?.Invoke();
            }
        }

        public void CreateRoom(string serverUrl)
        {
            ConnectAndSend(serverUrl, new NetPacket { type = "CREATE_ROOM" }, "กำลังสร้างห้องออนไลน์...");
        }

        public void JoinRoom(string serverUrl, string roomCode)
        {
            string code = (roomCode ?? "").Trim().ToUpperInvariant();
            if (string.IsNullOrEmpty(code))
            {
                StatusText = "กรุณาใส่รหัสห้อง 6 หลัก";
                return;
            }
            ConnectAndSend(serverUrl, new NetPacket { type = "JOIN_ROOM", payload = code }, $"กำลังเข้าร่วมห้อง {code}...");
        }

        public void QuickMatch(string serverUrl)
        {
            ConnectAndSend(serverUrl, new NetPacket { type = "QUICK_MATCH" }, "กำลังเชื่อมต่อและค้นหาคู่ต่อสู้ออนไลน์...");
        }

        private void ConnectAndSend(string serverUrl, NetPacket initialPacket, string connectingMsg)
        {
            Disconnect();
            string cleanUrl = NormalizeWsUrl(serverUrl);
            SavedServerUrl = cleanUrl;

            StatusText = connectingMsg;
            _cts = new CancellationTokenSource();
            var token = _cts.Token;

            Task.Run(async () =>
            {
                try
                {
                    _ws = new ClientWebSocket();
                    _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                    await _ws.ConnectAsync(new Uri(cleanUrl), token);

                    _mainThreadQueue.Enqueue(() => IsConnectedToServer = true);

                    await SendPacketAsync(initialPacket, token);
                    await ReceiveLoopAsync(token);
                }
                catch (OperationCanceledException)
                {
                    // Normal manual disconnect
                }
                catch (Exception ex)
                {
                    EnqueueDisconnect($"เชื่อมต่อเซิร์ฟเวอร์ไม่ได้: {ex.Message}");
                }
            }, token);
        }

        public void SendPacket(NetPacket packet)
        {
            if (_ws == null || _ws.State != WebSocketState.Open || _cts == null) return;
            var token = _cts.Token;
            Task.Run(async () =>
            {
                try
                {
                    await SendPacketAsync(packet, token);
                }
                catch (Exception ex)
                {
                    EnqueueDisconnect($"ส่งข้อมูลไม่สำเร็จ: {ex.Message}");
                }
            }, token);
        }

        private async Task SendPacketAsync(NetPacket packet, CancellationToken token)
        {
            if (_ws == null || _ws.State != WebSocketState.Open) return;
            string json = JsonUtility.ToJson(packet);
            byte[] bytes = Encoding.UTF8.GetBytes(json);

            await _sendLock.WaitAsync(token);
            try
            {
                if (_ws != null && _ws.State == WebSocketState.Open)
                {
                    await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token);
                }
            }
            finally
            {
                _sendLock.Release();
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken token)
        {
            byte[] buffer = new byte[8192];
            var sb = new StringBuilder();

            while (!token.IsCancellationRequested && _ws != null && _ws.State == WebSocketState.Open)
            {
                sb.Clear();
                WebSocketReceiveResult result;
                do
                {
                    result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        EnqueueDisconnect("เซิร์ฟเวอร์ปิดการเชื่อมต่อ");
                        return;
                    }
                    sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                } while (!result.EndOfMessage);

                string raw = sb.ToString();
                if (string.IsNullOrEmpty(raw)) continue;

                try
                {
                    var pkt = JsonUtility.FromJson<NetPacket>(raw);
                    if (pkt != null)
                    {
                        _mainThreadQueue.Enqueue(() => HandleServerPacket(pkt));
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[OnlineRelay] Bad packet: {ex.Message}");
                }
            }
        }

        private void HandleServerPacket(NetPacket pkt)
        {
            switch (pkt.type)
            {
                case "ROOM_CREATED":
                    CurrentRoomCode = pkt.payload;
                    IsHostRole = true;
                    StatusText = $"สร้างห้องสำเร็จ! รหัสห้อง: {CurrentRoomCode} (ส่งให้เพื่อนเพื่อเข้าร่วม)";
                    OnRoomCreated?.Invoke(CurrentRoomCode);
                    break;

                case "QUEUED":
                    StatusText = string.IsNullOrEmpty(pkt.payload) ? "กำลังค้นหาคู่ต่อสู้ออนไลน์..." : pkt.payload;
                    break;

                case "MATCH_FOUND":
                    {
                        // payload format: "HOST:ABC123" or "CLIENT:ABC123"
                        string[] parts = (pkt.payload ?? "").Split(':');
                        IsHostRole = parts.Length > 0 && parts[0] == "HOST";
                        CurrentRoomCode = parts.Length > 1 ? parts[1] : CurrentRoomCode;
                        IsMatched = true;
                        StatusText = IsHostRole
                            ? $"จับคู่สำเร็จ! ห้อง {CurrentRoomCode} (คุณเป็น Host)"
                            : $"จับคู่สำเร็จ! ห้อง {CurrentRoomCode} (คุณเป็น Guest)";
                        OnMatchFound?.Invoke(IsHostRole, CurrentRoomCode);
                    }
                    break;

                case "PEER_LEFT":
                    IsMatched = false;
                    StatusText = string.IsNullOrEmpty(pkt.payload) ? "คู่ต่อสู้ออกจากเกมแล้ว" : pkt.payload;
                    OnErrorOrDisconnected?.Invoke(StatusText);
                    break;

                case "ERROR":
                    StatusText = string.IsNullOrEmpty(pkt.payload) ? "เกิดข้อผิดพลาดจากเซิร์ฟเวอร์" : pkt.payload;
                    OnErrorOrDisconnected?.Invoke(StatusText);
                    break;

                default:
                    OnPacketReceived?.Invoke(pkt);
                    break;
            }
        }

        public void Disconnect()
        {
            IsConnectedToServer = false;
            IsMatched = false;
            CurrentRoomCode = "";

            try { _cts?.Cancel(); } catch { }
            try { _ws?.Abort(); } catch { }
            try { _ws?.Dispose(); } catch { }

            _ws = null;
            _cts = null;
            StatusText = "ยังไม่เชื่อมต่อเซิร์ฟเวอร์ออนไลน์";
        }

        private void EnqueueDisconnect(string reason)
        {
            _mainThreadQueue.Enqueue(() =>
            {
                IsConnectedToServer = false;
                IsMatched = false;
                StatusText = reason;
                OnErrorOrDisconnected?.Invoke(reason);
            });
        }

        private static string NormalizeWsUrl(string input)
        {
            string url = (input ?? "").Trim();
            if (string.IsNullOrEmpty(url)) return DefaultRelayUrl;
            if (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return "wss://" + url.Substring("https://".Length);
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return "ws://" + url.Substring("http://".Length);
            if (!url.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("wss://", StringComparison.OrdinalIgnoreCase))
                return "wss://" + url;
            return url;
        }

        private void OnDestroy() => Disconnect();
        private void OnApplicationQuit() => Disconnect();
    }
}
