using Battleship.Config;
using Battleship.Core;
using UnityEngine;

namespace Battleship.Admin
{
    /// <summary>
    /// Dedicated UI for the standalone Battleship Admin Studio program.
    /// Completely separated from the player game application.
    /// </summary>
    public class BattleshipAdminUI : MonoBehaviour
    {
        private BattleshipAdminApp _app;

        private string _pinInput = "";
        private string _newPinInput = "";
        private Vector2 _scroll;

        private Font _thaiFont;
        private Texture2D _texPanelBg;
        private Texture2D _texPanelDark;
        private Texture2D _texBtnNormal;
        private Texture2D _texBtnHover;
        private Texture2D _texBtnAccent;
        private Texture2D _texBtnSuccess;
        private Texture2D _texBtnDanger;
        private bool _stylesReady;

        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallLabelStyle;
        private GUIStyle _btnStyle;
        private GUIStyle _btnAccentStyle;
        private GUIStyle _btnSuccessStyle;
        private GUIStyle _btnDangerStyle;
        private GUIStyle _textFieldStyle;

        private void Awake()
        {
            _app = GetComponent<BattleshipAdminApp>();
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _thaiFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Leelawadee UI", "Tahoma", "Segoe UI", "Arial" }, 15);

            _texPanelBg = MakeTex(new Color(0.06f, 0.10f, 0.16f, 0.92f));
            _texPanelDark = MakeTex(new Color(0.03f, 0.06f, 0.10f, 0.96f));
            _texBtnNormal = MakeTex(new Color(0.14f, 0.24f, 0.35f, 0.96f));
            _texBtnHover = MakeTex(new Color(0.22f, 0.36f, 0.52f, 0.98f));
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
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.85f, 0.96f, 1f) }
            };

            _headerStyle = new GUIStyle(GUI.skin.label)
            {
                font = _thaiFont,
                fontSize = 15,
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

            _btnStyle = CreateBtn(_texBtnNormal, _texBtnHover);
            _btnAccentStyle = CreateBtn(_texBtnAccent, _texBtnHover);
            _btnSuccessStyle = CreateBtn(_texBtnSuccess, _texBtnHover);
            _btnDangerStyle = CreateBtn(_texBtnDanger, _texBtnHover);

            _textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                font = _thaiFont,
                fontSize = 14,
                normal = { textColor = Color.white, background = _texPanelDark },
                focused = { textColor = Color.white, background = _texPanelDark },
                padding = new RectOffset(8, 8, 6, 6)
            };
        }

        private GUIStyle CreateBtn(Texture2D normalTex, Texture2D hoverTex)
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
            tex.SetPixels(new[] { col, col, col, col });
            tex.Apply();
            return tex;
        }

        private void OnGUI()
        {
            if (_app == null) return;
            EnsureStyles();

            DrawTopBar();

            if (!_app.IsAuthenticated)
                DrawLoginPanel();
            else
                DrawEditorSidebar();
        }

        private void DrawTopBar()
        {
            GUI.Box(new Rect(0, 0, Screen.width, 48), GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(10, 6, Screen.width - 20, 36));
            GUILayout.BeginHorizontal();

            string viewLabel = _app.CameraController.Is2DMode ? "มุมมอง: 2D (กด V สลับ 3D)" : "มุมมอง: 3D (กด V สลับ 2D)";
            if (GUILayout.Button(viewLabel, _btnAccentStyle, GUILayout.Width(205), GUILayout.Height(34)))
                _app.CameraController.ToggleViewMode();

            GUILayout.FlexibleSpace();
            GUILayout.Label($"BATTLESHIP ADMIN STUDIO — {_app.StatusMessage}", _headerStyle, GUILayout.Height(34));
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("ออกโปรแกรม (Exit)", _btnDangerStyle, GUILayout.Width(150), GUILayout.Height(34)))
                _app.QuitApplication();

            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawLoginPanel()
        {
            float w = 420f;
            float h = 250f;
            Rect r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(r, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(r.x + 22, r.y + 20, r.width - 44, r.height - 40));
            GUILayout.Label("BATTLESHIP ADMIN STUDIO", _titleStyle);
            GUILayout.Label("โปรแกรมแยกสำหรับผู้ดูแล: แก้ไขฉาก & รูปร่างเรือ (กติกาสากลคงเดิม)", _smallLabelStyle);
            GUILayout.Space(16);

            GUILayout.Label("กรอกรหัส Admin PIN (ค่าเริ่มต้น 1234):", _labelStyle);
            _pinInput = GUILayout.PasswordField(_pinInput, '*', 16, _textFieldStyle, GUILayout.Height(34));
            GUILayout.Space(14);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("เข้าสู่ระบบ (Login)", _btnSuccessStyle, GUILayout.Height(40)))
            {
                if (_app.TryLogin(_pinInput))
                    _pinInput = "";
            }
            if (GUILayout.Button("ออกโปรแกรม", _btnDangerStyle, GUILayout.Height(40), GUILayout.Width(120)))
            {
                _app.QuitApplication();
            }
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawEditorSidebar()
        {
            float panelW = 390f;
            Rect r = new Rect(10, 56, panelW, Screen.height - 66);
            GUI.Box(r, GUIContent.none, _panelStyle);

            GUILayout.BeginArea(new Rect(r.x + 12, r.y + 10, r.width - 24, r.height - 20));
            GUILayout.Label("ตัวแก้ไขฉาก & รูปร่างเรือ (Standalone Admin)", _headerStyle);
            GUILayout.Label("กติกาสากล 10x10 และขนาดเรือ (5,4,3,3,2) ถูกล็อกไว้คงเดิม", _smallLabelStyle);
            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("แก้ไขฉาก (Scene)", _app.ActiveTab == 0 ? _btnAccentStyle : _btnStyle, GUILayout.Height(34)))
            {
                _app.ActiveTab = 0;
                _app.UpdatePreview();
            }
            if (GUILayout.Button("รูปร่างเรือ (Ships)", _app.ActiveTab == 1 ? _btnAccentStyle : _btnStyle, GUILayout.Height(34)))
            {
                _app.ActiveTab = 1;
                _app.UpdatePreview();
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            if (_app.ActiveTab == 0)
                DrawSceneTab();
            else
                DrawShipTab();
            GUILayout.EndScrollView();

            GUILayout.Space(6);
            GUILayout.Label($"ไฟล์ที่บันทึก: {AdminConfigStorage.FilePath}", _smallLabelStyle);
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("บันทึกให้ตัวเกม (Save)", _btnSuccessStyle, GUILayout.Height(40)))
                _app.SaveConfig();
            if (GUILayout.Button("รีเซ็ตค่าเริ่มต้น", _btnDangerStyle, GUILayout.Height(40), GUILayout.Width(130)))
                _app.ResetToDefault();
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawSceneTab()
        {
            var theme = _app.AdminConfig.SceneTheme;
            bool changed = false;

            GUILayout.Label("ธีมฉากสำเร็จรูป (Presets):", _headerStyle);
            string[] presets = { "Deep Ocean", "Golden Sunset", "Arctic Storm", "Night Radar", "Tropical Reef" };
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
            {
                if (GUILayout.Button(presets[i], _btnStyle))
                {
                    _app.AdminConfig.SceneTheme = SceneThemeConfig.CreatePreset(presets[i]);
                    theme = _app.AdminConfig.SceneTheme;
                    changed = true;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            for (int i = 3; i < presets.Length; i++)
            {
                if (GUILayout.Button(presets[i], _btnStyle))
                {
                    _app.AdminConfig.SceneTheme = SceneThemeConfig.CreatePreset(presets[i]);
                    theme = _app.AdminConfig.SceneTheme;
                    changed = true;
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("สีและบรรยากาศ (Colors & Lighting):", _headerStyle);
            changed |= DrawColorSliders("สีน้ำในกระดาน (Water)", theme.WaterColor);
            changed |= DrawColorSliders("สีทะเลลึก (Deep Ocean)", theme.WaterDeepColor);
            changed |= DrawColorSliders("สีท้องฟ้า (Sky)", theme.SkyColor);
            changed |= DrawColorSliders("สีขอบกระดาน (Frame)", theme.BoardFrameColor);
            changed |= DrawColorSliders("สีเส้นตาราง (Grid Lines)", theme.GridLineColor);

            GUILayout.Space(8);
            changed |= DrawFloatSlider("ความสว่างแสงอาทิตย์", ref theme.SunIntensity, 0.3f, 2.2f);
            changed |= DrawFloatSlider("มุมแสงอาทิตย์ (Elevation)", ref theme.SunAngleX, 10f, 80f);
            changed |= DrawFloatSlider("ความสูงคลื่นทะเล", ref theme.WaveHeight, 0f, 0.35f);
            changed |= DrawFloatSlider("ความเร็วคลื่นทะเล", ref theme.WaveSpeed, 0f, 3.0f);

            GUILayout.Space(10);
            GUILayout.Label("วัตถุตกแต่งรอบฉาก (นอกสนามรบ):", _headerStyle);
            bool newIslands = GUILayout.Toggle(theme.ShowIslands, " แสดงเกาะและโขดหิน (Islands)");
            bool newBuoys = GUILayout.Toggle(theme.ShowBuoys, " แสดงทุ่นลอยน้ำ (Buoys)");
            bool newLighthouse = GUILayout.Toggle(theme.ShowLighthouse, " แสดงประภาคารหมุนแสง (Lighthouse)");
            bool newClouds = GUILayout.Toggle(theme.ShowClouds, " แสดงก้อนเมฆ (Clouds)");
            if (newIslands != theme.ShowIslands || newBuoys != theme.ShowBuoys ||
                newLighthouse != theme.ShowLighthouse || newClouds != theme.ShowClouds)
            {
                theme.ShowIslands = newIslands;
                theme.ShowBuoys = newBuoys;
                theme.ShowLighthouse = newLighthouse;
                theme.ShowClouds = newClouds;
                changed = true;
            }

            if (GUILayout.Button("สุ่มตำแหน่งเกาะและเมฆใหม่ (Randomize Props)", _btnStyle))
            {
                theme.PropSeed = Random.Range(1, 9999);
                changed = true;
            }

            GUILayout.Space(12);
            GUILayout.Label("เปลี่ยนรหัส Admin PIN:", _headerStyle);
            GUILayout.BeginHorizontal();
            _newPinInput = GUILayout.TextField(_newPinInput, 12, _textFieldStyle);
            if (GUILayout.Button("เปลี่ยนรหัส", _btnStyle, GUILayout.Width(100)) && !string.IsNullOrWhiteSpace(_newPinInput))
            {
                _app.AdminConfig.AdminPin = _newPinInput.Trim();
                _newPinInput = "";
                _app.SaveConfig();
                _app.StatusMessage = "เปลี่ยนรหัส Admin PIN และบันทึกเรียบร้อยแล้ว";
            }
            GUILayout.EndHorizontal();

            if (changed)
            {
                theme.ThemeName = "Custom";
                _app.UpdatePreview();
            }
        }

        private void DrawShipTab()
        {
            GUILayout.Label("เลือกเรือที่ต้องการแก้ไขรูปร่าง:", _headerStyle);
            foreach (var st in BattleshipRules.StandardFleet)
            {
                bool sel = _app.SelectedShip == st;
                if (GUILayout.Button(BattleshipRules.GetShipDisplayName(st) + $" [ขนาดคงที่ {BattleshipRules.GetShipLength(st)} ช่อง]",
                    sel ? _btnAccentStyle : _btnStyle, GUILayout.Height(30)))
                {
                    _app.SelectShip(st);
                }
            }

            var cfg = _app.AdminConfig.GetShipVisual(_app.SelectedShip);
            bool changed = false;

            GUILayout.Space(8);
            GUILayout.Label($"กำลังแก้ไข: {BattleshipRules.GetShipShortName(cfg.ShipType)} (ล็อกกติกาความยาว {BattleshipRules.GetShipLength(cfg.ShipType)} ช่อง)", _headerStyle);

            GUILayout.Label("รูปแบบลำตัวเรือ (Hull Style):", _smallLabelStyle);
            string[] styleNames = { "Modern", "Classic", "Submarine", "Sci-Fi", "Pirate", "Custom Voxel" };
            int curStyle = (int)cfg.HullStyle;
            int newStyle = GUILayout.SelectionGrid(curStyle, styleNames, 3, _btnStyle);
            if (newStyle != curStyle)
            {
                cfg.HullStyle = (HullStyle)newStyle;
                changed = true;
            }

            if (cfg.HullStyle == HullStyle.CustomVoxel)
            {
                GUILayout.Space(8);
                GUILayout.Label("ปั้นรูปร่างเรือทีละช่อง (Custom Voxel Sculptor):", _headerStyle);
                cfg.EnsureValidForRules();
                GUILayout.BeginHorizontal();
                for (int i = 0; i < cfg.VoxelSegmentHeights.Length; i++)
                {
                    GUILayout.BeginVertical(_panelStyle);
                    GUILayout.Label($"ช่อง {i + 1}", _smallLabelStyle);
                    GUILayout.Label($"สูง: {cfg.VoxelSegmentHeights[i]}", _labelStyle);
                    if (GUILayout.Button("+", _btnAccentStyle))
                    {
                        cfg.VoxelSegmentHeights[i] = Mathf.Clamp(cfg.VoxelSegmentHeights[i] + 1, 1, 4);
                        changed = true;
                    }
                    if (GUILayout.Button("-", _btnStyle))
                    {
                        cfg.VoxelSegmentHeights[i] = Mathf.Clamp(cfg.VoxelSegmentHeights[i] - 1, 1, 4);
                        changed = true;
                    }
                    GUILayout.EndVertical();
                }
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Space(6);
                GUILayout.Label("ทรงหัวเรือ (Bow Shape):", _smallLabelStyle);
                string[] bowNames = { "หัวแหลม", "หัวมน", "หัวตัด" };
                int newBow = GUILayout.SelectionGrid((int)cfg.BowShape, bowNames, 3, _btnStyle);
                if (newBow != (int)cfg.BowShape)
                {
                    cfg.BowShape = (BowShape)newBow;
                    changed = true;
                }

                GUILayout.Space(6);
                changed |= DrawFloatSlider("ความสูงหอบังคับการ (Bridge)", ref cfg.BridgeHeight, 0.25f, 2.2f);

                GUILayout.BeginHorizontal();
                GUILayout.Label($"จำนวนป้อมปืน (Turrets): {cfg.TurretCount}", _smallLabelStyle);
                if (GUILayout.Button("-", _btnStyle, GUILayout.Width(34))) { cfg.TurretCount = Mathf.Clamp(cfg.TurretCount - 1, 0, 4); changed = true; }
                if (GUILayout.Button("+", _btnStyle, GUILayout.Width(34))) { cfg.TurretCount = Mathf.Clamp(cfg.TurretCount + 1, 0, 4); changed = true; }
                GUILayout.EndHorizontal();

                bool newRadar = GUILayout.Toggle(cfg.HasRadarMast, " ติดตั้งเสาเรดาร์ / กล้องเรือดำน้ำ");
                bool newFunnel = GUILayout.Toggle(cfg.HasFunnel, " ติดตั้งปล่องควันเรือ (Funnel)");
                if (newRadar != cfg.HasRadarMast || newFunnel != cfg.HasFunnel)
                {
                    cfg.HasRadarMast = newRadar;
                    cfg.HasFunnel = newFunnel;
                    changed = true;
                }
            }

            GUILayout.Space(6);
            changed |= DrawFloatSlider("ความกว้างลำเรือ (Width)", ref cfg.HullWidthScale, 0.50f, 0.90f);
            changed |= DrawFloatSlider("ความสูงลำเรือ (Height)", ref cfg.HullHeightScale, 0.50f, 1.80f);

            GUILayout.Space(8);
            changed |= DrawColorSliders("สีลำตัวเรือ (Hull)", cfg.HullColor);
            changed |= DrawColorSliders("สีดาดฟ้า (Deck)", cfg.DeckColor);
            changed |= DrawColorSliders("สีลวดลาย/ใบเรือ (Accent)", cfg.AccentColor);

            if (changed)
            {
                cfg.EnsureValidForRules();
                _app.UpdatePreview();
            }
        }

        private bool DrawFloatSlider(string label, ref float value, float min, float max)
        {
            GUILayout.Label($"{label}: {value:F2}", _smallLabelStyle);
            float next = GUILayout.HorizontalSlider(value, min, max);
            if (!Mathf.Approximately(next, value))
            {
                value = next;
                return true;
            }
            return false;
        }

        private bool DrawColorSliders(string label, ColorDTO dto)
        {
            bool changed = false;
            GUILayout.Label(label, _smallLabelStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("R", _smallLabelStyle, GUILayout.Width(16));
            float nr = GUILayout.HorizontalSlider(dto.r, 0f, 1f);
            GUILayout.Label("G", _smallLabelStyle, GUILayout.Width(16));
            float ng = GUILayout.HorizontalSlider(dto.g, 0f, 1f);
            GUILayout.Label("B", _smallLabelStyle, GUILayout.Width(16));
            float nb = GUILayout.HorizontalSlider(dto.b, 0f, 1f);
            GUILayout.EndHorizontal();

            if (!Mathf.Approximately(nr, dto.r) || !Mathf.Approximately(ng, dto.g) || !Mathf.Approximately(nb, dto.b))
            {
                dto.r = nr; dto.g = ng; dto.b = nb; dto.a = 1f;
                changed = true;
            }
            return changed;
        }
    }
}
