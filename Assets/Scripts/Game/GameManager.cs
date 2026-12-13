using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Carcassonne {
    // Показує поле та передає ігрові дії до машини станів.
    public class GameManager : MonoBehaviour {
        public const float MeepleSizeInTiles = 0.5f;

        [SerializeField] private Camera _camera;
        [SerializeField] private RawImage _boardImage;
        [SerializeField] private TileData[] _tiles = new TileData[0];
        [SerializeField] private TileData _baseStarter;
        [SerializeField] private TileData _riverSource;
        [SerializeField] private TileData _riverLake;
        [SerializeField] private MeepleData[] _figures = new MeepleData[0];
        [SerializeField] private float _botDelay = 1.5f;
        private static Color _highlight = new Color32(255, 220, 116, 216);
        private static Color _gold = new Color32(255, 202, 69, 255);
        private static Color32 _markerCenter = new Color32(24, 45, 79, 255);
        private List<SpriteRenderer> _tileViews = new List<SpriteRenderer>();
        private List<SpriteRenderer> _figureViews = new List<SpriteRenderer>();
        private List<SpriteRenderer> _markers = new List<SpriteRenderer>();
        private Vector3[] _boardCorners = new Vector3[4];
        private Canvas _canvas;
        private Rect _boardViewport;
        private RenderTexture _boardTexture;
        private SpriteRenderer _ghost;
        private Sprite _cellMarker;
        private Sprite _figureMarker;
        private float _advanceAt;
        private bool _fit = true;
        private bool _inputBlocked;
        private UIManager _uiManager;
        private bool _hasSelectedTile;
        private Vector2Int _selectedTilePosition;

        public GameStateMachine Game { get; private set; }
        public bool ShowLegalMoves { get; private set; }
        public MeepleType SelectedFigure { get; private set; }
        public bool HumanPlacingTile {
            get { return Game != null && Game.State == TurnState.PlaceTile && !Game.IsBotTurn; }
        }
        public bool CanConfirmTile {
            get { return HumanPlacingTile && !_inputBlocked && _hasSelectedTile; }
        }
        public bool HumanPlacingFigure {
            get { return Game != null && Game.State == TurnState.PlaceMeeple && !Game.IsBotTurn; }
        }

        private void Awake() {
            ShowLegalMoves = true;
            SelectedFigure = MeepleType.Normal;
            _canvas = _boardImage.GetComponentInParent<Canvas>(includeInactive: true);
            _ghost = CreateSprite("Прев’ю плитки", 1);
            _ghost.color = new Color(1f, 1f, 1f, 0.72f);
            _cellMarker = CreateMarkerSprite(circle: false);
            _figureMarker = CreateMarkerSprite(circle: true);
        }

        // Панель передає посилання на себе, поки вона активна.
        public void SetUIManager(UIManager uiManager) {
            _uiManager = uiManager;
        }

        private void OnDestroy() {
            ReleaseBoardTexture();
            if (_cellMarker != null) {
                Destroy(_cellMarker.texture);
                Destroy(_cellMarker);
            }
            if (_figureMarker != null) {
                Destroy(_figureMarker.texture);
                Destroy(_figureMarker);
            }
        }

        private void Update() {
            _ghost.enabled = false;
            if (Game != null) UpdateViewport();
            if (Game == null || _inputBlocked || Game.ResultsReady) {
                HideUnused(_markers, 0);
                return;
            }
            MoveCamera();
            AdvanceGame();
            HandleBoardInput();
            RefreshMarkers();
        }

        // Камера малює плитки поверх спільного дерев’яного тла через прозору текстуру.
        private void UpdateViewport() {
            _boardImage.rectTransform.GetWorldCorners(_boardCorners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(null, _boardCorners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(null, _boardCorners[2]);
            int width = Mathf.RoundToInt(max.x - min.x);
            int height = Mathf.RoundToInt(max.y - min.y);
            if (width < 1 || height < 1) return;

            _boardViewport = new Rect(min, new Vector2(width, height));
            if (_boardTexture == null || _boardTexture.width != width || _boardTexture.height != height) {
                ReleaseBoardTexture();
                _boardTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                _boardTexture.name = "Зображення ігрового поля";
                _boardTexture.wrapMode = TextureWrapMode.Clamp;
                _camera.targetTexture = _boardTexture;
                _boardImage.texture = _boardTexture;
                _camera.aspect = (float)width / height;
                if (_fit) FitBoard();
            }
            _camera.enabled = true;
        }

        private void ReleaseBoardTexture() {
            if (_boardTexture == null) return;
            if (_camera != null) _camera.targetTexture = null;
            if (_boardImage != null) _boardImage.texture = null;
            _boardTexture.Release();
            Destroy(_boardTexture);
            _boardTexture = null;
        }

        // Пікселі текстури поля відлічуються від нижнього лівого кута області Canvas.
        private Vector3 BoardWorldPoint(Vector2 pointer) {
            return _camera.ScreenToWorldPoint(pointer - _boardViewport.position);
        }

        // Починає партію з параметрами, вибраними в головному меню.
        public void StartGame(bool expansions, int botCount, PlayerColor humanColor) {
#if UNITY_EDITOR
            RestoreMissingTileReferences();
#endif
            _inputBlocked = false;
            _fit = true;
            Game = new GameStateMachine(_tiles, _baseStarter, _riverSource, _riverLake, expansions, botCount, humanColor);
            Game.Advance();
            AfterAction();
            Canvas.ForceUpdateCanvases();
            UpdateViewport();
        }

#if UNITY_EDITOR
        // Відкрита сцена може втратити посилання, якщо колоду видалили й згенерували знову.
        private void RestoreMissingTileReferences() {
            const string folder = "Assets/Resources/Tiles";
            if (_baseStarter == null) _baseStarter = UnityEditor.AssetDatabase.LoadAssetAtPath<TileData>($"{folder}/starting_path_c-p-f-p.asset");
            if (_riverSource == null) _riverSource = UnityEditor.AssetDatabase.LoadAssetAtPath<TileData>($"{folder}/starting_river_p-p-r-f.asset");
            if (_riverLake == null) _riverLake = UnityEditor.AssetDatabase.LoadAssetAtPath<TileData>($"{folder}/ending_river_cloister_r-f-f-f.asset");
            bool allTilesAssigned = _tiles.Length > 0;
            foreach (TileData tile in _tiles) {
                if (tile == null) {
                    allTilesAssigned = false;
                    break;
                }
            }
            if (allTilesAssigned) return;

            List<TileData> tiles = new List<TileData>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:TileData", new string[] { folder })) {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                TileData tile = UnityEditor.AssetDatabase.LoadAssetAtPath<TileData>(path);
                if (tile == null || tile == _baseStarter) continue;
                if (tile == _riverSource || tile == _riverLake) continue;
                tiles.Add(tile);
            }
            _tiles = tiles.ToArray();
        }
#endif

        public void OpenSetup() {
            Game = null;
            _camera.enabled = false;
            ReleaseBoardTexture();
            _hasSelectedTile = false;
            _ghost.enabled = false;
            HideUnused(_markers, 0);
            HideUnused(_tileViews, 0);
            HideUnused(_figureViews, 0);
            if (_uiManager != null) _uiManager.Refresh();
        }

        public void SetInputBlocked(bool blocked) {
            _inputBlocked = blocked;
            if (!blocked) return;
            _ghost.enabled = false;
            HideUnused(_markers, 0);
        }

        public void Rotate(int steps) {
            if (_inputBlocked || !HumanPlacingTile) return;
            Game.Rotate(steps);
            if (_hasSelectedTile) {
                if (!IsLegalTilePosition(_selectedTilePosition)) _hasSelectedTile = false;
            }
            if (_uiManager != null) _uiManager.Refresh();
        }

        // Лише підтвердження додає плитку на поле й відкриває дію з підданцем.
        public void ConfirmTile() {
            if (!CanConfirmTile) return;
            if (!Game.TryPlaceTile(_selectedTilePosition)) return;

            _ghost.enabled = false;
            AfterAction();
        }

        public void SetShowLegalMoves(bool show) {
            ShowLegalMoves = show;
            if (_uiManager != null) _uiManager.Refresh();
        }

        public void SkipMeeple() {
            if (_inputBlocked || Game == null) return;

            bool skipped = Game.SkipMeeple();
            if (skipped) AfterAction();
        }

        public void SelectFigure(MeepleType type) {
            if (!HumanPlacingFigure || !HasOption(type)) return;
            SelectedFigure = type;
            if (_uiManager != null) _uiManager.Refresh();
        }

        public bool HasOption(MeepleType type) {
            if (Game == null || Game.State != TurnState.PlaceMeeple) return false;
            foreach (var (_, optionType) in Game.MeepleOptions) {
                if (optionType == type) return true;
            }
            return false;
        }

        public void FrameBoard() {
            _fit = true;
            FitBoard();
        }

        // Автоматичні стани змінюються щокадру, а видимі дії бота мають паузу.
        private void AdvanceGame() {
            if (Time.unscaledTime < _advanceAt || HumanPlacingTile || HumanPlacingFigure) return;
            Game.Advance();
            AfterAction();
        }

        private void AfterAction() {
            _hasSelectedTile = false;
            RefreshBoard();
            if (HasOption(MeepleType.Normal)) SelectedFigure = MeepleType.Normal;
            else SelectedFigure = MeepleType.Abbot;
            _advanceAt = Time.unscaledTime;
            if (Game.IsBotTurn) {
                switch (Game.State) {
                    case TurnState.PlaceTile:
                    case TurnState.PlaceMeeple:
                    case TurnState.ScoreCompleted:
                        _advanceAt += _botDelay;
                        break;
                }
            }
            if (_uiManager != null) _uiManager.Refresh();
        }

        private SpriteRenderer CreateSprite(string objectName, int sortingOrder) {
            GameObject spriteObject = new GameObject(objectName);
            spriteObject.transform.SetParent(transform, false);
            SpriteRenderer renderer = spriteObject.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
            renderer.enabled = false;
            return renderer;
        }

        private static void SetSprite(SpriteRenderer renderer, Sprite sprite, Vector2 position, float clockwise, float size) {
            renderer.enabled = sprite != null;
            if (!renderer.enabled) return;
            renderer.sprite = sprite;
            float scale = size / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            renderer.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 0, -clockwise));
            renderer.transform.localScale = new Vector3(scale, scale, 1);
        }

        public Sprite FigureSprite(PlayerColor color, MeepleType type = MeepleType.Normal) {
            foreach (MeepleData figure in _figures) {
                if (figure != null && figure.Color == color && figure.Type == type) return figure.Sprite;
            }
            return null;
        }

        // Синхронізує плитки й фігурки з поточним станом поля.
        private void RefreshBoard() {
            int tileCount = Game.PlacedTiles.Count;
            int figureCount = 0;
            for (int i = 0; i < tileCount; i++) {
                PlacedTile tile = Game.PlacedTiles[i];
                if (_tileViews.Count == i) _tileViews.Add(CreateSprite("Плитка", 0));
                SetSprite(_tileViews[i], tile.Data.Sprite, tile.Position, tile.RotationDegrees, 1f);
                for (int segment = 0; segment < tile.Data.Segments.Length; segment++) {
                    Meeple meeple;
                    if (!Game.TryGetMeeple(tile.Position, segment, out meeple)) continue;
                    if (_figureViews.Count == figureCount) _figureViews.Add(CreateSprite("Фігурка", 2));
                    bool farmer = tile.Data.Segments[segment].Type == FeatureType.Field;
                    Sprite sprite = FigureSprite(Game.PlayerColors[meeple.PlayerId], meeple.Type);
                    Vector2 position = (Vector2)tile.Position + tile.GetMeeplePosition(segment);
                    float angle = 0f;
                    if (farmer) angle = 90f;
                    SetSprite(_figureViews[figureCount], sprite, position, angle, MeepleSizeInTiles);
                    figureCount++;
                }
            }
            HideUnused(_tileViews, tileCount);
            HideUnused(_figureViews, figureCount);
            if (_fit) FitBoard();
        }

        private static void HideUnused(List<SpriteRenderer> renderers, int start) {
            for (int i = start; i < renderers.Count; i++) renderers[i].enabled = false;
        }

        // Обрамляє всі плитки та залишає місце для наступних ходів.
        private void FitBoard() {
            if (Game == null || Game.PlacedTiles.Count == 0) return;
            Vector2 min = Game.PlacedTiles[0].Position;
            Vector2 max = min;
            foreach (PlacedTile tile in Game.PlacedTiles) {
                min = Vector2.Min(min, tile.Position);
                max = Vector2.Max(max, tile.Position);
            }
            Vector2 size = (max - min) / 2f + Vector2.one * 1.7f;
            Vector2 center = (min + max) / 2f;
            _camera.transform.position = new Vector3(center.x, center.y, _camera.transform.position.z);
            _camera.orthographicSize = Mathf.Max(2.7f, size.y, size.x / _camera.aspect);
        }

        private void MoveCamera() {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null) {
                Vector2 movement = Vector2.zero;
                if (keyboard.dKey.isPressed) movement.x++;
                if (keyboard.aKey.isPressed) movement.x--;
                if (keyboard.wKey.isPressed) movement.y++;
                if (keyboard.sKey.isPressed) movement.y--;
                if (movement != Vector2.zero) {
                    _fit = false;
                    _camera.transform.position += (Vector3)(movement.normalized * Time.unscaledDeltaTime * _camera.orthographicSize);
                }
            }
            Mouse mouse = Mouse.current;
            if (mouse == null || !_boardViewport.Contains(mouse.position.ReadValue())) return;
            Vector2 delta = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed && delta != Vector2.zero) {
                _fit = false;
                _camera.transform.position -= (Vector3)(delta * (2f * _camera.orthographicSize / _camera.pixelHeight));
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Approximately(scroll, 0f)) return;
            _fit = false;
            Vector3 before = BoardWorldPoint(mouse.position.ReadValue());
            float factor = 0.88f;
            if (scroll <= 0) factor = 1f / 0.88f;
            _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize * factor, 1.2f, 80f);
            _camera.transform.position += before - BoardWorldPoint(mouse.position.ReadValue());
        }

        // Підсвічування є підказкою. Допустимість кліку завжди перевіряє гра.
        private void HandleBoardInput() {
            Mouse mouse = Mouse.current;
            if (HumanPlacingTile) {
                PreviewTilePlacement(mouse);
                return;
            }
            if (mouse == null) return;
            Vector2 pointer = mouse.position.ReadValue();
            if (!_boardViewport.Contains(pointer)) return;
            if (HumanPlacingFigure && mouse.leftButton.wasPressedThisFrame) {
                int segment = HoveredSegment(pointer);
                if (segment < 0) return;
                bool placed = Game.TryPlaceMeeple(segment, SelectedFigure);
                if (placed) AfterAction();
            }
        }

        // Обрана клітинка зберігається, навіть коли курсор переходить до кнопки.
        private void PreviewTilePlacement(Mouse mouse) {
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) {
                Vector2 pointer = mouse.position.ReadValue();
                if (_boardViewport.Contains(pointer)) ToggleTileSelection(Vector2Int.RoundToInt(BoardWorldPoint(pointer)));
            }
            if (_hasSelectedTile) {
                SetSprite(_ghost, Game.DrawnTile.Sprite, _selectedTilePosition, Game.Rotation * 90f, 1f);
            }
        }

        private void ToggleTileSelection(Vector2Int position) {
            if (!IsLegalTilePosition(position)) return;
            if (_hasSelectedTile && _selectedTilePosition == position) {
                _hasSelectedTile = false;
            }
            else {
                _selectedTilePosition = position;
                _hasSelectedTile = true;
            }
            if (_uiManager != null) _uiManager.Refresh();
        }

        private bool IsLegalTilePosition(Vector2Int position) {
            foreach (var placement in Game.ValidPlacements) {
                if (placement.pos == position && placement.rotation == Game.Rotation) return true;
            }
            return false;
        }

        private int HoveredSegment(Vector2 pointer) {
            PlacedTile tile = Game.TurnTile;
            float radius = 13f * _canvas.scaleFactor;
            float nearest = radius * radius;
            int candidate = -1;
            foreach (var (segment, type) in Game.MeepleOptions) {
                if (type != SelectedFigure) continue;
                Vector2 center = (Vector2)_camera.WorldToScreenPoint((Vector2)tile.Position + tile.GetMeeplePosition(segment)) + _boardViewport.position;
                float distance = (pointer - center).sqrMagnitude;
                if (distance > nearest) continue;
                nearest = distance;
                candidate = segment;
            }
            return candidate;
        }

        // Повторно використовує позначки, доки гравець обирає клітинку або сегмент.
        private void RefreshMarkers() {
            int used = 0;
            if (Game.TurnTile != null) {
                ShowMarker(used, _cellMarker, Game.TurnTile.Position, _gold, 0.99f);
                used++;
            }
            if (HumanPlacingTile && ShowLegalMoves) {
                foreach (var (position, rotation) in Game.ValidPlacements) {
                    if (rotation != Game.Rotation) continue;
                    ShowMarker(used, _cellMarker, position, _highlight, 0.96f);
                    used++;
                }
            }
            if (HumanPlacingFigure) {
                Mouse mouse = Mouse.current;
                Vector2 pointer = new Vector2(-1f, -1f);
                if (mouse != null) pointer = mouse.position.ReadValue();
                int hovered = -1;
                if (_boardViewport.Contains(pointer)) hovered = HoveredSegment(pointer);
                float size = Mathf.Clamp(36f * _canvas.scaleFactor * _camera.orthographicSize / _camera.pixelHeight, 0.10f, 0.30f);
                foreach (var (segment, type) in Game.MeepleOptions) {
                    if (type != SelectedFigure) continue;
                    Vector2 position = (Vector2)Game.TurnTile.Position + Game.TurnTile.GetMeeplePosition(segment);
                    Color color = _gold;
                    if (segment == hovered) color = Color.white;
                    ShowMarker(used, _figureMarker, position, color, size);
                    used++;
                }
            }
            HideUnused(_markers, used);
        }

        private void ShowMarker(int index, Sprite sprite, Vector2 position, Color color, float size) {
            if (_markers.Count == index) _markers.Add(CreateSprite("Позначка ходу", 3));
            SpriteRenderer renderer = _markers[index];
            renderer.color = color;
            SetSprite(renderer, sprite, position, 0, size);
        }

        // Малює контур клітинки або точку для фігурки на маленькій текстурі.
        private static Sprite CreateMarkerSprite(bool circle) {
            const int size = 32;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    if (circle) {
                        Vector2 offset = new Vector2(x + 0.5f, y + 0.5f) - Vector2.one * (size / 2f);
                        if (offset.sqrMagnitude < 121f) pixels[y * size + x] = _markerCenter;
                        else if (offset.sqrMagnitude <= 225f) pixels[y * size + x] = Color.white;
                    } else {
                        bool border = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                        byte alpha = 24;
                        if (border) alpha = 255;
                        pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                    }
                }
            }
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
