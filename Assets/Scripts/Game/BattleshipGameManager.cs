using System.Collections;
using Battleship.Config;
using Battleship.Core;
using Battleship.Network;
using Battleship.UI;
using Battleship.Visuals;
using UnityEngine;

namespace Battleship.Game
{
    public enum GameMode
    {
        VsAI = 0,
        Hotseat = 1,
        LanHost = 2,
        LanClient = 3,
        OnlineHost = 4,
        OnlineClient = 5
    }

    public enum GameState
    {
        MainMenu = 0,
        LanLobby = 1,
        OnlineLobby = 2,
        Placement = 3,
        HotseatHandoff = 4,
        Battle = 5,
        GameOver = 6
    }

    /// <summary>
    /// Central Battleship controller coordinating International Rules, AI, Hotseat & LAN Multiplayer,
    /// 2D/3D Camera switching, and Admin Mode live visual editing.
    /// </summary>
    public class BattleshipGameManager : MonoBehaviour
    {
        public GameMode CurrentMode { get; private set; } = GameMode.VsAI;
        public GameState CurrentState { get; private set; } = GameState.MainMenu;
        public AIDifficulty SelectedDifficulty { get; set; } = AIDifficulty.Medium;

        public AdminConfigData AdminConfig { get; private set; }
        public CameraViewController CameraController { get; private set; }
        public SceneEnvironmentBuilder SceneBuilder { get; private set; }
        public LanMultiplayerManager LanManager { get; private set; }
        public OnlineRelayManager OnlineManager { get; private set; }
        public ProceduralSoundManager Sound { get; private set; }

        public bool IsOnlineMode => CurrentMode == GameMode.OnlineHost || CurrentMode == GameMode.OnlineClient;
        public bool IsNetworkMode => CurrentMode == GameMode.LanHost || CurrentMode == GameMode.LanClient || IsOnlineMode;
        public bool IsNetworkHost => CurrentMode == GameMode.LanHost || CurrentMode == GameMode.OnlineHost;

        // Boards (In VsAI/LAN: Player1 = Local Player, Player2 = Opponent/AI)
        public BoardModel Player1Board { get; private set; } = new BoardModel();
        public BoardModel Player2Board { get; private set; } = new BoardModel();

        // Turn & placement state
        public int ActiveHotseatPlayer { get; private set; } = 1; // 1 or 2
        public bool IsLocalTurn { get; private set; } = true;
        public bool InputLocked { get; private set; } = false;
        public ShipType SelectedShipToPlace { get; set; } = ShipType.Carrier;
        public Orientation CurrentOrientation { get; set; } = Orientation.Horizontal;

        // LAN readiness
        public bool LocalReadySent { get; private set; }
        public bool RemoteReadyReceived { get; private set; }

        // UI Status & Stats
        public string StatusBanner { get; private set; } = "Welcome to Battleship 3D / 2D";
        public string WinnerText { get; private set; } = "";
        public string HandoffPrompt { get; private set; } = "";

        private BattleshipAI _ai;
        private BoardCellView _hoveredCell;
        private System.Action _pendingHandoffAction;
        private System.DateTime _lastConfigWriteUtc;
        private float _nextConfigPollTime;

        private void Awake()
        {
            AdminConfig = AdminConfigStorage.Load();
            _lastConfigWriteUtc = AdminConfigStorage.GetLastWriteTimeUtc();

            // Ensure Camera + Controller
            var cam = Camera.main;
            if (cam == null)
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                cam = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
            }
            CameraController = cam.GetComponent<CameraViewController>() ?? cam.gameObject.AddComponent<CameraViewController>();
            CameraController.OnViewModeChanged += HandleViewModeChanged;

            // Ensure Directional Light
            Light sun = FindFirstObjectByType<Light>();
            if (sun == null)
            {
                var lightObj = new GameObject("Sun Light");
                sun = lightObj.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            SceneBuilder = gameObject.GetComponent<SceneEnvironmentBuilder>() ?? gameObject.AddComponent<SceneEnvironmentBuilder>();
            LanManager = gameObject.GetComponent<LanMultiplayerManager>() ?? gameObject.AddComponent<LanMultiplayerManager>();
            OnlineManager = gameObject.GetComponent<OnlineRelayManager>() ?? gameObject.AddComponent<OnlineRelayManager>();
            Sound = gameObject.GetComponent<ProceduralSoundManager>() ?? gameObject.AddComponent<ProceduralSoundManager>();

            SceneBuilder.Initialize(AdminConfig.SceneTheme, sun);
            SceneBuilder.Set2DMode(CameraController.Is2DMode);

            LanManager.OnPeerConnected += HandleLanConnected;
            LanManager.OnPeerDisconnected += HandleLanDisconnected;
            LanManager.OnPacketReceived += HandleNetworkPacket;

            OnlineManager.OnMatchFound += HandleOnlineMatchFound;
            OnlineManager.OnErrorOrDisconnected += HandleOnlineDisconnected;
            OnlineManager.OnPacketReceived += HandleNetworkPacket;

            EnterMainMenu();
        }

        private void HandleViewModeChanged(bool is2D)
        {
            SceneBuilder.Set2DMode(is2D);
            Sound?.PlayClick();
        }

        public void EnterMainMenu()
        {
            StopAllCoroutines();
            LanManager.Disconnect();
            OnlineManager.Disconnect();
            ReloadAdminConfigIfChanged(force: true);
            CurrentState = GameState.MainMenu;
            InputLocked = false;
            SceneBuilder.HidePlacementGhost();
            SceneBuilder.ShowAdminShipShowcase(null, false);
            SceneBuilder.SetBoardsVisible(true);

            // Display a nice demo fleet on the background boards
            Player1Board.AutoPlaceFleet(new System.Random(101));
            Player2Board.AutoPlaceFleet(new System.Random(202));
            SceneBuilder.RefreshBoards(Player1Board, Player2Board, AdminConfig, showPlayerShips: true, revealAllEnemyShips: true);
            CameraController.SetFocus(CameraFocusTarget.Overview);
            StatusBanner = "Battleship International Rules (10x10)";
        }

        public void StartVsAI(AIDifficulty difficulty)
        {
            SelectedDifficulty = difficulty;
            CurrentMode = GameMode.VsAI;
            _ai = new BattleshipAI(difficulty);
            BeginNewMatch();
        }

        public void StartHotseat()
        {
            CurrentMode = GameMode.Hotseat;
            ActiveHotseatPlayer = 1;
            BeginNewMatch();
        }

        public void OpenLanLobby()
        {
            StopAllCoroutines();
            LanManager.Disconnect();
            OnlineManager.Disconnect();
            CurrentState = GameState.LanLobby;
            SceneBuilder.HidePlacementGhost();
            SceneBuilder.ShowAdminShipShowcase(null, false);
            CameraController.SetFocus(CameraFocusTarget.Overview);
            StatusBanner = "LAN / Direct IP Multiplayer";
        }

        public void OpenOnlineLobby()
        {
            StopAllCoroutines();
            LanManager.Disconnect();
            OnlineManager.Disconnect();
            CurrentState = GameState.OnlineLobby;
            SceneBuilder.HidePlacementGhost();
            SceneBuilder.ShowAdminShipShowcase(null, false);
            CameraController.SetFocus(CameraFocusTarget.Overview);
            StatusBanner = "Online Multiplayer (เล่นผ่านอินเทอร์เน็ต)";
        }

        public void OnlineCreateRoom(string serverUrl)
        {
            CurrentMode = GameMode.OnlineHost;
            OnlineManager.CreateRoom(serverUrl);
        }

        public void OnlineJoinRoom(string serverUrl, string roomCode)
        {
            CurrentMode = GameMode.OnlineClient;
            OnlineManager.JoinRoom(serverUrl, roomCode);
        }

        public void OnlineQuickMatch(string serverUrl)
        {
            CurrentMode = GameMode.OnlineClient;
            OnlineManager.QuickMatch(serverUrl);
        }

        private void SendNetworkPacket(NetPacket pkt)
        {
            if (IsOnlineMode)
                OnlineManager.SendPacket(pkt);
            else
                LanManager.SendPacket(pkt);
        }

        public void HostLanGame(int port)
        {
            CurrentMode = GameMode.LanHost;
            LanManager.StartHost(port);
        }

        public void JoinLanGame(string ip, int port)
        {
            CurrentMode = GameMode.LanClient;
            LanManager.ConnectToHost(ip, port);
        }

        private void BeginNewMatch()
        {
            StopAllCoroutines();
            Player1Board.Clear();
            Player2Board.Clear();
            LocalReadySent = false;
            RemoteReadyReceived = false;
            InputLocked = false;
            ActiveHotseatPlayer = 1;
            SelectedShipToPlace = ShipType.Carrier;
            CurrentOrientation = Orientation.Horizontal;

            SceneBuilder.ShowAdminShipShowcase(null, false);
            SceneBuilder.SetBoardsVisible(true);

            if (CurrentMode == GameMode.VsAI)
            {
                Player2Board.AutoPlaceFleet();
                _ai?.Reset();
            }

            CurrentState = GameState.Placement;
            StatusBanner = CurrentMode == GameMode.Hotseat
                ? "Player 1: วางเรือทั้ง 5 ลำ (กด R เพื่อหมุนเรือ)"
                : "วางเรือทั้ง 5 ลำบนกระดานซ้าย (กด R เพื่อหมุนเรือ)";

            CameraController.SetFocus(CameraFocusTarget.PlayerBoard);
            RefreshCurrentVisuals();
        }

        // ========================
        // LIVE CONFIG SYNC & EXIT
        // ========================
        public void ReloadAdminConfigIfChanged(bool force = false)
        {
            var latest = AdminConfigStorage.GetLastWriteTimeUtc();
            if (!force && latest == _lastConfigWriteUtc) return;

            _lastConfigWriteUtc = latest;
            AdminConfig = AdminConfigStorage.Load();
            if (SceneBuilder != null)
            {
                SceneBuilder.ApplySceneTheme(AdminConfig.SceneTheme);
                RefreshCurrentVisuals();
            }
        }

        public void QuitGame()
        {
            Sound?.PlayClick();
            LanManager?.Disconnect();
            OnlineManager?.Disconnect();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ========================
        // PLACEMENT PHASE ACTIONS
        // ========================
        public BoardModel GetCurrentPlacementBoard()
        {
            if (CurrentMode == GameMode.Hotseat && ActiveHotseatPlayer == 2)
                return Player2Board;
            return Player1Board;
        }

        public void RotateSelectedShip()
        {
            CurrentOrientation = CurrentOrientation == Orientation.Horizontal
                ? Orientation.Vertical
                : Orientation.Horizontal;
            Sound?.PlayClick();
        }

        public void RandomizeCurrentPlacement()
        {
            if (CurrentState != GameState.Placement) return;
            GetCurrentPlacementBoard().AutoPlaceFleet();
            Sound?.PlayClick();
            RefreshCurrentVisuals();
        }

        public void ClearCurrentPlacement()
        {
            if (CurrentState != GameState.Placement) return;
            GetCurrentPlacementBoard().Clear();
            SelectedShipToPlace = ShipType.Carrier;
            Sound?.PlayClick();
            RefreshCurrentVisuals();
        }

        public void ConfirmPlacementReady()
        {
            if (CurrentState != GameState.Placement) return;
            var board = GetCurrentPlacementBoard();
            if (!board.IsFleetComplete())
            {
                StatusBanner = "กรุณาวางเรือให้ครบทั้ง 5 ลำก่อนเริ่มเกม!";
                return;
            }

            Sound?.PlayClick();
            SceneBuilder.HidePlacementGhost();

            if (CurrentMode == GameMode.VsAI)
            {
                CurrentState = GameState.Battle;
                IsLocalTurn = true;
                StatusBanner = "ตาของคุณ! คลิกที่กระดานศัตรู (ขวา) เพื่อยิง";
                CameraController.SetFocus(CameraFocusTarget.Overview);
                RefreshCurrentVisuals();
            }
            else if (CurrentMode == GameMode.Hotseat)
            {
                if (ActiveHotseatPlayer == 1)
                {
                    TriggerHotseatHandoff("ส่งเครื่องให้ Player 2 เพื่อวางเรือทั้ง 5 ลำ", () =>
                    {
                        ActiveHotseatPlayer = 2;
                        SelectedShipToPlace = ShipType.Carrier;
                        CurrentState = GameState.Placement;
                        StatusBanner = "Player 2: วางเรือทั้ง 5 ลำ";
                        CameraController.SetFocus(CameraFocusTarget.PlayerBoard);
                        RefreshCurrentVisuals();
                    });
                }
                else
                {
                    TriggerHotseatHandoff("วางเรือครบทั้ง 2 ฝ่ายแล้ว! ส่งเครื่องให้ Player 1 เริ่มยิงก่อน", () =>
                    {
                        ActiveHotseatPlayer = 1;
                        IsLocalTurn = true;
                        CurrentState = GameState.Battle;
                        StatusBanner = "ตาของ Player 1! ยิงที่กระดานขวา";
                        CameraController.SetFocus(CameraFocusTarget.Overview);
                        RefreshCurrentVisuals();
                    });
                }
            }
            else if (IsNetworkMode)
            {
                LocalReadySent = true;
                SendNetworkPacket(new NetPacket { type = "READY" });
                CheckNetworkBattleStart();
            }
        }

        private void CheckNetworkBattleStart()
        {
            if (LocalReadySent && RemoteReadyReceived)
            {
                CurrentState = GameState.Battle;
                IsLocalTurn = IsNetworkHost; // Host goes first
                StatusBanner = IsLocalTurn
                    ? "เริ่มรบ! ตาของคุณ (Host) ยิงที่กระดานขวา"
                    : "เริ่มรบ! รอเพื่อนยิงก่อน...";
                CameraController.SetFocus(CameraFocusTarget.Overview);
                RefreshCurrentVisuals();
            }
            else
            {
                StatusBanner = "พร้อมแล้ว! กำลังรอเพื่อนวางเรือให้ครบ...";
            }
        }

        private void TriggerHotseatHandoff(string prompt, System.Action onContinue)
        {
            HandoffPrompt = prompt;
            _pendingHandoffAction = onContinue;
            CurrentState = GameState.HotseatHandoff;
            SceneBuilder.RefreshBoards(null, null, AdminConfig, false, false);
        }

        public void ContinueFromHotseatHandoff()
        {
            if (CurrentState != GameState.HotseatHandoff) return;
            Sound?.PlayClick();
            var act = _pendingHandoffAction;
            _pendingHandoffAction = null;
            act?.Invoke();
        }

        // ========================
        // UPDATE & INPUT RAYCASTING
        // ========================
        private void Update()
        {
            // Periodically pick up edits saved by the separate Battleship Admin program
            if (Time.time >= _nextConfigPollTime)
            {
                _nextConfigPollTime = Time.time + 1.5f;
                if (CurrentState == GameState.MainMenu || CurrentState == GameState.LanLobby || CurrentState == GameState.OnlineLobby)
                {
                    ReloadAdminConfigIfChanged(force: false);
                }
            }

            // Global shortcuts
            if (Input.GetKeyDown(KeyCode.V))
            {
                CameraController.ToggleViewMode();
            }

            if (CurrentState == GameState.Placement)
            {
                if (Input.GetKeyDown(KeyCode.R)) RotateSelectedShip();
                if (Input.GetKeyDown(KeyCode.Space)) RandomizeCurrentPlacement();
            }

            if (CurrentState != GameState.Placement && CurrentState != GameState.Battle)
            {
                ClearHover();
                return;
            }

            if (InputLocked)
            {
                ClearHover();
                return;
            }

            HandleBoardPointerInput();
        }

        private void ClearHover()
        {
            if (_hoveredCell != null)
            {
                _hoveredCell.SetHovered(false);
                _hoveredCell = null;
            }
            SceneBuilder.HidePlacementGhost();
        }

        private void HandleBoardPointerInput()
        {
            var cam = Camera.main;
            if (cam == null) return;

            // Avoid clicking through IMGUI panels on top/side
            if (BattleshipUI.IsPointerOverUI())
            {
                ClearHover();
                return;
            }

            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            BoardCellView hitCell = null;
            if (Physics.Raycast(ray, out RaycastHit hit, 120f))
            {
                hitCell = hit.collider.GetComponent<BoardCellView>();
            }

            if (_hoveredCell != hitCell)
            {
                if (_hoveredCell != null) _hoveredCell.SetHovered(false);
                _hoveredCell = hitCell;
                if (_hoveredCell != null) _hoveredCell.SetHovered(true);
            }

            if (CurrentState == GameState.Placement)
            {
                if (hitCell != null && !hitCell.IsEnemyBoard)
                {
                    var board = GetCurrentPlacementBoard();
                    bool valid = board.CanPlaceShip(SelectedShipToPlace, hitCell.GridX, hitCell.GridY, CurrentOrientation);
                    SceneBuilder.ShowPlacementGhost(SelectedShipToPlace, hitCell.GridX, hitCell.GridY, CurrentOrientation, valid, AdminConfig);

                    if (Input.GetMouseButtonDown(0) && valid)
                    {
                        board.PlaceShip(SelectedShipToPlace, hitCell.GridX, hitCell.GridY, CurrentOrientation);
                        Sound?.PlayClick();
                        SelectNextUnplacedShip(board);
                        RefreshCurrentVisuals();
                    }
                }
                else
                {
                    SceneBuilder.HidePlacementGhost();
                }
            }
            else if (CurrentState == GameState.Battle)
            {
                if (hitCell != null && hitCell.IsEnemyBoard && IsLocalTurn && Input.GetMouseButtonDown(0))
                {
                    AttemptPlayerFire(hitCell.GridX, hitCell.GridY);
                }
            }
        }

        private void SelectNextUnplacedShip(BoardModel board)
        {
            foreach (var st in BattleshipRules.StandardFleet)
            {
                if (!board.HasShip(st))
                {
                    SelectedShipToPlace = st;
                    return;
                }
            }
        }

        // ========================
        // BATTLE RESOLUTION
        // ========================
        private void AttemptPlayerFire(int x, int y)
        {
            if (IsNetworkMode)
            {
                var existing = Player2Board.GetCell(x, y);
                if (existing == CellState.Miss || existing == CellState.Hit || existing == CellState.Sunk)
                    return;

                InputLocked = true;
                IsLocalTurn = false;
                Sound?.PlayCannon();
                StatusBanner = $"ยิงพิกัด {(char)('A' + x)}{y + 1}... รอผลจากคู่ต่อสู้";
                SendNetworkPacket(new NetPacket { type = "FIRE", x = x, y = y });
                return;
            }

            BoardModel targetBoard = (CurrentMode == GameMode.Hotseat && ActiveHotseatPlayer == 2)
                ? Player1Board
                : Player2Board;

            var previewState = targetBoard.GetCell(x, y);
            if (previewState == CellState.Miss || previewState == CellState.Hit || previewState == CellState.Sunk)
                return;

            InputLocked = true;
            Sound?.PlayCannon();

            var result = targetBoard.ReceiveShot(x, y);
            bool isHit = result.Outcome == ShotOutcome.Hit || result.Outcome == ShotOutcome.Sunk || result.Outcome == ShotOutcome.Victory;

            SceneBuilder.SpawnShotEffect(true, x, y, isHit, () =>
            {
                PlayOutcomeAudio(result.Outcome);
                RefreshCurrentVisuals();

                if (result.Outcome == ShotOutcome.Victory)
                {
                    string winner = CurrentMode == GameMode.Hotseat
                        ? $"Player {ActiveHotseatPlayer} ชนะ!"
                        : "คุณชนะ! จมกองเรือศัตรูครบทั้ง 5 ลำ";
                    EndGame(winner);
                    return;
                }

                string coord = $"{(char)('A' + x)}{y + 1}";
                StatusBanner = FormatOutcomeBanner("คุณ", coord, result);

                if (CurrentMode == GameMode.VsAI)
                {
                    IsLocalTurn = false;
                    StartCoroutine(ExecuteAITurnRoutine());
                }
                else if (CurrentMode == GameMode.Hotseat)
                {
                    StartCoroutine(DelayedHotseatTurnSwitch());
                }
            });
        }

        private IEnumerator ExecuteAITurnRoutine()
        {
            yield return new WaitForSeconds(0.65f);

            var shot = _ai.ChooseNextShot();
            Sound?.PlayCannon();

            var result = Player1Board.ReceiveShot(shot.x, shot.y);
            _ai.NotifyShotResult(result);

            bool isHit = result.Outcome == ShotOutcome.Hit || result.Outcome == ShotOutcome.Sunk || result.Outcome == ShotOutcome.Victory;

            SceneBuilder.SpawnShotEffect(false, shot.x, shot.y, isHit, () =>
            {
                PlayOutcomeAudio(result.Outcome);
                RefreshCurrentVisuals();

                if (result.Outcome == ShotOutcome.Victory)
                {
                    EndGame("AI ชนะ! กองเรือของคุณถูกจมทั้งหมด");
                    return;
                }

                string coord = $"{(char)('A' + shot.x)}{shot.y + 1}";
                StatusBanner = FormatOutcomeBanner("AI", coord, result) + " — ตาของคุณ!";
                IsLocalTurn = true;
                InputLocked = false;
            });
        }

        private IEnumerator DelayedHotseatTurnSwitch()
        {
            yield return new WaitForSeconds(0.95f);
            int nextPlayer = ActiveHotseatPlayer == 1 ? 2 : 1;
            TriggerHotseatHandoff($"ตาต่อไปของ Player {nextPlayer} — ส่งเครื่องแล้วกดปุ่มเพื่อดำเนินการต่อ", () =>
            {
                ActiveHotseatPlayer = nextPlayer;
                IsLocalTurn = true;
                InputLocked = false;
                CurrentState = GameState.Battle;
                StatusBanner = $"ตาของ Player {ActiveHotseatPlayer}! ยิงที่กระดานขวา";
                RefreshCurrentVisuals();
            });
        }

        // ========================
        // NETWORK (LAN + ONLINE) CALLBACKS
        // ========================
        private void HandleLanConnected()
        {
            if (CurrentMode == GameMode.LanHost)
            {
                // Host shares its Admin scene & ship shape config so both players see the same custom visuals!
                SendNetworkPacket(new NetPacket
                {
                    type = "SYNC_ADMIN",
                    payload = AdminConfigStorage.SerializeCompact(AdminConfig)
                });
            }
            BeginNewMatch();
        }

        private void HandleOnlineMatchFound(bool isHost, string roomCode)
        {
            CurrentMode = isHost ? GameMode.OnlineHost : GameMode.OnlineClient;
            if (isHost)
            {
                SendNetworkPacket(new NetPacket
                {
                    type = "SYNC_ADMIN",
                    payload = AdminConfigStorage.SerializeCompact(AdminConfig)
                });
            }
            BeginNewMatch();
        }

        private void HandleLanDisconnected(string reason)
        {
            if (CurrentState != GameState.MainMenu && CurrentState != GameState.LanLobby)
            {
                StatusBanner = $"การเชื่อมต่อหลุด: {reason}";
                CurrentState = GameState.LanLobby;
                InputLocked = false;
            }
        }

        private void HandleOnlineDisconnected(string reason)
        {
            if (CurrentState != GameState.MainMenu && CurrentState != GameState.OnlineLobby)
            {
                StatusBanner = $"ออนไลน์หลุดการเชื่อมต่อ: {reason}";
                CurrentState = GameState.OnlineLobby;
                InputLocked = false;
            }
        }

        private void HandleNetworkPacket(NetPacket pkt)
        {
            switch (pkt.type)
            {
                case "SYNC_ADMIN":
                    if (!string.IsNullOrEmpty(pkt.payload))
                    {
                        AdminConfig = AdminConfigStorage.Deserialize(pkt.payload);
                        SceneBuilder.ApplySceneTheme(AdminConfig.SceneTheme);
                        RefreshCurrentVisuals();
                    }
                    break;

                case "READY":
                    RemoteReadyReceived = true;
                    if (CurrentState == GameState.Placement)
                        CheckNetworkBattleStart();
                    break;

                case "FIRE":
                    {
                        var result = Player1Board.ReceiveShot(pkt.x, pkt.y);
                        bool isHit = result.Outcome == ShotOutcome.Hit || result.Outcome == ShotOutcome.Sunk || result.Outcome == ShotOutcome.Victory;

                        // Send result back immediately
                        var reply = new NetPacket
                        {
                            type = "SHOT_RESULT",
                            x = pkt.x,
                            y = pkt.y,
                            outcome = (int)result.Outcome,
                            sunkShipType = (int)result.SunkShipType,
                            sunkOriginX = result.SunkShip != null ? result.SunkShip.OriginX : 0,
                            sunkOriginY = result.SunkShip != null ? result.SunkShip.OriginY : 0,
                            sunkOrientation = result.SunkShip != null ? (int)result.SunkShip.Orientation : 0
                        };
                        SendNetworkPacket(reply);

                        Sound?.PlayCannon();
                        SceneBuilder.SpawnShotEffect(false, pkt.x, pkt.y, isHit, () =>
                        {
                            PlayOutcomeAudio(result.Outcome);
                            RefreshCurrentVisuals();
                            if (result.Outcome == ShotOutcome.Victory)
                            {
                                EndGame("เพื่อนของคุณชนะ! กองเรือของคุณถูกจมทั้งหมด");
                            }
                            else
                            {
                                string coord = $"{(char)('A' + pkt.x)}{pkt.y + 1}";
                                StatusBanner = FormatOutcomeBanner("เพื่อน", coord, result) + " — ตาของคุณ!";
                                IsLocalTurn = true;
                                InputLocked = false;
                            }
                        });
                    }
                    break;

                case "SHOT_RESULT":
                    {
                        var outcome = (ShotOutcome)pkt.outcome;
                        bool isHit = outcome == ShotOutcome.Hit || outcome == ShotOutcome.Sunk || outcome == ShotOutcome.Victory;

                        if (outcome == ShotOutcome.Miss)
                        {
                            Player2Board.SetObservedCell(pkt.x, pkt.y, CellState.Miss);
                        }
                        else if (outcome == ShotOutcome.Hit)
                        {
                            Player2Board.SetObservedCell(pkt.x, pkt.y, CellState.Hit);
                        }
                        else if (outcome == ShotOutcome.Sunk || outcome == ShotOutcome.Victory)
                        {
                            var st = (ShipType)pkt.sunkShipType;
                            var ori = (Orientation)pkt.sunkOrientation;
                            Player2Board.PlaceShip(st, pkt.sunkOriginX, pkt.sunkOriginY, ori);
                            if (Player2Board.Ships.TryGetValue(st, out var sp))
                            {
                                foreach (var c in sp.GetCells())
                                {
                                    sp.HitCells.Add(c);
                                    Player2Board.SetObservedCell(c.x, c.y, CellState.Sunk);
                                }
                            }
                        }

                        SceneBuilder.SpawnShotEffect(true, pkt.x, pkt.y, isHit, () =>
                        {
                            PlayOutcomeAudio(outcome);
                            RefreshCurrentVisuals();
                            if (outcome == ShotOutcome.Victory)
                            {
                                EndGame("คุณชนะ! จมกองเรือเพื่อนครบทั้ง 5 ลำ");
                            }
                            else
                            {
                                var sr = new ShotResult { X = pkt.x, Y = pkt.y, Outcome = outcome, SunkShipType = (ShipType)pkt.sunkShipType };
                                string coord = $"{(char)('A' + pkt.x)}{pkt.y + 1}";
                                StatusBanner = FormatOutcomeBanner("คุณ", coord, sr) + " — รอเพื่อนยิง...";
                                IsLocalTurn = false;
                                InputLocked = false;
                            }
                        });
                    }
                    break;

                case "REMATCH":
                    BeginNewMatch();
                    break;
            }
        }

        public void RequestRematch()
        {
            Sound?.PlayClick();
            if (IsNetworkMode)
            {
                SendNetworkPacket(new NetPacket { type = "REMATCH" });
            }
            BeginNewMatch();
        }

        private void EndGame(string winnerMessage)
        {
            CurrentState = GameState.GameOver;
            WinnerText = winnerMessage;
            StatusBanner = winnerMessage;
            InputLocked = false;
            IsLocalTurn = false;
            SceneBuilder.RefreshBoards(Player1Board, Player2Board, AdminConfig, showPlayerShips: true, revealAllEnemyShips: true);
        }

        public void RefreshCurrentVisuals()
        {
            if (CurrentMode == GameMode.Hotseat && ActiveHotseatPlayer == 2)
            {
                // Swap perspective so active player's own fleet is always on the Left board!
                SceneBuilder.RefreshBoards(
                    playerBoard: Player2Board,
                    enemyBoard: Player1Board,
                    adminConfig: AdminConfig,
                    showPlayerShips: true,
                    revealAllEnemyShips: CurrentState == GameState.GameOver);
            }
            else
            {
                SceneBuilder.RefreshBoards(
                    playerBoard: Player1Board,
                    enemyBoard: Player2Board,
                    adminConfig: AdminConfig,
                    showPlayerShips: true,
                    revealAllEnemyShips: CurrentState == GameState.GameOver);
            }
        }

        private void PlayOutcomeAudio(ShotOutcome outcome)
        {
            if (Sound == null) return;
            switch (outcome)
            {
                case ShotOutcome.Miss: Sound.PlaySplash(); break;
                case ShotOutcome.Hit: Sound.PlayHit(); break;
                case ShotOutcome.Sunk:
                case ShotOutcome.Victory: Sound.PlaySunk(); break;
            }
        }

        private string FormatOutcomeBanner(string shooter, string coord, ShotResult result)
        {
            switch (result.Outcome)
            {
                case ShotOutcome.Miss: return $"{shooter} ยิง {coord}: พลาด (MISS)";
                case ShotOutcome.Hit: return $"{shooter} ยิง {coord}: โดนเป้าหมาย! (HIT)";
                case ShotOutcome.Sunk: return $"{shooter} ยิง {coord}: จมเรือ {BattleshipRules.GetShipShortName(result.SunkShipType)}! (SUNK)";
                case ShotOutcome.Victory: return $"{shooter} ยิง {coord}: จมเรือลำสุดท้าย!";
                default: return "";
            }
        }
    }
}
