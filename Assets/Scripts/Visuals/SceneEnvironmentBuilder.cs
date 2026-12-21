using System;
using System.Collections.Generic;
using Battleship.Config;
using Battleship.Core;
using UnityEngine;

namespace Battleship.Visuals
{
    public class BoardCellView : MonoBehaviour
    {
        public bool IsEnemyBoard;
        public int GridX;
        public int GridY;
        public MeshRenderer TileRenderer;

        private Color _baseColor;
        private bool _isHovered;

        public void Initialize(bool isEnemyBoard, int x, int y, MeshRenderer renderer, Color baseColor)
        {
            IsEnemyBoard = isEnemyBoard;
            GridX = x;
            GridY = y;
            TileRenderer = renderer;
            _baseColor = baseColor;
            ApplyColor();
        }

        public void SetBaseColor(Color c)
        {
            _baseColor = c;
            ApplyColor();
        }

        public void SetHovered(bool hovered)
        {
            if (_isHovered == hovered) return;
            _isHovered = hovered;
            ApplyColor();
        }

        private void ApplyColor()
        {
            if (TileRenderer == null) return;
            TileRenderer.material.color = _isHovered
                ? Color.Lerp(_baseColor, new Color(0.95f, 0.98f, 0.45f, 1f), 0.45f)
                : _baseColor;
        }
    }

    public class ProjectileArc : MonoBehaviour
    {
        private Vector3 _start;
        private Vector3 _end;
        private float _duration;
        private float _arcHeight;
        private float _elapsed;
        private Action _onImpact;

        public void Launch(Vector3 start, Vector3 end, float duration, float arcHeight, Action onImpact)
        {
            _start = start;
            _end = end;
            _duration = Mathf.Max(0.05f, duration);
            _arcHeight = arcHeight;
            _onImpact = onImpact;
            transform.position = start;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            Vector3 pos = Vector3.Lerp(_start, _end, t);
            pos.y += Mathf.Sin(t * Mathf.PI) * _arcHeight;
            transform.position = pos;

            if (t >= 1f)
            {
                _onImpact?.Invoke();
                Destroy(gameObject);
            }
        }
    }

    public class TransientBurst : MonoBehaviour
    {
        private float _life = 0.85f;
        private float _age;
        private Vector3 _velocity;

        public void Init(Vector3 vel, float life)
        {
            _velocity = vel;
            _life = life;
        }

        private void Update()
        {
            _age += Time.deltaTime;
            transform.position += _velocity * Time.deltaTime;
            _velocity.y -= 9.8f * Time.deltaTime;
            float s = Mathf.Lerp(1f, 0.05f, _age / _life);
            transform.localScale = Vector3.one * s * 0.24f;
            if (_age >= _life)
                Destroy(gameObject);
        }
    }

    public class RotatingBeam : MonoBehaviour
    {
        public float Speed = 42f;
        private void Update() => transform.Rotate(0f, Speed * Time.deltaTime, 0f);
    }

    /// <summary>
    /// Builds and dynamically updates the 3D/2D ocean arena, dual 10x10 boards,
    /// coordinate labels, ships, hit/miss markers, and Admin-customizable environment props.
    /// </summary>
    public class SceneEnvironmentBuilder : MonoBehaviour
    {
        public const float BoardSpacingHalf = 7.0f; // Player board at X = -7, Enemy board at X = +7
        public const float CellSize = 1.0f;

        private Transform _worldRoot;
        private Transform _oceanRoot;
        private Transform _propsRoot;
        private Transform _boardsRoot;
        private Transform _playerShipsRoot;
        private Transform _enemyShipsRoot;
        private Transform _playerMarkersRoot;
        private Transform _enemyMarkersRoot;
        private Transform _ghostRoot;
        private Transform _showcaseRoot;
        private Transform _fxRoot;

        private Light _sunLight;
        private MeshRenderer _oceanRenderer;
        private MeshFilter _oceanMeshFilter;
        private Vector3[] _oceanBaseVerts;
        private Material _frameMat;
        private Material _gridLineMat;

        private readonly BoardCellView[,] _playerCells = new BoardCellView[10, 10];
        private readonly BoardCellView[,] _enemyCells = new BoardCellView[10, 10];
        private readonly Dictionary<ShipType, GameObject> _playerShipObjects = new Dictionary<ShipType, GameObject>();
        private readonly Dictionary<ShipType, GameObject> _enemyShipObjects = new Dictionary<ShipType, GameObject>();
        private readonly List<GameObject> _markers = new List<GameObject>();

        private GameObject _ghostShipObj;
        private GameObject _showcaseShipObj;
        private SceneThemeConfig _currentTheme;
        private bool _is2DMode;

        public void Initialize(SceneThemeConfig theme, Light sunLight)
        {
            _sunLight = sunLight;
            _currentTheme = theme;

            if (_worldRoot != null) Destroy(_worldRoot.gameObject);
            _worldRoot = new GameObject("BattleshipWorld").transform;

            _oceanRoot = CreateChild(_worldRoot, "Ocean");
            _propsRoot = CreateChild(_worldRoot, "EnvironmentProps");
            _boardsRoot = CreateChild(_worldRoot, "Boards");
            _playerShipsRoot = CreateChild(_worldRoot, "PlayerShips");
            _enemyShipsRoot = CreateChild(_worldRoot, "EnemyShips");
            _playerMarkersRoot = CreateChild(_worldRoot, "PlayerMarkers");
            _enemyMarkersRoot = CreateChild(_worldRoot, "EnemyMarkers");
            _ghostRoot = CreateChild(_worldRoot, "PlacementGhost");
            _showcaseRoot = CreateChild(_worldRoot, "AdminShowcase");
            _fxRoot = CreateChild(_worldRoot, "Effects");

            BuildOceanMesh();
            BuildBoardVisuals(isEnemy: false, centerX: -BoardSpacingHalf);
            BuildBoardVisuals(isEnemy: true, centerX: BoardSpacingHalf);
            ApplySceneTheme(theme);
        }

        private Transform CreateChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private void BuildOceanMesh()
        {
            var oceanObj = new GameObject("OceanSurface");
            oceanObj.transform.SetParent(_oceanRoot, false);
            oceanObj.transform.position = new Vector3(0f, -0.18f, 0f);

            _oceanMeshFilter = oceanObj.AddComponent<MeshFilter>();
            _oceanRenderer = oceanObj.AddComponent<MeshRenderer>();

            int segX = 48;
            int segZ = 32;
            float sizeX = 96f;
            float sizeZ = 68f;

            var mesh = new Mesh();
            var verts = new Vector3[(segX + 1) * (segZ + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segX * segZ * 6];

            int v = 0;
            for (int z = 0; z <= segZ; z++)
            {
                for (int x = 0; x <= segX; x++)
                {
                    float px = ((float)x / segX - 0.5f) * sizeX;
                    float pz = ((float)z / segZ - 0.5f) * sizeZ;
                    verts[v] = new Vector3(px, 0f, pz);
                    uvs[v] = new Vector2((float)x / segX, (float)z / segZ);
                    v++;
                }
            }

            int ti = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int i0 = z * (segX + 1) + x;
                    int i1 = i0 + 1;
                    int i2 = i0 + (segX + 1);
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            _oceanMeshFilter.mesh = mesh;
            _oceanBaseVerts = verts;

            _oceanRenderer.sharedMaterial = MaterialFactory.CreateLit(new Color(0.05f, 0.20f, 0.32f), 0.42f);
        }

        private void Update()
        {
            // Animate ocean waves in 3D mode; keep flat in 2D mode
            if (_oceanMeshFilter != null && _oceanBaseVerts != null && _currentTheme != null)
            {
                var mesh = _oceanMeshFilter.mesh;
                var verts = mesh.vertices;
                float amp = _is2DMode ? 0f : _currentTheme.WaveHeight;
                float spd = _currentTheme.WaveSpeed;
                float t = Time.time * spd;

                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 b = _oceanBaseVerts[i];
                    float y = amp > 0.001f
                        ? (Mathf.Sin(b.x * 0.25f + t) * Mathf.Cos(b.z * 0.25f + t * 0.8f)) * amp
                        : 0f;
                    verts[i] = new Vector3(b.x, y, b.z);
                }
                mesh.vertices = verts;
                if (!_is2DMode) mesh.RecalculateNormals();
            }
        }

        private void BuildBoardVisuals(bool isEnemy, float centerX)
        {
            var boardObj = new GameObject(isEnemy ? "EnemyBoard" : "PlayerBoard");
            boardObj.transform.SetParent(_boardsRoot, false);
            boardObj.transform.position = new Vector3(centerX, 0f, 0f);

            if (_frameMat == null)
            {
                _frameMat = MaterialFactory.CreateLit(new Color(0.12f, 0.18f, 0.24f), 0.40f);
            }
            if (_gridLineMat == null)
            {
                _gridLineMat = MaterialFactory.CreateUnlit(new Color(0.22f, 0.72f, 1.0f));
            }

            // Outer frame base
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
            frame.name = "Frame";
            frame.transform.SetParent(boardObj.transform, false);
            frame.transform.localPosition = new Vector3(0f, -0.09f, 0f);
            frame.transform.localScale = new Vector3(11.1f, 0.16f, 11.1f);
            frame.GetComponent<MeshRenderer>().sharedMaterial = _frameMat;
            Destroy(frame.GetComponent<Collider>());

            // 10x10 interactive grid tiles
            for (int x = 0; x < BattleshipRules.BoardSize; x++)
            {
                for (int y = 0; y < BattleshipRules.BoardSize; y++)
                {
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.name = $"Cell_{(char)('A' + x)}{y + 1}";
                    tile.transform.SetParent(boardObj.transform, false);
                    tile.transform.localPosition = GridToLocalPos(x, y, 0.0f);
                    tile.transform.localScale = new Vector3(0.93f, 0.06f, 0.93f);

                    var mr = tile.GetComponent<MeshRenderer>();
                    mr.material = MaterialFactory.CreateLit(new Color(0.07f, 0.32f, 0.48f), 0.45f);

                    var cellView = tile.AddComponent<BoardCellView>();
                    cellView.Initialize(isEnemy, x, y, mr, Color.blue);

                    if (isEnemy) _enemyCells[x, y] = cellView;
                    else _playerCells[x, y] = cellView;
                }
            }

            // Crisp Grid Lines
            for (int i = 0; i <= 10; i++)
            {
                float offset = -5f + i;
                var hLine = GameObject.CreatePrimitive(PrimitiveType.Cube);
                hLine.transform.SetParent(boardObj.transform, false);
                hLine.transform.localPosition = new Vector3(0f, 0.036f, offset);
                hLine.transform.localScale = new Vector3(10.04f, 0.012f, 0.035f);
                hLine.GetComponent<MeshRenderer>().sharedMaterial = _gridLineMat;
                Destroy(hLine.GetComponent<Collider>());

                var vLine = GameObject.CreatePrimitive(PrimitiveType.Cube);
                vLine.transform.SetParent(boardObj.transform, false);
                vLine.transform.localPosition = new Vector3(offset, 0.036f, 0f);
                vLine.transform.localScale = new Vector3(0.035f, 0.012f, 10.04f);
                vLine.GetComponent<MeshRenderer>().sharedMaterial = _gridLineMat;
                Destroy(vLine.GetComponent<Collider>());
            }

            // Coordinate Labels A-J (top) and 1-10 (left)
            for (int i = 0; i < 10; i++)
            {
                CreateBoardLabel(boardObj.transform, ((char)('A' + i)).ToString(), new Vector3(-4.5f + i, 0.08f, 5.32f), 0.08f);
                CreateBoardLabel(boardObj.transform, (i + 1).ToString(), new Vector3(-5.34f, 0.08f, 4.5f - i), 0.08f);
            }

            // Board Title Banner
            CreateBoardLabel(boardObj.transform, isEnemy ? "ENEMY RADAR" : "YOUR FLEET", new Vector3(0f, 0.08f, -5.42f), 0.11f);
        }

        private void CreateBoardLabel(Transform parent, string text, Vector3 localPos, float scale)
        {
            var go = new GameObject($"Label_{text}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * scale;

            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 48;
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.92f, 0.96f, 1f);
        }

        public Vector3 GridToWorldPos(bool isEnemyBoard, int x, int y, float height = 0.05f)
        {
            float centerX = isEnemyBoard ? BoardSpacingHalf : -BoardSpacingHalf;
            Vector3 local = GridToLocalPos(x, y, height);
            return new Vector3(centerX + local.x, local.y, local.z);
        }

        private Vector3 GridToLocalPos(int x, int y, float height)
        {
            // x: 0..9 -> -4.5 .. +4.5
            // y: 0..9 -> +4.5 .. -4.5 (Row 1 at top, Row 10 at bottom)
            return new Vector3(-4.5f + x * CellSize, height, 4.5f - y * CellSize);
        }

        public void ApplySceneTheme(SceneThemeConfig theme)
        {
            _currentTheme = theme;
            if (theme == null) return;

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = theme.SkyColor.ToColor();
            }

            RenderSettings.fog = true;
            RenderSettings.fogColor = theme.FogColor.ToColor();
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 30f;
            RenderSettings.fogEndDistance = 85f;
            RenderSettings.ambientLight = Color.Lerp(theme.SkyColor.ToColor(), Color.white, 0.35f) * 0.65f;

            if (_sunLight != null)
            {
                _sunLight.intensity = theme.SunIntensity;
                _sunLight.transform.rotation = Quaternion.Euler(theme.SunAngleX, theme.SunAngleY, 0f);
                _sunLight.color = Color.Lerp(Color.white, theme.SkyColor.ToColor(), 0.2f);
            }

            if (_oceanRenderer != null)
            {
                _oceanRenderer.sharedMaterial.color = theme.WaterDeepColor.ToColor();
            }

            if (_frameMat != null) _frameMat.color = theme.BoardFrameColor.ToColor();
            if (_gridLineMat != null) _gridLineMat.color = theme.GridLineColor.ToColor();

            Color waterA = theme.WaterColor.ToColor();
            Color waterB = Color.Lerp(waterA, theme.WaterDeepColor.ToColor(), 0.32f);
            Color enemyA = Color.Lerp(waterA, new Color(0.18f, 0.25f, 0.34f), 0.22f);
            Color enemyB = Color.Lerp(enemyA, theme.WaterDeepColor.ToColor(), 0.32f);

            for (int x = 0; x < 10; x++)
            {
                for (int y = 0; y < 10; y++)
                {
                    bool alt = (x + y) % 2 == 0;
                    if (_playerCells[x, y] != null)
                        _playerCells[x, y].SetBaseColor(alt ? waterA : waterB);
                    if (_enemyCells[x, y] != null)
                        _enemyCells[x, y].SetBaseColor(alt ? enemyA : enemyB);
                }
            }

            RebuildEnvironmentProps(theme);
        }

        private void RebuildEnvironmentProps(SceneThemeConfig theme)
        {
            for (int i = _propsRoot.childCount - 1; i >= 0; i--)
                Destroy(_propsRoot.GetChild(i).gameObject);

            if (_is2DMode) return; // Clean tactical view in 2D mode

            var rng = new System.Random(theme.PropSeed);

            if (theme.ShowIslands)
            {
                Vector3[] islandSpots =
                {
                    new Vector3(-18.5f, -0.1f, 8.5f),
                    new Vector3(18.5f, -0.1f, 9.2f),
                    new Vector3(-17.8f, -0.1f, -9.0f),
                    new Vector3(17.5f, -0.1f, -8.8f),
                    new Vector3(0f, -0.1f, 12.2f)
                };

                var sandMat = MaterialFactory.CreateLit(new Color(0.76f, 0.69f, 0.50f));
                var rockMat = MaterialFactory.CreateLit(new Color(0.38f, 0.40f, 0.42f));
                var grassMat = MaterialFactory.CreateLit(new Color(0.24f, 0.50f, 0.28f));

                foreach (var spot in islandSpots)
                {
                    var isl = new GameObject("Island");
                    isl.transform.SetParent(_propsRoot, false);
                    float jitterX = (float)(rng.NextDouble() - 0.5) * 2.4f;
                    float jitterZ = (float)(rng.NextDouble() - 0.5) * 1.8f;
                    isl.transform.position = spot + new Vector3(jitterX, 0f, jitterZ);

                    float r = 2.4f + (float)rng.NextDouble() * 1.8f;
                    var baseDisk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    baseDisk.transform.SetParent(isl.transform, false);
                    baseDisk.transform.localScale = new Vector3(r * 2f, 0.35f, r * 1.6f);
                    baseDisk.GetComponent<MeshRenderer>().sharedMaterial = sandMat;
                    Destroy(baseDisk.GetComponent<Collider>());

                    var hill = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    hill.transform.SetParent(isl.transform, false);
                    hill.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                    hill.transform.localScale = new Vector3(r * 1.2f, 1.25f, r * 1.0f);
                    hill.GetComponent<MeshRenderer>().sharedMaterial = grassMat;
                    Destroy(hill.GetComponent<Collider>());

                    var rock = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rock.transform.SetParent(isl.transform, false);
                    rock.transform.localPosition = new Vector3(r * 0.4f, 0.4f, -0.3f);
                    rock.transform.localScale = new Vector3(0.9f, 0.8f, 0.8f);
                    rock.transform.localRotation = Quaternion.Euler(12f, 35f, 8f);
                    rock.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
                    Destroy(rock.GetComponent<Collider>());
                }
            }

            if (theme.ShowLighthouse)
            {
                var lh = new GameObject("Lighthouse");
                lh.transform.SetParent(_propsRoot, false);
                lh.transform.position = new Vector3(0f, 0f, 11.4f);

                var whiteMat = MaterialFactory.CreateLit(new Color(0.95f, 0.95f, 0.95f));
                var redMat = MaterialFactory.CreateLit(new Color(0.85f, 0.2f, 0.18f));
                var glowMat = MaterialFactory.CreateUnlit(new Color(1f, 0.96f, 0.65f));

                var tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tower.transform.SetParent(lh.transform, false);
                tower.transform.localPosition = new Vector3(0f, 1.5f, 0f);
                tower.transform.localScale = new Vector3(0.85f, 1.5f, 0.85f);
                tower.GetComponent<MeshRenderer>().sharedMaterial = whiteMat;
                Destroy(tower.GetComponent<Collider>());

                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stripe.transform.SetParent(lh.transform, false);
                stripe.transform.localPosition = new Vector3(0f, 1.9f, 0f);
                stripe.transform.localScale = new Vector3(0.88f, 0.35f, 0.88f);
                stripe.GetComponent<MeshRenderer>().sharedMaterial = redMat;
                Destroy(stripe.GetComponent<Collider>());

                var lantern = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                lantern.transform.SetParent(lh.transform, false);
                lantern.transform.localPosition = new Vector3(0f, 3.15f, 0f);
                lantern.transform.localScale = Vector3.one * 0.62f;
                lantern.GetComponent<MeshRenderer>().sharedMaterial = glowMat;
                Destroy(lantern.GetComponent<Collider>());

                var beamPivot = new GameObject("BeamPivot");
                beamPivot.transform.SetParent(lh.transform, false);
                beamPivot.transform.localPosition = new Vector3(0f, 3.15f, 0f);
                beamPivot.AddComponent<RotatingBeam>();

                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.transform.SetParent(beamPivot.transform, false);
                beam.transform.localPosition = new Vector3(0f, 0f, 2.2f);
                beam.transform.localScale = new Vector3(0.18f, 0.18f, 4.0f);
                beam.GetComponent<MeshRenderer>().sharedMaterial = glowMat;
                Destroy(beam.GetComponent<Collider>());
            }

            if (theme.ShowBuoys)
            {
                Vector3[] buoySpots =
                {
                    new Vector3(0f, 0f, -6.8f),
                    new Vector3(0f, 0f, 6.8f),
                    new Vector3(-13.8f, 0f, 0f),
                    new Vector3(13.8f, 0f, 0f)
                };

                var buoyRed = MaterialFactory.CreateLit(new Color(0.9f, 0.25f, 0.15f));
                var buoyTip = MaterialFactory.CreateUnlit(new Color(1f, 0.9f, 0.3f));

                foreach (var pos in buoySpots)
                {
                    var b = new GameObject("Buoy");
                    b.transform.SetParent(_propsRoot, false);
                    b.transform.position = pos;

                    var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    body.transform.SetParent(b.transform, false);
                    body.transform.localScale = new Vector3(0.45f, 0.35f, 0.45f);
                    body.GetComponent<MeshRenderer>().sharedMaterial = buoyRed;
                    Destroy(body.GetComponent<Collider>());

                    var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    tip.transform.SetParent(b.transform, false);
                    tip.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                    tip.transform.localScale = Vector3.one * 0.22f;
                    tip.GetComponent<MeshRenderer>().sharedMaterial = buoyTip;
                    Destroy(tip.GetComponent<Collider>());

                    var bob = b.AddComponent<ShipBobber>();
                    bob.BaseY = 0f;
                    bob.Amplitude = 0.08f;
                    bob.Frequency = 2.1f;
                }
            }

            if (theme.ShowClouds)
            {
                var cloudMat = MaterialFactory.CreateLit(Color.Lerp(Color.white, theme.SkyColor.ToColor(), 0.22f), 0.55f);
                for (int i = 0; i < 7; i++)
                {
                    var cloud = new GameObject($"Cloud_{i}");
                    cloud.transform.SetParent(_propsRoot, false);
                    float cx = (float)(rng.NextDouble() * 44.0 - 22.0);
                    float cz = 11f + (float)(rng.NextDouble() * 14.0);
                    float cy = 8.5f + (float)(rng.NextDouble() * 3.5f);
                    cloud.transform.position = new Vector3(cx, cy, cz);

                    for (int p = 0; p < 3; p++)
                    {
                        var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        puff.transform.SetParent(cloud.transform, false);
                        puff.transform.localPosition = new Vector3((p - 1) * 1.1f, p == 1 ? 0.25f : 0f, 0f);
                        puff.transform.localScale = new Vector3(2.2f, 1.0f, 1.5f);
                        puff.GetComponent<MeshRenderer>().sharedMaterial = cloudMat;
                        Destroy(puff.GetComponent<Collider>());
                    }
                }
            }
        }

        public void Set2DMode(bool is2D)
        {
            _is2DMode = is2D;
            foreach (var kv in _playerShipObjects) ShipMeshBuilder.SetShipViewMode(kv.Value, is2D);
            foreach (var kv in _enemyShipObjects) ShipMeshBuilder.SetShipViewMode(kv.Value, is2D);
            if (_ghostShipObj != null) ShipMeshBuilder.SetShipViewMode(_ghostShipObj, is2D);
            if (_showcaseShipObj != null) ShipMeshBuilder.SetShipViewMode(_showcaseShipObj, is2D);

            if (_currentTheme != null)
                RebuildEnvironmentProps(_currentTheme);
        }

        public void SetBoardsVisible(bool visible)
        {
            if (_boardsRoot != null) _boardsRoot.gameObject.SetActive(visible);
            if (_playerShipsRoot != null) _playerShipsRoot.gameObject.SetActive(visible);
            if (_enemyShipsRoot != null) _enemyShipsRoot.gameObject.SetActive(visible);
            if (_playerMarkersRoot != null) _playerMarkersRoot.gameObject.SetActive(visible);
            if (_enemyMarkersRoot != null) _enemyMarkersRoot.gameObject.SetActive(visible);
            if (_ghostRoot != null) _ghostRoot.gameObject.SetActive(visible);
        }

        public void ShowAdminShipShowcase(ShipVisualConfig visualConfig, bool active)
        {
            if (_showcaseShipObj != null)
            {
                Destroy(_showcaseShipObj);
                _showcaseShipObj = null;
            }

            if (!active || visualConfig == null) return;

            _showcaseShipObj = ShipMeshBuilder.BuildShipObject(visualConfig, _showcaseRoot, false, true, false, _is2DMode);
            _showcaseShipObj.transform.localPosition = new Vector3(0f, 0.15f, 0f);
            _showcaseShipObj.transform.localScale = Vector3.one * 1.35f;
            var bob = _showcaseShipObj.AddComponent<ShipBobber>();
            bob.BaseY = 0.15f;
            bob.Is2DMode = _is2DMode;
        }

        public void RefreshBoards(
            BoardModel playerBoard,
            BoardModel enemyBoard,
            AdminConfigData adminConfig,
            bool showPlayerShips,
            bool revealAllEnemyShips)
        {
            ClearChildren(_playerShipsRoot);
            ClearChildren(_enemyShipsRoot);
            ClearChildren(_playerMarkersRoot);
            ClearChildren(_enemyMarkersRoot);
            _playerShipObjects.Clear();
            _enemyShipObjects.Clear();
            _markers.Clear();

            if (showPlayerShips && playerBoard != null)
            {
                foreach (var kv in playerBoard.Ships)
                {
                    var shipObj = SpawnShipOnBoard(false, kv.Value, adminConfig.GetShipVisual(kv.Key), kv.Value.IsSunk);
                    _playerShipObjects[kv.Key] = shipObj;
                }
            }

            if (enemyBoard != null)
            {
                foreach (var kv in enemyBoard.Ships)
                {
                    if (revealAllEnemyShips || kv.Value.IsSunk)
                    {
                        var shipObj = SpawnShipOnBoard(true, kv.Value, adminConfig.GetShipVisual(kv.Key), kv.Value.IsSunk);
                        _enemyShipObjects[kv.Key] = shipObj;
                    }
                }
            }

            if (playerBoard != null) BuildMarkersForBoard(false, playerBoard);
            if (enemyBoard != null) BuildMarkersForBoard(true, enemyBoard);
        }

        private GameObject SpawnShipOnBoard(bool isEnemyBoard, ShipPlacement placement, ShipVisualConfig visual, bool isSunk)
        {
            Transform parent = isEnemyBoard ? _enemyShipsRoot : _playerShipsRoot;
            var go = ShipMeshBuilder.BuildShipObject(visual, parent, false, true, isSunk, _is2DMode);

            var cells = placement.GetCells();
            Vector3 first = GridToWorldPos(isEnemyBoard, cells[0].x, cells[0].y, 0.06f);
            Vector3 last = GridToWorldPos(isEnemyBoard, cells[cells.Count - 1].x, cells[cells.Count - 1].y, 0.06f);
            Vector3 center = (first + last) * 0.5f;

            go.transform.position = center;
            Quaternion rot = placement.Orientation == Orientation.Horizontal
                ? Quaternion.identity
                : Quaternion.Euler(0f, 90f, 0f);
            go.transform.rotation = rot;

            var bob = go.AddComponent<ShipBobber>();
            bob.BaseY = center.y;
            bob.Is2DMode = _is2DMode;
            bob.IsSunk = isSunk;
            bob.SetBaseRotation(rot);

            return go;
        }

        private void BuildMarkersForBoard(bool isEnemyBoard, BoardModel board)
        {
            Transform parent = isEnemyBoard ? _enemyMarkersRoot : _playerMarkersRoot;

            for (int x = 0; x < BattleshipRules.BoardSize; x++)
            {
                for (int y = 0; y < BattleshipRules.BoardSize; y++)
                {
                    var state = board.GetCell(x, y);
                    if (state == CellState.Miss)
                    {
                        CreateMarker(parent, GridToWorldPos(isEnemyBoard, x, y, 0.14f), new Color(0.92f, 0.96f, 1f), isHit: false);
                    }
                    else if (state == CellState.Hit || state == CellState.Sunk)
                    {
                        Color c = state == CellState.Sunk ? new Color(0.95f, 0.15f, 0.12f) : new Color(1f, 0.42f, 0.12f);
                        CreateMarker(parent, GridToWorldPos(isEnemyBoard, x, y, 0.28f), c, isHit: true);
                    }
                }
            }
        }

        private void CreateMarker(Transform parent, Vector3 pos, Color color, bool isHit)
        {
            var go = GameObject.CreatePrimitive(isHit ? PrimitiveType.Sphere : PrimitiveType.Cylinder);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = isHit ? new Vector3(0.42f, 0.42f, 0.42f) : new Vector3(0.36f, 0.08f, 0.36f);
            Destroy(go.GetComponent<Collider>());

            var mat = MaterialFactory.CreateUnlit(color);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            _markers.Add(go);
        }

        public void ShowPlacementGhost(ShipType type, int x, int y, Orientation orientation, bool valid, AdminConfigData config)
        {
            HidePlacementGhost();

            var visual = config.GetShipVisual(type);
            _ghostShipObj = ShipMeshBuilder.BuildShipObject(visual, _ghostRoot, true, valid, false, _is2DMode);

            int len = BattleshipRules.GetShipLength(type);
            int endX = orientation == Orientation.Horizontal ? x + len - 1 : x;
            int endY = orientation == Orientation.Vertical ? y + len - 1 : y;

            Vector3 first = GridToWorldPos(false, x, y, 0.10f);
            Vector3 last = GridToWorldPos(false, endX, endY, 0.10f);
            _ghostShipObj.transform.position = (first + last) * 0.5f;
            _ghostShipObj.transform.rotation = orientation == Orientation.Horizontal
                ? Quaternion.identity
                : Quaternion.Euler(0f, 90f, 0f);
        }

        public void HidePlacementGhost()
        {
            if (_ghostShipObj != null)
            {
                Destroy(_ghostShipObj);
                _ghostShipObj = null;
            }
        }

        public void SpawnShotEffect(bool targetIsEnemyBoard, int x, int y, bool isHit, Action onImpact)
        {
            Vector3 targetPos = GridToWorldPos(targetIsEnemyBoard, x, y, 0.15f);
            if (_is2DMode)
            {
                SpawnImpactBurst(targetPos, isHit);
                onImpact?.Invoke();
                return;
            }

            Vector3 startPos = new Vector3(targetIsEnemyBoard ? -BoardSpacingHalf : BoardSpacingHalf, 1.2f, 0f);
            var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shell.transform.SetParent(_fxRoot, false);
            shell.transform.localScale = Vector3.one * 0.28f;
            Destroy(shell.GetComponent<Collider>());
            shell.GetComponent<MeshRenderer>().sharedMaterial = MaterialFactory.CreateUnlit(new Color(1f, 0.85f, 0.25f));

            var arc = shell.AddComponent<ProjectileArc>();
            arc.Launch(startPos, targetPos, 0.34f, 4.2f, () =>
            {
                SpawnImpactBurst(targetPos, isHit);
                onImpact?.Invoke();
            });
        }

        private void SpawnImpactBurst(Vector3 pos, bool isHit)
        {
            int count = isHit ? 14 : 9;
            Color col = isHit ? new Color(1f, 0.38f, 0.08f) : new Color(0.82f, 0.94f, 1f);
            var mat = MaterialFactory.CreateUnlit(col);

            for (int i = 0; i < count; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.transform.SetParent(_fxRoot, false);
                p.transform.position = pos;
                p.transform.localScale = Vector3.one * 0.22f;
                Destroy(p.GetComponent<Collider>());
                p.GetComponent<MeshRenderer>().sharedMaterial = mat;

                Vector3 vel = new Vector3(
                    UnityEngine.Random.Range(-2.5f, 2.5f),
                    UnityEngine.Random.Range(2.8f, 5.8f),
                    UnityEngine.Random.Range(-2.5f, 2.5f));
                p.AddComponent<TransientBurst>().Init(vel, UnityEngine.Random.Range(0.45f, 0.85f));
            }
        }

        private void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }
    }
}
