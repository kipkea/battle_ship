using Battleship.Config;
using Battleship.Core;
using Battleship.Visuals;
using UnityEngine;

namespace Battleship.Admin
{
    /// <summary>
    /// Standalone Battleship Admin application controller.
    /// Edits scene themes, environment props, and ship shapes while keeping international rules immutable.
    /// Saves directly to the shared config file automatically read by the Battleship Game app.
    /// </summary>
    public class BattleshipAdminApp : MonoBehaviour
    {
        public AdminConfigData AdminConfig { get; private set; }
        public CameraViewController CameraController { get; private set; }
        public SceneEnvironmentBuilder SceneBuilder { get; private set; }
        public ProceduralSoundManager Sound { get; private set; }

        public bool IsAuthenticated { get; private set; } = false;
        public int ActiveTab { get; set; } = 0; // 0 = Scene Editor, 1 = Ship Shape Editor
        public ShipType SelectedShip { get; private set; } = ShipType.Carrier;
        public string StatusMessage { get; set; } = "กรุณาใส่รหัส Admin (ค่าเริ่มต้น 1234)";

        private readonly BoardModel _demoBoard1 = new BoardModel();
        private readonly BoardModel _demoBoard2 = new BoardModel();

        private void Awake()
        {
            AdminConfig = AdminConfigStorage.Load();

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

            Light sun = FindFirstObjectByType<Light>();
            if (sun == null)
            {
                var lightObj = new GameObject("Sun Light");
                sun = lightObj.AddComponent<Light>();
                sun.type = LightType.Directional;
            }

            SceneBuilder = gameObject.GetComponent<SceneEnvironmentBuilder>() ?? gameObject.AddComponent<SceneEnvironmentBuilder>();
            Sound = gameObject.GetComponent<ProceduralSoundManager>() ?? gameObject.AddComponent<ProceduralSoundManager>();

            SceneBuilder.Initialize(AdminConfig.SceneTheme, sun);
            SceneBuilder.Set2DMode(CameraController.Is2DMode);

            _demoBoard1.AutoPlaceFleet(new System.Random(101));
            _demoBoard2.AutoPlaceFleet(new System.Random(202));

            UpdatePreview();
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.V))
            {
                CameraController.ToggleViewMode();
            }
        }

        private void HandleViewModeChanged(bool is2D)
        {
            SceneBuilder.Set2DMode(is2D);
            Sound?.PlayClick();
        }

        public bool TryLogin(string pin)
        {
            if (pin == AdminConfig.AdminPin || string.IsNullOrEmpty(AdminConfig.AdminPin))
            {
                IsAuthenticated = true;
                StatusMessage = "เข้าสู่ระบบ Admin สำเร็จ — กติกาสากล 10x10 และขนาดเรือ (5,4,3,3,2) คงเดิม";
                Sound?.PlayClick();
                UpdatePreview();
                return true;
            }
            StatusMessage = "รหัสผ่านไม่ถูกต้อง (ค่าเริ่มต้นคือ 1234)";
            return false;
        }

        public void SelectShip(ShipType type)
        {
            SelectedShip = type;
            Sound?.PlayClick();
            UpdatePreview();
        }

        public void UpdatePreview()
        {
            SceneBuilder.ApplySceneTheme(AdminConfig.SceneTheme);

            if (IsAuthenticated && ActiveTab == 1)
            {
                SceneBuilder.SetBoardsVisible(false);
                SceneBuilder.ShowAdminShipShowcase(AdminConfig.GetShipVisual(SelectedShip), true);
                CameraController.SetFocus(CameraFocusTarget.AdminShowcase);
            }
            else
            {
                SceneBuilder.ShowAdminShipShowcase(null, false);
                SceneBuilder.SetBoardsVisible(true);
                SceneBuilder.RefreshBoards(_demoBoard1, _demoBoard2, AdminConfig, showPlayerShips: true, revealAllEnemyShips: true);
                CameraController.SetFocus(CameraFocusTarget.Overview);
            }
        }

        public void SaveConfig()
        {
            AdminConfigStorage.Save(AdminConfig);
            Sound?.PlayClick();
            StatusMessage = $"บันทึกสำเร็จ! ตัวเกมจะโหลดฉากและเรือใหม่โดยอัตโนมัติ";
        }

        public void ResetToDefault()
        {
            AdminConfig = AdminConfigData.CreateDefault();
            AdminConfigStorage.Save(AdminConfig);
            UpdatePreview();
            Sound?.PlayClick();
            StatusMessage = "รีเซ็ตฉากและรูปร่างเรือกลับเป็นค่าเริ่มต้นเรียบร้อยแล้ว";
        }

        public void QuitApplication()
        {
            Sound?.PlayClick();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
