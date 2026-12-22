using System.Collections.Generic;
using UnityEngine;

namespace Factory.UI
{
    // Draws the fade-in Clash-of-Clans build grid, tile hover/selection diamonds, and facing arrow.
    public class UIGridVisuals : MonoBehaviour
    {
        public static readonly Color ValidColor   = new Color(0.58f, 0.86f, 0.44f, 0.92f);
        public static readonly Color InvalidColor = new Color(0.86f, 0.34f, 0.28f, 0.92f);
        public static readonly Color InspectColor = new Color(0.96f, 0.70f, 0.30f, 0.95f);
        public static readonly Color DeleteColor  = new Color(0.84f, 0.32f, 0.27f, 0.95f);

        private static readonly Color GridInnerColor  = new Color(0.95f, 0.91f, 0.81f, 0.24f);
        private static readonly Color GridBorderColor = new Color(0.90f, 0.78f, 0.56f, 0.52f);

        private Material _lineMat;
        private LineRenderer _hoverDiamond;
        private LineRenderer _selectedDiamond;
        private LineRenderer _arrowShaft;
        private LineRenderer _arrowHead;

        private GameObject _gridRoot;
        private readonly List<LineRenderer> _gridLines = new List<LineRenderer>();
        private LineRenderer _gridBorder;
        private GridOverlayMode _gridMode = GridOverlayMode.OnBuild;
        private float _gridAlpha;

        private void Awake()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null) _lineMat = new Material(shader);

            _hoverDiamond    = CreateLine("HoverTile", 4, 0.06f, 5000, loop: true);
            _selectedDiamond = CreateLine("SelectedTile", 4, 0.06f, 4990, loop: true);
            _arrowShaft      = CreateLine("ArrowShaft", 2, 0.08f, 5020, loop: false);
            _arrowHead       = CreateLine("ArrowHead", 3, 0.08f, 5025, loop: false);
        }

        private void OnEnable()
        {
            UIEvents.OnGridOverlayToggled += OnGridToggle;
            UIEvents.OnGridOverlayModeChanged += OnGridModeChanged;
        }

        private void OnDisable()
        {
            UIEvents.OnGridOverlayToggled -= OnGridToggle;
            UIEvents.OnGridOverlayModeChanged -= OnGridModeChanged;
        }

        private void OnDestroy()
        {
            if (_lineMat != null) Destroy(_lineMat);
        }

        private void OnGridToggle(bool visible) => _gridMode = visible ? GridOverlayMode.AlwaysOn : GridOverlayMode.Off;
        private void OnGridModeChanged(GridOverlayMode mode) => _gridMode = mode;

        public void InitGridOverlay()
        {
            _gridMode = (GridOverlayMode)Mathf.Clamp(PlayerPrefs.GetInt("UI_GridMode", (int)GridOverlayMode.OnBuild), 0, 2);
            BuildGridLines();
            _gridAlpha = _gridMode == GridOverlayMode.AlwaysOn ? 1f : 0f;
            ApplyGridAlpha(_gridAlpha);
        }

        public void UpdateGridFade(bool modalOpen, bool isPlacingOrMoving)
        {
            if (_gridRoot == null) return;
            float target = 0f;
            if (!modalOpen)
            {
                if (_gridMode == GridOverlayMode.AlwaysOn) target = 1f;
                else if (_gridMode == GridOverlayMode.OnBuild && isPlacingOrMoving) target = 1f;
            }

            if (Mathf.Abs(_gridAlpha - target) > 0.002f)
            {
                _gridAlpha = Mathf.MoveTowards(_gridAlpha, target, Time.unscaledDeltaTime * 6.5f);
                ApplyGridAlpha(_gridAlpha);
            }
        }

        public void ShowHover(Vector2Int cell, Color color) => DrawDiamond(_hoverDiamond, cell, color);
        public void HideHover() { if (_hoverDiamond != null) _hoverDiamond.enabled = false; }
        public void HideSelected() { if (_selectedDiamond != null) _selectedDiamond.enabled = false; }

        public void ShowSelected(Vector2Int cell, Direction dir)
        {
            DrawDiamond(_selectedDiamond, cell, InspectColor);
            ShowArrow(cell, dir, InspectColor);
        }

        public void ShowArrow(Vector2Int cell, Direction dir, Color color)
        {
            if (_arrowShaft == null || _arrowHead == null || GameManager.Instance == null) return;

            Vector2Int step = dir == Direction.N ? Vector2Int.up
                            : dir == Direction.S ? Vector2Int.down
                            : dir == Direction.W ? Vector2Int.left : Vector2Int.right;

            Vector3 center = GameManager.Instance.GridToWorldCenter(cell);
            Vector3 vec = GameManager.Instance.GridToWorldCenter(cell + step) - center;
            vec.z = 0f;
            if (vec.sqrMagnitude < 0.0001f) return;

            Vector3 unit = vec.normalized;
            Vector3 perp = new Vector3(-unit.y, unit.x, 0f);
            Vector3 start = center + vec * 0.14f;
            Vector3 tip   = center + vec * 0.56f;

            _arrowShaft.startColor = _arrowShaft.endColor = color;
            _arrowShaft.SetPosition(0, start);
            _arrowShaft.SetPosition(1, tip);
            _arrowShaft.enabled = true;

            _arrowHead.startColor = _arrowHead.endColor = color;
            _arrowHead.SetPosition(0, tip - unit * 0.24f + perp * 0.17f);
            _arrowHead.SetPosition(1, tip);
            _arrowHead.SetPosition(2, tip - unit * 0.24f - perp * 0.17f);
            _arrowHead.enabled = true;
        }

        public void HideArrow()
        {
            if (_arrowShaft != null) _arrowShaft.enabled = false;
            if (_arrowHead != null) _arrowHead.enabled = false;
        }

        private void BuildGridLines()
        {
            if (_gridRoot != null) Destroy(_gridRoot);
            _gridLines.Clear();
            _gridBorder = null;

            if (GameManager.Instance == null || GameManager.Instance.FloorGenerator == null || GameManager.Instance.Grid == null)
                return;

            FloorGenerator floor = GameManager.Instance.FloorGenerator;
            Grid grid = GameManager.Instance.Grid;
            _gridRoot = new GameObject("UI_IsometricGrid");
            _gridRoot.transform.SetParent(transform, false);

            int minX = floor.MinX, maxX = floor.MaxX, minY = floor.MinY, maxY = floor.MaxY;
            Vector3 off = floor.center;

            for (int x = minX + 1; x <= maxX; x++)
                AddGridSegment(grid.CellToWorld(new Vector3Int(x, minY, 0)) + off, grid.CellToWorld(new Vector3Int(x, maxY + 1, 0)) + off);
            for (int y = minY + 1; y <= maxY; y++)
                AddGridSegment(grid.CellToWorld(new Vector3Int(minX, y, 0)) + off, grid.CellToWorld(new Vector3Int(maxX + 1, y, 0)) + off);

            _gridBorder = CreateLine("GridBorder", 4, 0.055f, FloorGenerator.FloorBodySortingOrder + 12, loop: true, parent: _gridRoot.transform);
            _gridBorder.enabled = true;
            SetQuad(_gridBorder,
                grid.CellToWorld(new Vector3Int(minX, minY, 0)) + off,
                grid.CellToWorld(new Vector3Int(maxX + 1, minY, 0)) + off,
                grid.CellToWorld(new Vector3Int(maxX + 1, maxY + 1, 0)) + off,
                grid.CellToWorld(new Vector3Int(minX, maxY + 1, 0)) + off);
        }

        private void AddGridSegment(Vector3 a, Vector3 b)
        {
            LineRenderer lr = CreateLine("GridLine", 2, 0.03f, FloorGenerator.FloorBodySortingOrder + 10, loop: false, parent: _gridRoot.transform);
            a.z = b.z = 0f;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.enabled = true;
            _gridLines.Add(lr);
        }

        private void ApplyGridAlpha(float alpha)
        {
            if (_gridRoot == null) return;
            bool show = alpha > 0.005f;
            if (_gridRoot.activeSelf != show) _gridRoot.SetActive(show);
            if (!show) return;

            Color inner = new Color(GridInnerColor.r, GridInnerColor.g, GridInnerColor.b, GridInnerColor.a * alpha);
            foreach (LineRenderer lr in _gridLines)
                if (lr != null) lr.startColor = lr.endColor = inner;

            if (_gridBorder != null)
                _gridBorder.startColor = _gridBorder.endColor = new Color(GridBorderColor.r, GridBorderColor.g, GridBorderColor.b, GridBorderColor.a * alpha);
        }

        private static void DrawDiamond(LineRenderer lr, Vector2Int cell, Color color)
        {
            if (lr == null || GameManager.Instance == null || GameManager.Instance.Grid == null) return;
            Grid g = GameManager.Instance.Grid;
            lr.startColor = lr.endColor = color;
            SetQuad(lr,
                g.CellToWorld(new Vector3Int(cell.x, cell.y, 0)),
                g.CellToWorld(new Vector3Int(cell.x + 1, cell.y, 0)),
                g.CellToWorld(new Vector3Int(cell.x + 1, cell.y + 1, 0)),
                g.CellToWorld(new Vector3Int(cell.x, cell.y + 1, 0)));
            lr.enabled = true;
        }

        private static void SetQuad(LineRenderer lr, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
        {
            p0.z = p1.z = p2.z = p3.z = 0f;
            lr.SetPosition(0, p0); lr.SetPosition(1, p1); lr.SetPosition(2, p2); lr.SetPosition(3, p3);
        }

        private LineRenderer CreateLine(string objName, int count, float width, int order, bool loop, Transform parent = null)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent != null ? parent : transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = count;
            lr.startWidth = lr.endWidth = width;
            lr.sortingOrder = order;
            if (_lineMat != null) lr.sharedMaterial = _lineMat;
            lr.enabled = false;
            return lr;
        }
    }
}
