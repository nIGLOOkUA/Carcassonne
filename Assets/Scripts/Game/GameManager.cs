using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Carcassonne {
    // Показує поле та передає ігрові дії до машини станів.
    public sealed class GameManager : MonoBehaviour {
        // Найбільший вимір фігурки як частка сторони плитки.
        public const float MeepleSizeInTiles = 0.45f;

        [SerializeField] private Camera _camera;
        [SerializeField] private RawImage _boardImage;
        [SerializeField] private TileData[] _tiles = Array.Empty<TileData>();
        [SerializeField] private TileData _baseStarter;
        [SerializeField] private TileData _riverSource;
        [SerializeField] private TileData _riverLake;
        [SerializeField] private MeepleData[] _figures = Array.Empty<MeepleData>();
        [SerializeField, Min(0f)] private float _botDelay = 1.5f;

        private static readonly Color _highlight = new Color32(255, 220, 116, 216);
        private static readonly Color _gold = new Color32(255, 202, 69, 255);
        private static readonly Color32 _markerCenter = new Color32(24, 45, 79, 255);
        private readonly List<SpriteRenderer> _tileViews = new();
        private readonly List<SpriteRenderer> _figureViews = new();
        private readonly List<SpriteRenderer> _markers = new();
        private readonly Vector3[] _boardCorners = new Vector3[4];
        private Canvas _canvas;
        private Rect _boardViewport;
        private RenderTexture _boardTexture;
        private SpriteRenderer _ghost;
        private Sprite _cellMarker;
        private Sprite _figureMarker;
        private float _advanceAt;
        private bool _fit = true;
        private bool _inputBlocked;
        private Vector2Int? _selectedTilePosition;

        public GameStateMachine Game { get; private set; }
        public bool ShowLegalMoves { get; private set; } = true;
        public MeepleType SelectedFigure { get; private set; } = MeepleType.Normal;
        public FeatureType? HoveredFeature { get; private set; }
        public bool HumanPlacingTile => Game is { State: TurnState.PlaceTile, IsBotTurn: false };
        public bool CanConfirmTile => HumanPlacingTile && !_inputBlocked && _selectedTilePosition.HasValue;
        public bool HumanPlacingFigure => Game is { State: TurnState.PlaceMeeple, IsBotTurn: false };
        public event Action Changed;
        public event Action HoveredFeatureChanged;

        private void Awake() {
            _canvas = _boardImage.GetComponentInParent<Canvas>(includeInactive: true);
            _ghost = CreateSprite("Прев’ю плитки", 1);
            _ghost.color = new Color(1f, 1f, 1f, 0.72f);
            _cellMarker = CreateMarkerSprite(circle: false);
            _figureMarker = CreateMarkerSprite(circle: true);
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
            var min = RectTransformUtility.WorldToScreenPoint(null, _boardCorners[0]);
            var max = RectTransformUtility.WorldToScreenPoint(null, _boardCorners[2]);
            int width = Mathf.RoundToInt(max.x - min.x);
            int height = Mathf.RoundToInt(max.y - min.y);
            if (width < 1 || height < 1) return;

            _boardViewport = new Rect(min, new Vector2(width, height));
            if (_boardTexture == null || _boardTexture.width != width || _boardTexture.height != height) {
                ReleaseBoardTexture();
                _boardTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) {
                    name = "Зображення ігрового поля",
                    wrapMode = TextureWrapMode.Clamp
                };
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
        private Vector3 BoardWorldPoint(Vector2 pointer) =>
            _camera.ScreenToWorldPoint(pointer - _boardViewport.position);

        // Починає партію з параметрами, вибраними в головному меню.
        public void StartGame(bool expansions, int botCount, PlayerColor humanColor) {
#if UNITY_EDITOR
            RestoreMissingTileReferences();
#endif
            _inputBlocked = false;
            _fit = true;
            Game = new GameStateMachine(_tiles, _baseStarter, _riverSource, _riverLake,
                expansions, botCount, humanColor);
            Game.Advance();
            AfterAction();
            Canvas.ForceUpdateCanvases();
            UpdateViewport();
        }

#if UNITY_EDITOR
        // Відкрита сцена може втратити посилання, якщо колоду видалили й згенерували знову.
        private void RestoreMissingTileReferences() {
            const string folder = "Assets/Resources/Tiles";
            if (_baseStarter == null)
                _baseStarter = UnityEditor.AssetDatabase.LoadAssetAtPath<TileData>($"{folder}/starting_path_c-p-f-p.asset");
            if (_riverSource == null)
                _riverSource = UnityEditor.AssetDatabase.LoadAssetAtPath<TileData>($"{folder}/starting_river_p-p-r-f.asset");
            if (_riverLake == null)
                _riverLake = UnityEditor.AssetDatabase.LoadAssetAtPath<TileData>($"{folder}/ending_river_cloister_r-f-f-f.asset");

            if (_tiles.Length > 0 && !Array.Exists(_tiles, tile => tile == null)) return;

            var tiles = new List<TileData>();
            foreach (string guid in UnityEditor.AssetDatabase.FindAssets("t:TileData", new[] { folder })) {
                string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                var tile = UnityEditor.AssetDatabase.LoadAssetAtPath<TileData>(path);
                if (tile != null && tile != _baseStarter && tile != _riverSource && tile != _riverLake) tiles.Add(tile);
            }
            _tiles = tiles.ToArray();
        }
#endif

        public void OpenSetup() {
            Game = null;
            _camera.enabled = false;
            ReleaseBoardTexture();
            _selectedTilePosition = null;
            SetHoveredFeature(null);
            _ghost.enabled = false;
            HideUnused(_markers, 0);
            HideUnused(_tileViews, 0);
            HideUnused(_figureViews, 0);
            Changed?.Invoke();
        }

        public void SetInputBlocked(bool blocked) {
            _inputBlocked = blocked;
            if (!blocked) return;
            SetHoveredFeature(null);
            _ghost.enabled = false;
            HideUnused(_markers, 0);
        }

        public void Rotate(int steps) {
            if (_inputBlocked || !HumanPlacingTile) return;
            Game.Rotate(steps);
            if (_selectedTilePosition is { } position && !IsLegalTilePosition(position))
                _selectedTilePosition = null;
            Changed?.Invoke();
        }

        // Лише підтвердження додає плитку на поле й відкриває дію з підданцем.
        public void ConfirmTile() {
            if (!CanConfirmTile || !Game.TryPlaceTile(_selectedTilePosition.Value)) return;
            _ghost.enabled = false;
            AfterAction();
        }

        public void SetShowLegalMoves(bool show) {
            ShowLegalMoves = show;
            Changed?.Invoke();
        }

        public void SkipMeeple() {
            if (!_inputBlocked && Game?.SkipMeeple() == true) AfterAction();
        }

        public void SelectFigure(MeepleType type) {
            if (!HumanPlacingFigure || !HasOption(type)) return;
            SelectedFigure = type;
            Changed?.Invoke();
        }

        public bool HasOption(MeepleType type) {
            if (Game?.State != TurnState.PlaceMeeple) return false;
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
            _selectedTilePosition = null;
            SetHoveredFeature(null);
            RefreshBoard();
            SelectedFigure = HasOption(MeepleType.Normal) ? MeepleType.Normal : MeepleType.Abbot;
            _advanceAt = Time.unscaledTime;
            if (Game.IsBotTurn && Game.State is TurnState.PlaceTile or TurnState.PlaceMeeple or TurnState.ScoreCompleted)
                _advanceAt += _botDelay;

            Changed?.Invoke();
        }

        private SpriteRenderer CreateSprite(string objectName, int sortingOrder) {
            var spriteObject = new GameObject(objectName);
            spriteObject.transform.SetParent(transform, false);
            var renderer = spriteObject.AddComponent<SpriteRenderer>();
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
            foreach (var figure in _figures) {
                if (figure != null && figure.Color == color && figure.Type == type) return figure.Sprite;
            }
            return null;
        }

        // Синхронізує плитки й фігурки з поточним станом поля.
        private void RefreshBoard() {
            int tileCount = Game.PlacedTiles.Count;
            int figureCount = 0;
            for (int i = 0; i < tileCount; i++) {
                var tile = Game.PlacedTiles[i];
                if (_tileViews.Count == i) _tileViews.Add(CreateSprite("Плитка", 0));
                SetSprite(_tileViews[i], tile.Data.Sprite, tile.Position, tile.RotationDegrees, 1f);

                for (int segment = 0; segment < tile.Data.Segments.Count; segment++) {
                    if (!Game.TryGetMeeple(tile.Position, segment, out var meeple)) continue;
                    if (_figureViews.Count == figureCount) _figureViews.Add(CreateSprite("Фігурка", 2));
                    bool farmer = tile.Data.Segments[segment].Type == FeatureType.Field;
                    var sprite = FigureSprite(Game.PlayerColors[meeple.PlayerId], meeple.Type);
                    var position = (Vector2)tile.Position + tile.GetMeeplePosition(segment);
                    SetSprite(_figureViews[figureCount++], sprite, position, farmer ? 90f : 0f, MeepleSizeInTiles);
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
            foreach (var tile in Game.PlacedTiles) {
                min = Vector2.Min(min, tile.Position);
                max = Vector2.Max(max, tile.Position);
            }
            var size = (max - min) / 2f + Vector2.one * 1.7f;
            var center = (min + max) / 2f;
            _camera.transform.position = new Vector3(center.x, center.y, _camera.transform.position.z);
            _camera.orthographicSize = Mathf.Max(2.7f, size.y, size.x / _camera.aspect);
        }

        private void MoveCamera() {
            var keyboard = Keyboard.current;
            if (keyboard != null) {
                var movement = new Vector2(
                    (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                    (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
                if (movement != Vector2.zero) {
                    _fit = false;
                    _camera.transform.position += (Vector3)(movement.normalized * Time.unscaledDeltaTime * _camera.orthographicSize);
                }
            }

            var mouse = Mouse.current;
            if (mouse == null || !_boardViewport.Contains(mouse.position.ReadValue())) return;
            var delta = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed && delta != Vector2.zero) {
                _fit = false;
                _camera.transform.position -= (Vector3)(delta * (2f * _camera.orthographicSize / _camera.pixelHeight));
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Approximately(scroll, 0f)) return;
            _fit = false;
            var before = BoardWorldPoint(mouse.position.ReadValue());
            float factor = scroll > 0 ? 0.88f : 1f / 0.88f;
            _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize * factor, 1.2f, 80f);
            _camera.transform.position += before - BoardWorldPoint(mouse.position.ReadValue());
        }

        // Підсвічування є підказкою. Допустимість кліку завжди перевіряє гра.
        private void HandleBoardInput() {
            var mouse = Mouse.current;
            if (HumanPlacingTile) {
                PreviewTilePlacement(mouse);
                return;
            }

            if (mouse == null) return;
            var pointer = mouse.position.ReadValue();
            if (!_boardViewport.Contains(pointer)) return;

            if (HumanPlacingFigure && mouse.leftButton.wasPressedThisFrame) {
                int segment = HoveredSegment(pointer);
                if (segment >= 0 && Game.TryPlaceMeeple(segment, SelectedFigure)) AfterAction();
            }
        }

        // Обрана клітинка зберігається, навіть коли курсор переходить до кнопки.
        private void PreviewTilePlacement(Mouse mouse) {
            if (mouse != null && mouse.leftButton.wasPressedThisFrame) {
                var pointer = mouse.position.ReadValue();
                if (_boardViewport.Contains(pointer))
                    ToggleTileSelection(Vector2Int.RoundToInt(BoardWorldPoint(pointer)));
            }

            if (_selectedTilePosition is { } position)
                SetSprite(_ghost, Game.DrawnTile.Sprite, position, Game.Rotation * 90f, 1f);
        }

        private void ToggleTileSelection(Vector2Int position) {
            if (!IsLegalTilePosition(position)) return;
            _selectedTilePosition = _selectedTilePosition == position ? null : position;
            Changed?.Invoke();
        }

        private bool IsLegalTilePosition(Vector2Int position) {
            foreach (var placement in Game.ValidPlacements) {
                if (placement.pos == position && placement.rotation == Game.Rotation) return true;
            }
            return false;
        }

        private int HoveredSegment(Vector2 pointer) {
            var tile = Game.TurnTile;
            float radius = 13f * _canvas.scaleFactor;
            float nearest = radius * radius;
            int candidate = -1;
            foreach (var (segment, type) in Game.MeepleOptions) {
                if (type != SelectedFigure) continue;

                Vector2 center = (Vector2)_camera.WorldToScreenPoint((Vector2)tile.Position + tile.GetMeeplePosition(segment))
                    + _boardViewport.position;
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
            FeatureType? hoveredFeature = null;
            if (Game.TurnTile != null) {
                ShowMarker(used++, _cellMarker, Game.TurnTile.Position, _gold, 0.99f);
            }
            if (HumanPlacingTile && ShowLegalMoves) {
                foreach (var (position, rotation) in Game.ValidPlacements) {
                    if (rotation == Game.Rotation) ShowMarker(used++, _cellMarker, position, _highlight, 0.96f);
                }
            }
            if (HumanPlacingFigure) {
                var mouse = Mouse.current;
                var pointer = mouse == null ? new Vector2(-1f, -1f) : mouse.position.ReadValue();
                int hovered = _boardViewport.Contains(pointer) ? HoveredSegment(pointer) : -1;
                if (hovered >= 0) hoveredFeature = Game.TurnTile.Data.Segments[hovered].Type;
                float size = Mathf.Clamp(36f * _canvas.scaleFactor * _camera.orthographicSize / _camera.pixelHeight, 0.10f, 0.30f);
                foreach (var (segment, type) in Game.MeepleOptions) {
                    if (type != SelectedFigure) continue;
                    var position = (Vector2)Game.TurnTile.Position + Game.TurnTile.GetMeeplePosition(segment);
                    ShowMarker(used++, _figureMarker, position, segment == hovered ? Color.white : _gold, size);
                }
            }
            HideUnused(_markers, used);
            SetHoveredFeature(hoveredFeature);
        }

        private void SetHoveredFeature(FeatureType? feature) {
            if (HoveredFeature == feature) return;
            HoveredFeature = feature;
            HoveredFeatureChanged?.Invoke();
        }

        private void ShowMarker(int index, Sprite sprite, Vector2 position, Color color, float size) {
            if (_markers.Count == index) _markers.Add(CreateSprite("Позначка ходу", 3));
            var renderer = _markers[index];
            renderer.color = color;
            SetSprite(renderer, sprite, position, 0, size);
        }

        // Малює контур клітинки або точку для фігурки на маленькій текстурі.
        private static Sprite CreateMarkerSprite(bool circle) {
            const int size = 32;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) {
                for (int x = 0; x < size; x++) {
                    if (circle) {
                        var offset = new Vector2(x + 0.5f, y + 0.5f) - Vector2.one * (size / 2f);
                        if (offset.sqrMagnitude <= 225f)
                            pixels[y * size + x] = offset.sqrMagnitude >= 121f ? (Color32)Color.white : _markerCenter;
                    } else {
                        bool border = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                        pixels[y * size + x] = new Color32(255, 255, 255, border ? (byte)255 : (byte)24);
                    }
                }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
