using System.Collections.Generic;
using Battleship.Config;
using Battleship.Core;
using Battleship.Game;
using Battleship.Visuals;
using UnityEngine;

namespace Battleship.UI
{
    /// <summary>
    /// Full bilingual (Thai/English) IMGUI interface for Main Menu, Placement, Battle HUD,
    /// LAN Lobby, Hotseat Handoff, Game Over, and Live Admin Scene & Ship Shape Editor.
    /// </summary>
    public class BattleshipUI : MonoBehaviour
    {
        private BattleshipGameManager _gm;

        private static readonly List<Rect> _uiBlockerRects = new List<Rect>();

        // UI state
        private string _joinIp = "127.0.0.1";
        private string _portText = "7777";
        private string _onlineServerUrl = "";
        private string _onlineRoomCodeInput = "";
        private bool _showRulesModal = false;

        // Cached textures & styles
        private Font _thaiFont;
        private Texture2D _texPanelBg;
        private Texture2D _texPanelDark;
        private Texture2D _texBtnNormal;
        private Texture2D _texBtnHover;
        private Texture2D _texBtnAccent;
        private Texture2D _texBtnDanger;
        private Texture2D _texBtnSuccess;
        private bool _stylesInitialized;

        private GUIStyle _panelStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallLabelStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _btnAccentStyle;
        private GUIStyle _btnSuccessStyle;
        private GUIStyle _btnDangerStyle;
        private GUIStyle _textFieldStyle;

        public static bool IsPointerOverUI()
        {
            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            for (int i = 0; i < _uiBlockerRects.Count; i++)
            {
                if (_uiBlockerRects[i].Contains(guiMouse))
                    return true;
            }
            return false;
        }

        private void Awake()
        {
            _gm = GetComponent<BattleshipGameManager>();
        }

        private void Start()
        {
            if (_gm != null && _gm.OnlineManager != null)
                _onlineServerUrl = _gm.OnlineManager.SavedServerUrl;
            else
                _onlineServerUrl = "ws://127.0.0.1:8765";
        }

        private void EnsureStyles()
        {
            if (_stylesInitialized) return;
            _stylesInitialized = true;

            _thaiFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Leelawadee UI", "Tahoma", "Segoe UI", "Arial" }, 15);

            _texPanelBg = MakeTex(new Color(0.06f, 0.11f, 0.17f, 0.90f));
            _texPanelDark = MakeTex(new Color(0.03f, 0.06f, 0.10f, 0.94f));
            _texBtnNormal = MakeTex(new Color(0.14f, 0.24f, 0.35f, 0.95f));
            _texBtnHover = MakeTex(new Color(0.20f, 0.35f, 0.50f, 0.98f));
            _texBtnAccent = MakeTex(new Color(0.09f, 0.52f, 0.78f, 0.98f));
            _texBtnSuccess = MakeTex(new Color(0.13f, 0.58f, 0.34f, 0.98f));
            _texBtnDanger = MakeTex(new Color(0.72f, 0.20f, 0.20f, 0.98f));

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = { background = _texPanelBg, textColor = Color.white },
                padding = new RectOffset(14, 14, 12, 12),
                font = _thaiFont
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                font = _thaiFont,
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.85f, 0.96f, 1f) }
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                font = _thaiFont,
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.45f, 0.85f, 1f) }
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                font = _thaiFont,
                fontSize = 14,
                wordWrap = true,
                normal = { textColor = new Color(0.92f, 0.95f, 0.98f) }
            };

            _smallLabelStyle = new GUIStyle(GUI.skin.label)
            {
                font = _thaiFont,
                fontSize = 12,
                wordWrap = true,
                normal = { textColor = new Color(0.74f, 0.83f, 0.90f) }
            };

            _btnStyle = CreateButtonStyle(_texBtnNormal, _texBtnHover);
            _btnAccentStyle = CreateButtonStyle(_texBtnAccent, _texBtnHover);
            _btnSuccessStyle = CreateButtonStyle(_texBtnSuccess, _texBtnHover);
            _btnDangerStyle = CreateButtonStyle(_texBtnDanger, _texBtnHover);

            _textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                font = _thaiFont,
                fontSize = 14,
                normal = { textColor = Color.white, background = _texPanelDark },
                focused = { textColor = Color.white, background = _texPanelDark },
                padding = new RectOffset(8, 8, 6, 6)
            };
        }

        private GUIStyle CreateButtonStyle(Texture2D normalTex, Texture2D hoverTex)
        {
            return new GUIStyle(GUI.skin.button)
            {
                font = _thaiFont,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { background = normalTex, textColor = Color.white },
                hover = { background = hoverTex, textColor = Color.white },
                active = { background = _texPanelDark, textColor = new Color(0.7f, 0.95f, 1f) },
                padding = new RectOffset(10, 10, 7, 7)
            };
        }

        private Texture2D MakeTex(Color col)
        {
            var tex = new Texture2D(2, 2);
            var pixels = new[] { col, col, col, col };
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        private void RegisterBlocker(Rect r) => _uiBlockerRects.Add(r);

        private void OnGUI()
        {
            if (_gm == null) return;
            EnsureStyles();
            _uiBlockerRects.Clear();

            DrawTopBar();

            switch (_gm.CurrentState)
            {
                case GameState.MainMenu:
                    DrawMainMenu();
                    break;
                case GameState.LanLobby:
                    DrawLanLobby();
                    break;
                case GameState.OnlineLobby:
                    DrawOnlineLobby();
                    break;
                case GameState.Placement:
                    DrawPlacementPanel();
                    break;
                case GameState.HotseatHandoff:
                    DrawHotseatHandoff();
                    break;
                case GameState.Battle:
                    DrawBattleHud();
                    break;
                case GameState.GameOver:
                    DrawBattleHud();
                    DrawGameOverOverlay();
                    break;
            }

            if (_showRulesModal)
                DrawRulesModal();
        }

        private void DrawTopBar()
        {
            Rect topRect = new Rect(0, 0, Screen.width, 48);
            RegisterBlocker(topRect);
            GUI.Box(topRect, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(10, 6, Screen.width - 20, 36));
            GUILayout.BeginHorizontal();

            // Left: View Mode Toggle (2D / 3D)
            string viewLabel = _gm.CameraController.Is2DMode ? "มุมมอง: 2D (กด V สลับ 3D)" : "มุมมอง: 3D (กด V สลับ 2D)";
            if (GUILayout.Button(viewLabel, _btnAccentStyle, GUILayout.Width(205), GUILayout.Height(34)))
            {
                _gm.CameraController.ToggleViewMode();
            }

            // Camera Focus Quick Buttons (useful in 3D or 2D)
            if (_gm.CurrentState == GameState.Battle || _gm.CurrentState == GameState.Placement)
            {
                if (GUILayout.Button("ภาพรวม", _btnStyle, GUILayout.Width(72), GUILayout.Height(34)))
                    _gm.CameraController.SetFocus(CameraFocusTarget.Overview);
                if (GUILayout.Button("กองเรือเรา", _btnStyle, GUILayout.Width(82), GUILayout.Height(34)))
                    _gm.CameraController.SetFocus(CameraFocusTarget.PlayerBoard);
                if (GUILayout.Button("เรดาร์ศัตรู", _btnStyle, GUILayout.Width(82), GUILayout.Height(34)))
                    _gm.CameraController.SetFocus(CameraFocusTarget.EnemyBoard);
            }

            GUILayout.FlexibleSpace();
            GUILayout.Label(_gm.StatusBanner, _headerStyle, GUILayout.Height(34));
            GUILayout.FlexibleSpace();

            if (GUILayout.Button(_gm.Sound.Muted ? "เสียง: ปิด" : "เสียง: เปิด", _btnStyle, GUILayout.Width(86), GUILayout.Height(34)))
            {
                _gm.Sound.Muted = !_gm.Sound.Muted;
            }

            if (GUILayout.Button("กติกาสากล", _btnStyle, GUILayout.Width(86), GUILayout.Height(34)))
            {
                _showRulesModal = !_showRulesModal;
            }

            if (_gm.CurrentState != GameState.MainMenu)
            {
                if (GUILayout.Button("เมนูหลัก", _btnStyle, GUILayout.Width(80), GUILayout.Height(34)))
                {
                    _gm.EnterMainMenu();
                }
            }

            if (GUILayout.Button("ออกเกม", _btnDangerStyle, GUILayout.Width(76), GUILayout.Height(34)))
            {
                _gm.QuitGame();
            }

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawMainMenu()
        {
            float w = 450f;
            float h = 440f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + 16f, w, h);
            RegisterBlocker(r);

            GUI.Box(r, GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 18, r.width - 40, r.height - 36));

            GUILayout.Label("BATTLESHIP 3D / 2D", _titleStyle);
            GUILayout.Label("เกมเรือรบ กติกาสากล (10x10 • เรือ 5 ลำ)", _smallLabelStyle);
            GUILayout.Space(14);

            GUILayout.Label("1. เล่นกับ AI (Single Player)", _headerStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("AI ง่าย (Easy)", _btnAccentStyle, GUILayout.Height(38)))
                _gm.StartVsAI(AIDifficulty.Easy);
            if (GUILayout.Button("AI กลาง (Medium)", _btnAccentStyle, GUILayout.Height(38)))
                _gm.StartVsAI(AIDifficulty.Medium);
            if (GUILayout.Button("AI ยาก (Hard)", _btnAccentStyle, GUILayout.Height(38)))
                _gm.StartVsAI(AIDifficulty.Hard);
            GUILayout.EndHorizontal();

            GUILayout.Space(16);
            GUILayout.Label("2. เล่นกับเพื่อน (Online / LAN / เครื่องเดียวกัน)", _headerStyle);
            if (GUILayout.Button("เล่นผ่านอินเทอร์เน็ต (Online — รหัสห้อง / Quick Match)", _btnSuccessStyle, GUILayout.Height(42)))
            {
                _onlineServerUrl = _gm.OnlineManager.SavedServerUrl;
                _gm.OpenOnlineLobby();
            }
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("เล่นผ่าน LAN / IP", _btnStyle, GUILayout.Height(38)))
                _gm.OpenLanLobby();
            if (GUILayout.Button("เล่นเครื่องเดียวกัน (Pass & Play)", _btnStyle, GUILayout.Height(38)))
                _gm.StartHotseat();
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.Label("Tip: กด V สลับมุมมอง 2D/3D • คลิกขวาค้างหมุนกล้อง 3D • ล้อเมาส์ซูม", _smallLabelStyle);
            GUILayout.Space(8);

            if (GUILayout.Button("ออกจากเกม (Exit Game)", _btnDangerStyle, GUILayout.Height(42)))
            {
                _gm.QuitGame();
            }

            GUILayout.EndArea();
        }

        private void DrawLanLobby()
        {
            float w = 460f;
            float h = 360f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + 16f, w, h);
            RegisterBlocker(r);

            GUI.Box(r, GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 18, r.width - 40, r.height - 36));

            GUILayout.Label("LAN / Direct IP Multiplayer", _titleStyle);
            GUILayout.Space(8);
            GUILayout.Label($"IP ของเครื่องคุณ: {_gm.LanManager.LocalIPAddress}", _headerStyle);
            GUILayout.Label($"สถานะ: {_gm.LanManager.StatusText}", _labelStyle);
            GUILayout.Space(12);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Port:", _labelStyle, GUILayout.Width(50));
            _portText = GUILayout.TextField(_portText, _textFieldStyle, GUILayout.Width(90));
            GUILayout.Space(10);
            if (GUILayout.Button("สร้างห้อง (Host Game)", _btnSuccessStyle, GUILayout.Height(36)))
            {
                int port = int.TryParse(_portText, out int p) ? p : 7777;
                _gm.HostLanGame(port);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(14);
            GUILayout.Label("เข้าร่วมห้องเพื่อน (Join Game):", _headerStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Host IP:", _labelStyle, GUILayout.Width(65));
            _joinIp = GUILayout.TextField(_joinIp, _textFieldStyle, GUILayout.Width(175));
            if (GUILayout.Button("เชื่อมต่อ (Join)", _btnAccentStyle, GUILayout.Height(36)))
            {
                int port = int.TryParse(_portText, out int p) ? p : 7777;
                _gm.JoinLanGame(_joinIp, port);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(14);
            GUILayout.Label("หมายเหตุ: เมื่อ Host เชื่อมต่อสำเร็จ ระบบจะส่งธีมฉากและรูปร่างเรือที่ Admin ปรับแต่งไว้ไปยังเครื่องเพื่อนโดยอัตโนมัติ (กติกาสากล 10x10 คงเดิม)", _smallLabelStyle);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("ยกเลิก / กลับเมนูหลัก", _btnDangerStyle, GUILayout.Height(36)))
            {
                _gm.EnterMainMenu();
            }

            GUILayout.EndArea();
        }

        private void DrawOnlineLobby()
        {
            float w = 520f;
            float h = 470f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f + 16f, w, h);
            RegisterBlocker(r);

            GUI.Box(r, GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 18, r.width - 40, r.height - 36));

            GUILayout.Label("ONLINE MULTIPLAYER (เล่นผ่านเน็ต)", _titleStyle);
            GUILayout.Label("เล่นข้ามเน็ตได้ทั่วโลกผ่าน WebSocket Relay ไม่ต้อง Forward Port", _smallLabelStyle);
            GUILayout.Space(10);

            GUILayout.Label("Relay Server URL (ws:// หรือ wss://):", _headerStyle);
            _onlineServerUrl = GUILayout.TextField(_onlineServerUrl, _textFieldStyle);
            GUILayout.Label("ตัวอย่าง: wss://your-app.onrender.com หรือ ws://127.0.0.1:8765 (ทดสอบในเครื่อง)", _smallLabelStyle);

            GUILayout.Space(10);
            GUILayout.Label($"สถานะ: {_gm.OnlineManager.StatusText}", _labelStyle);

            if (!string.IsNullOrEmpty(_gm.OnlineManager.CurrentRoomCode))
            {
                GUILayout.Space(6);
                GUILayout.BeginHorizontal(_panelStyle);
                GUILayout.Label($"รหัสห้องของคุณ:  {_gm.OnlineManager.CurrentRoomCode}", _headerStyle);
                if (GUILayout.Button("คัดลอกรหัส", _btnAccentStyle, GUILayout.Width(105)))
                {
                    GUIUtility.systemCopyBuffer = _gm.OnlineManager.CurrentRoomCode;
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("สร้างห้องออนไลน์ (Create Room)", _btnSuccessStyle, GUILayout.Height(40)))
            {
                _gm.OnlineCreateRoom(_onlineServerUrl);
            }
            if (GUILayout.Button("จับคู่อัตโนมัติ (Quick Match)", _btnAccentStyle, GUILayout.Height(40)))
            {
                _gm.OnlineQuickMatch(_onlineServerUrl);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(12);
            GUILayout.Label("เข้าร่วมห้องเพื่อนด้วยรหัส 6 หลัก (Join Room):", _headerStyle);
            GUILayout.BeginHorizontal();
            _onlineRoomCodeInput = GUILayout.TextField(_onlineRoomCodeInput, 10, _textFieldStyle, GUILayout.Width(180)).ToUpperInvariant();
            if (GUILayout.Button("เข้าร่วมห้อง (Join)", _btnSuccessStyle, GUILayout.Height(36)))
            {
                _gm.OnlineJoinRoom(_onlineServerUrl, _onlineRoomCodeInput);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("• Host จะส่งฉากและรูปร่างเรือที่ Admin แก้ไขไปให้เพื่อนอัตโนมัติ (กติกาสากลคงเดิม)", _smallLabelStyle);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("ยกเลิก / กลับเมนูหลัก", _btnDangerStyle, GUILayout.Height(36)))
            {
                _gm.EnterMainMenu();
            }

            GUILayout.EndArea();
        }

        private void DrawPlacementPanel()
        {
            Rect r = new Rect(12, 60, 290, Screen.height - 76);
            RegisterBlocker(r);
            GUI.Box(r, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 12, r.width - 24, r.height - 24));
            var board = _gm.GetCurrentPlacementBoard();

            string title = _gm.CurrentMode == GameMode.Hotseat
                ? $"วางกองเรือ (Player {_gm.ActiveHotseatPlayer})"
                : "จัดวางกองเรือของคุณ";
            GUILayout.Label(title, _headerStyle);
            GUILayout.Label("คลิกซ้ายที่กระดานซ้ายเพื่อวางเรือ", _smallLabelStyle);
            GUILayout.Space(8);

            foreach (var shipType in BattleshipRules.StandardFleet)
            {
                bool placed = board.HasShip(shipType);
                bool selected = _gm.SelectedShipToPlace == shipType;
                string mark = placed ? "[วางแล้ว] " : "[เลือก] ";
                string text = $"{mark}{BattleshipRules.GetShipShortName(shipType)}";

                var style = selected ? _btnAccentStyle : (placed ? _btnSuccessStyle : _btnStyle);
                if (GUILayout.Button(text, style, GUILayout.Height(34)))
                {
                    _gm.SelectedShipToPlace = shipType;
                    _gm.Sound?.PlayClick();
                }
                GUILayout.Space(4);
            }

            GUILayout.Space(10);
            string oriText = _gm.CurrentOrientation == Orientation.Horizontal
                ? "ทิศทาง: แนวนอน (กด R หมุน)"
                : "ทิศทาง: แนวตั้ง (กด R หมุน)";
            if (GUILayout.Button(oriText, _btnStyle, GUILayout.Height(36)))
                _gm.RotateSelectedShip();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("สุ่มวาง [Space]", _btnStyle, GUILayout.Height(36)))
                _gm.RandomizeCurrentPlacement();
            if (GUILayout.Button("ล้างกระดาน", _btnDangerStyle, GUILayout.Height(36)))
                _gm.ClearCurrentPlacement();
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();

            bool complete = board.IsFleetComplete();
            GUI.enabled = complete && !_gm.LocalReadySent;
            string readyLabel = _gm.LocalReadySent ? "กำลังรอเพื่อน..." : "ยืนยันพร้อมรบ! (Ready)";
            if (GUILayout.Button(readyLabel, _btnSuccessStyle, GUILayout.Height(46)))
            {
                _gm.ConfirmPlacementReady();
            }
            GUI.enabled = true;

            GUILayout.EndArea();
        }

        private void DrawBattleHud()
        {
            // Bottom compact status bar showing remaining ships on both sides
            float w = 620f;
            float h = 66f;
            Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - h - 10f, w, h);
            RegisterBlocker(r);
            GUI.Box(r, GUIContent.none, _panelStyle);

            var myBoard = (_gm.CurrentMode == GameMode.Hotseat && _gm.ActiveHotseatPlayer == 2)
                ? _gm.Player2Board
                : _gm.Player1Board;
            var enemyBoard = (_gm.CurrentMode == GameMode.Hotseat && _gm.ActiveHotseatPlayer == 2)
                ? _gm.Player1Board
                : _gm.Player2Board;

            int myShipsLeft = myBoard.RemainingShipsCount();
            int enemyShipsLeft = _gm.IsNetworkMode
                ? (5 - CountSunkInBoard(enemyBoard))
                : enemyBoard.RemainingShipsCount();

            GUILayout.BeginArea(new Rect(r.x + 14, r.y + 8, r.width - 28, r.height - 16));
            GUILayout.BeginHorizontal();

            GUILayout.BeginVertical(GUILayout.Width(180));
            GUILayout.Label("กองเรือของเรา (ซ้าย)", _headerStyle);
            GUILayout.Label($"เรือที่เหลือ: {myShipsLeft} / 5 ลำ", _labelStyle);
            GUILayout.EndVertical();

            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUILayout.Width(210));
            string turnText = _gm.IsLocalTurn ? ">>> ตาของคุณ ยิงเลย! <<<" : "... รอฝ่ายตรงข้าม ...";
            GUILayout.Label(turnText, _headerStyle);
            GUILayout.Label("คลิกซ้ายที่กระดานขวาเพื่อยิง", _smallLabelStyle);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();

            GUILayout.BeginVertical(GUILayout.Width(180));
            GUILayout.Label("กองเรือศัตรู (ขวา)", _headerStyle);
            GUILayout.Label($"เรือที่เหลือ: {enemyShipsLeft} / 5 ลำ", _labelStyle);
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private int CountSunkInBoard(BoardModel board)
        {
            int sunk = 0;
            foreach (var kv in board.Ships)
                if (kv.Value.IsSunk) sunk++;
            return sunk;
        }

        private void DrawHotseatHandoff()
        {
            Rect full = new Rect(0, 48, Screen.width, Screen.height - 48);
            RegisterBlocker(full);
            GUI.Box(full, GUIContent.none, _panelStyle);

            float w = 480f;
            float h = 210f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(r, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 20, r.width - 40, r.height - 40));
            GUILayout.Label("สลับผู้เล่น (Pass & Play)", _titleStyle);
            GUILayout.Space(14);
            GUILayout.Label(_gm.HandoffPrompt, _labelStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("พร้อมแล้ว! แสดงกระดานของฉัน", _btnSuccessStyle, GUILayout.Height(46)))
            {
                _gm.ContinueFromHotseatHandoff();
            }
            GUILayout.EndArea();
        }

        private void DrawGameOverOverlay()
        {
            float w = 420f;
            float h = 230f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            RegisterBlocker(r);
            GUI.Box(r, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 20, r.width - 40, r.height - 40));
            GUILayout.Label("จบเกม! (GAME OVER)", _titleStyle);
            GUILayout.Space(10);
            GUILayout.Label(_gm.WinnerText, _headerStyle);
            GUILayout.Space(8);
            GUILayout.Label($"ยิงทั้งหมด: {_gm.Player2Board.TotalShotsFired} นัด • โดน: {_gm.Player2Board.TotalHits} นัด", _smallLabelStyle);
            GUILayout.FlexibleSpace();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("เล่นอีกครั้ง (Rematch)", _btnSuccessStyle, GUILayout.Height(42)))
                _gm.RequestRematch();
            if (GUILayout.Button("กลับเมนูหลัก", _btnStyle, GUILayout.Height(42)))
                _gm.EnterMainMenu();
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawRulesModal()
        {
            float w = 520f;
            float h = 360f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            RegisterBlocker(r);
            GUI.Box(r, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(r.x + 20, r.y + 18, r.width - 40, r.height - 36));
            GUILayout.Label("กติกาสากลเกมเรือรบ (International Battleship Rules)", _headerStyle);
            GUILayout.Space(10);
            GUILayout.Label(
                "• กระดานมาตรฐานขนาด 10x10 ช่อง (คอลัมน์ A–J, แถว 1–10)\n" +
                "• แต่ละฝ่ายมีกองเรือมาตรฐาน 5 ลำ (รวม 17 ช่อง):\n" +
                "   1. Carrier (เรือบรรทุกเครื่องบิน) — 5 ช่อง\n" +
                "   2. Battleship (เรือประจัญบาน) — 4 ช่อง\n" +
                "   3. Cruiser (เรือลาดตระเวน) — 3 ช่อง\n" +
                "   4. Submarine (เรือดำน้ำ) — 3 ช่อง\n" +
                "   5. Destroyer (เรือพิฆาต) — 2 ช่อง\n" +
                "• วางเรือได้เฉพาะแนวนอนหรือแนวตั้ง ห้ามซ้อนทับกันและห้ามเกินขอบกระดาน\n" +
                "• ผลัดกันยิงฝ่ายละ 1 นัดต่อเทิร์น (สีส้ม/แดง = โดน, สีขาว = พลาด)\n" +
                "• ฝ่ายใดจมเรือของคู่ต่อสู้ครบทั้ง 5 ลำก่อนเป็นผู้ชนะ\n" +
                "• โหมด Admin แก้ไขได้เฉพาะฉากและรูปร่างเรือ แต่ขนาดเรือและกติกาทั้งหมดคงเดิม 100%",
                _labelStyle);

            GUILayout.FlexibleSpace();
            if (GUILayout.Button("ปิดหน้าต่าง", _btnAccentStyle, GUILayout.Height(36)))
                _showRulesModal = false;
            GUILayout.EndArea();
        }
    }
}
