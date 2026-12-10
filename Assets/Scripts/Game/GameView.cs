using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Carcassonne {
    // Показує партію та передає дії гравця до машини станів.
    public sealed class GameView : MonoBehaviour {
        [SerializeField] private Camera _camera;
        [SerializeField] private TileData[] _tiles = Array.Empty<TileData>();
        [SerializeField] private TileData _baseStarter;
        [SerializeField] private TileData _riverSource;
        [SerializeField] private TileData _riverLake;
        [SerializeField] private MeepleData[] _figures = Array.Empty<MeepleData>();
        [SerializeField] private Sprite _scoreCard;
        [SerializeField, Range(1, 4)] private int _botCount = 1;
        [SerializeField] private bool _expansions;
        [SerializeField, Min(0f)] private float _botDelay = 0.6f;

        private static readonly Color Background = new(0.053f, 0.104f, 0.084f);
        private static readonly Color Table = new(0.095f, 0.185f, 0.143f);
        private static readonly Color Panel = new(0.110f, 0.191f, 0.153f);
        private static readonly Color Surface = new(0.155f, 0.254f, 0.200f);
        private static readonly Color Outline = new(0.255f, 0.354f, 0.280f);
        private static readonly Color White = new(0.973f, 0.950f, 0.873f);
        private static readonly Color Muted = new(0.728f, 0.789f, 0.703f);
        private static readonly Color Gold = new(0.948f, 0.787f, 0.452f);
        private static readonly Color Green = new(0.646f, 0.897f, 0.610f);
        private static readonly Color Black = new(0.071f, 0.117f, 0.095f);

        private static readonly PlayerColor[] PlayerChoices = {
            PlayerColor.Black, PlayerColor.Red, PlayerColor.Green, PlayerColor.Blue, PlayerColor.Yellow
        };

        // Центри фігурок на зображенні планшета, у координатах ескізу 650 × 449.
        private static readonly Vector2Int[] ScorePositions = {
            new(580, 389), new(482, 386), new(420, 382), new(354, 383), new(298, 385),
            new(239, 390), new(181, 391), new(115, 395), new(65, 374), new(37, 324),
            new(35, 246), new(29, 183), new(31, 132), new(38, 96), new(77, 61),
            new(139, 40), new(193, 32), new(235, 35), new(296, 34), new(345, 37),
            new(403, 31), new(449, 29), new(498, 28), new(541, 27), new(585, 30),
            new(619, 76), new(609, 116), new(590, 147), new(530, 134), new(470, 136),
            new(424, 137), new(367, 134), new(317, 137), new(269, 137), new(229, 139),
            new(194, 136), new(147, 169), new(125, 201), new(130, 247), new(179, 241),
            new(239, 249), new(282, 243), new(333, 233), new(378, 234), new(426, 236),
            new(474, 229), new(519, 230), new(560, 227), new(612, 244), new(607, 283)
        };

        private readonly List<SpriteRenderer> _tileViews = new();
        private readonly List<SpriteRenderer> _figureViews = new();
        private GameStateMachine _game;
        private SpriteRenderer _ghost;
        private GUIStyle _textStyle;
        private Rect _boardArea;
        private float _scale;
        private float _width;
        private float _height;
        private float _advanceAt;
        private Vector2 _pointer;
        private bool _paint;
        private bool _click;
        private bool _fit = true;
        private bool _showTrack;
        private bool _showRules;
        private int _firstPlayerId;
        private PlayerColor _humanColor = PlayerColor.Black;
        private MeepleType _selectedFigure = MeepleType.Normal;

        private void Awake() {
            _camera.backgroundColor = Table;
            _ghost = CreateSprite("Прев’ю плитки", 1);
            _ghost.color = new Color(1f, 1f, 1f, 0.72f);
            _ghost.enabled = false;
        }

        // Інтерфейс та поле використовують одні координати миші й масштаб екрана.
        private void MeasureScreen() {
            _scale = Mathf.Min(Screen.width / 1120f, Screen.height / 740f);
            _width = Screen.width / _scale;
            _height = Screen.height / _scale;
            _boardArea = new Rect(18, 75, _width - 372, _height - 120);
            var mouse = Mouse.current;
            _pointer = mouse == null ? new Vector2(-1, -1) : ToGui(mouse.position.ReadValue());
        }

        private void Update() {
            MeasureScreen();
            _click = Mouse.current?.leftButton.wasPressedThisFrame == true;
            _paint = false;
            Layout();

            if (_game == null || _showTrack || _game.ResultsReady) {
                _ghost.enabled = false;
                return;
            }

            var viewport = new Rect(_boardArea.x / _width, 1f - _boardArea.yMax / _height,
                _boardArea.width / _width, _boardArea.height / _height);
            if (_camera.rect != viewport) {
                _camera.rect = viewport;
                _camera.aspect = _boardArea.width / _boardArea.height;
                if (_fit) FitBoard();
            }

            MoveCamera();
            AdvanceGame();
            HandleBoardInput();
        }

        private void OnGUI() {
            if (Event.current.type != EventType.Repaint) return;

            MeasureScreen();
            _paint = true;
            _textStyle ??= new GUIStyle(GUI.skin.label) { padding = new RectOffset(), margin = new RectOffset() };
            var previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(_scale, _scale, 1f));
            Layout();
            GUI.matrix = previousMatrix;
            _paint = false;
        }

        // Відкриває налаштовану партію або повертає користувача до вибору режиму.
        private void StartGame() {
            OpenSetup();
            _game = new GameStateMachine(_tiles, _baseStarter, _riverSource, _riverLake,
                _expansions, _botCount, _humanColor, _firstPlayerId);
            _game.Advance();
            RefreshBoard();
            _advanceAt = Time.unscaledTime;
        }

        private void OpenSetup() {
            _game = null;
            _showTrack = false;
            _showRules = false;
            _fit = true;
            _ghost.enabled = false;
            foreach (var view in _tileViews) view.enabled = false;
            foreach (var view in _figureViews) view.enabled = false;
        }

        // Автоматичні стани змінюються в Update. Бот робить видимі дії з паузою.
        private void AdvanceGame() {
            if (Time.unscaledTime < _advanceAt) return;
            if (!_game.IsBotTurn && (_game.State == TurnState.PlaceTile || _game.State == TurnState.PlaceMeeple)) return;

            _game.Advance();
            AfterAction();
        }

        private void AfterAction() {
            RefreshBoard();
            _selectedFigure = HasOption(MeepleType.Normal) ? MeepleType.Normal : MeepleType.Abbot;
            _advanceAt = Time.unscaledTime;
            if (_game.IsBotTurn && (_game.State == TurnState.PlaceTile || _game.State == TurnState.PlaceMeeple || _game.State == TurnState.ScoreCompleted)) {
                _advanceAt += _botDelay;
            }
        }

        private SpriteRenderer CreateSprite(string objectName, int sortingOrder) {
            var spriteObject = new GameObject(objectName);
            spriteObject.transform.SetParent(transform, false);
            var renderer = spriteObject.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;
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

        private Sprite FigureSprite(PlayerColor color, MeepleType type = MeepleType.Normal) {
            foreach (var figure in _figures) {
                if (figure != null && figure.Color == color && figure.Type == type) return figure.Sprite;
            }
            return null;
        }

        // Синхронізує викладені плитки й повернені після підрахунку фігурки.
        private void RefreshBoard() {
            int tileCount = _game.PlacedTiles.Count;
            int figureCount = 0;
            for (int i = 0; i < tileCount; i++) {
                var tile = _game.PlacedTiles[i];
                if (_tileViews.Count == i) _tileViews.Add(CreateSprite("Плитка", 0));
                SetSprite(_tileViews[i], tile.Data.Sprite, tile.Position, tile.RotationDegrees, 1f);

                for (int segment = 0; segment < tile.Data.Segments.Count; segment++) {
                    if (!_game.TryGetMeeple(tile.Position, segment, out var meeple)) continue;

                    if (_figureViews.Count == figureCount) _figureViews.Add(CreateSprite("Фігурка", 2));
                    bool farmer = tile.Data.Segments[segment].Type == FeatureType.Field;
                    var sprite = FigureSprite(_game.PlayerColors[meeple.PlayerId], meeple.Type);
                    var position = (Vector2)tile.Position + tile.GetMeeplePosition(segment);
                    SetSprite(_figureViews[figureCount++], sprite, position, farmer ? 90f : 0f, 0.30f);
                }
            }
            for (int i = tileCount; i < _tileViews.Count; i++) _tileViews[i].enabled = false;
            for (int i = figureCount; i < _figureViews.Count; i++) _figureViews[i].enabled = false;
            if (_fit) FitBoard();
        }

        private Vector2 ToGui(Vector2 screen) => new(screen.x / _scale, (Screen.height - screen.y) / _scale);
        private Vector2 ToGuiWorld(Vector2 world) => ToGui(_camera.WorldToScreenPoint(world));

        // Обрамляє всі плитки та залишає місце для наступних ходів.
        private void FitBoard() {
            if (_game.PlacedTiles.Count == 0) return;

            Vector2 min = _game.PlacedTiles[0].Position;
            Vector2 max = min;
            foreach (var tile in _game.PlacedTiles) {
                min = Vector2.Min(min, tile.Position);
                max = Vector2.Max(max, tile.Position);
            }
            var margin = Vector2.one * 1.7f;
            var size = (max - min) / 2f + margin;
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
            if (mouse == null || !_boardArea.Contains(_pointer)) return;
            var delta = mouse.delta.ReadValue();
            if ((mouse.rightButton.isPressed || mouse.middleButton.isPressed) && delta != Vector2.zero) {
                _fit = false;
                _camera.transform.position -= (Vector3)(delta * (2f * _camera.orthographicSize / _camera.pixelHeight));
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Approximately(scroll, 0f)) return;

            _fit = false;
            var before = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
            float factor = scroll > 0 ? 0.88f : 1f / 0.88f;
            _camera.orthographicSize = Mathf.Clamp(_camera.orthographicSize * factor, 1.2f, 80f);
            _camera.transform.position += before - _camera.ScreenToWorldPoint(mouse.position.ReadValue());
        }

        private bool HumanPlacingTile => !_game.IsBotTurn && _game.State == TurnState.PlaceTile;
        private bool HumanPlacingFigure => !_game.IsBotTurn && _game.State == TurnState.PlaceMeeple;

        private bool HasOption(MeepleType type) {
            if (_game.State != TurnState.PlaceMeeple) return false;

            foreach (var (_, optionType) in _game.MeepleOptions) {
                if (optionType == type) return true;
            }
            return false;
        }

        // Клік на полі приймається лише для показаної клітинки або точки фігурки.
        private void HandleBoardInput() {
            _ghost.enabled = false;
            if (HumanPlacingTile) {
                var keyboard = Keyboard.current;
                if (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame) _game.Rotate(-1);
                if (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame) _game.Rotate(1);

                if (!_boardArea.Contains(_pointer) || Mouse.current == null || _game.DrawnTile == null) return;

                var hoveredPosition = Vector2Int.RoundToInt(_camera.ScreenToWorldPoint(Mouse.current.position.ReadValue()));
                foreach (var (position, rotation) in _game.ValidPlacements) {
                    if (position != hoveredPosition || rotation != _game.Rotation) continue;

                    SetSprite(_ghost, _game.DrawnTile.Sprite, position, rotation * 90f, 1f);
                    if (_click && _game.TryPlaceTile(position)) {
                        _ghost.enabled = false;
                        AfterAction();
                    }
                    return;
                }
            }
            if (!HumanPlacingFigure || !_click || !_boardArea.Contains(_pointer)) return;

            int segment = HoveredSegment();
            if (segment >= 0 && _game.TryPlaceMeeple(segment, _selectedFigure)) AfterAction();
        }

        private int HoveredSegment() {
            var tile = _game.TurnTile;
            if (tile == null || !_boardArea.Contains(_pointer)) return -1;

            float nearest = 13f * 13f;
            int candidate = -1;
            foreach (var (segment, type) in _game.MeepleOptions) {
                if (type != _selectedFigure) continue;

                var center = ToGuiWorld((Vector2)tile.Position + tile.GetMeeplePosition(segment));
                float distance = (_pointer - center).sqrMagnitude;
                if (distance > nearest) continue;

                nearest = distance;
                candidate = segment;
            }
            return candidate;
        }

        // Усі кнопки мають спільну геометрію для малювання й обробки вводу.
        private void Layout() {
            if (_game == null) {
                if (_showRules) {
                    if (_paint) DrawSetup();
                    DrawRules();
                    return;
                }
                DrawSetup();
                return;
            }

            if (_showTrack) {
                if (_paint) DrawGame();
                DrawScoreTrack();
                return;
            }
            if (_game.ResultsReady) {
                if (_paint) DrawGame();
                DrawResults();
                return;
            }
            DrawGame();
        }

        private void DrawSetup() {
            Fill(new Rect(0, 0, _width, _height), Background);
            var card = new Rect((_width - 790) / 2f, (_height - 500) / 2f, 790, 500);
            Fill(card, Panel);
            Border(card, Outline);
            var cover = new Rect(card.x + 14, card.y + 14, 300, 472);
            Fill(cover, Table);
            Label(new Rect(cover.x + 24, cover.y + 26, 252, 47), "Каркасон", 40, White, true, TextAnchor.MiddleCenter);
            Label(new Rect(cover.x + 24, cover.y + 80, 252, 24), "Настільна гра для 2–5 учасників", 15, Muted, false, TextAnchor.MiddleCenter);
            Art(_riverSource.Sprite, new Rect(cover.x + 43, cover.y + 238, 116, 116));
            Art(_riverLake.Sprite, new Rect(cover.x + 143, cover.y + 238, 116, 116));
            Art(_baseStarter.Sprite, new Rect(cover.x + 76, cover.y + 128, 150, 150), 0, true);
            Art(FigureSprite(_humanColor), new Rect(cover.x + 119, cover.y + 314, 62, 62));
            if (Button(new Rect(cover.x + 67, cover.yMax - 70, 166, 38), "Правила")) _showRules = true;

            float x = card.x + 350;
            Label(new Rect(x, card.y + 33, 408, 36), "Нова партія", 30, White, true);
            Label(new Rect(x, card.y + 101, 406, 24), "Режим", 16, Muted, true);
            if (Button(new Rect(x, card.y + 132, 151, 42), "Базова гра", selected: !_expansions)) _expansions = false;
            if (Button(new Rect(x + 161, card.y + 132, 229, 42), "Гра з доповненнями", selected: _expansions)) _expansions = true;
            Label(new Rect(x, card.y + 198, 405, 24), "Кількість ботів", 16, Muted, true);
            for (int count = 1; count <= 4; count++) {
                if (Button(new Rect(x + (count - 1) * 54, card.y + 229, 46, 38), count.ToString(), selected: count == _botCount)) {
                    _botCount = count;
                    if (_firstPlayerId > _botCount) _firstPlayerId = 0;
                }
            }
            Label(new Rect(x + 245, card.y + 198, 145, 24), "Перший хід", 16, Muted, true);
            if (Button(new Rect(x + 245, card.y + 229, 145, 38), $"{PlayerName(_firstPlayerId)}   ›")) {
                _firstPlayerId = (_firstPlayerId + 1) % (_botCount + 1);
            }
            Label(new Rect(x, card.y + 288, 405, 24), "Ваш колір", 16, Muted, true);
            for (int i = 0; i < PlayerChoices.Length; i++) {
                var color = PlayerChoices[i];
                var option = new Rect(x + i * 79, card.y + 320, 72, 61);
                if (Button(option, string.Empty, selected: _humanColor == color)) _humanColor = color;
                Art(FigureSprite(color), new Rect(option.x + 20, option.y + 3, 32, 33));
                Label(new Rect(option.x, option.y + 38, option.width, 19), ColorName(color), 12,
                    _humanColor == color ? Black : White, false, TextAnchor.MiddleCenter);
            }
            if (Button(new Rect(x, card.y + 414, 390, 47), "Почати гру", selected: true)) StartGame();
        }

        private void DrawRules() {
            Fill(new Rect(0, 0, _width, _height), new Color(0f, 0f, 0f, 0.70f));
            var card = Modal(665, 376, "Правила гри");
            var body = new Rect(card.x + 34, card.y + 75, card.width - 68, 223);
            Label(body, "Викладайте плитки так, щоб дороги, міста, поля й річка збігалися на спільних краях. " +
                "Після викладання можна поставити одну фігурку на вільний об’єкт нової плитки.\n\n" +
                "Завершені дороги, міста й монастирі приносять очки та повертають фігурки. Селяни залишаються на полі до кінця гри.\n\n" +
                "У грі з доповненнями річка з’являється на полі до першого ходу. Абат займає монастир або сад, і його можна відкликати замість виставлення фігурки.",
                16, White, false, TextAnchor.UpperLeft, true);
            if (Button(new Rect(card.x + 34, card.yMax - 62, 154, 37), "До налаштувань")) _showRules = false;
        }

        private void DrawGame() {
            var side = new Rect(_boardArea.xMax + 16, 18, 320, _height - 36);
            Fill(new Rect(0, 0, _width, _boardArea.y), Background);
            Fill(new Rect(0, _boardArea.y, _boardArea.x, _boardArea.height), Background);
            Fill(new Rect(0, _boardArea.yMax, _width, _height - _boardArea.yMax), Background);
            Fill(new Rect(_boardArea.xMax, 0, _width - _boardArea.xMax, _height), Background);
            Border(_boardArea, Outline);
            Fill(side, Panel);
            Border(side, Outline);

            Label(new Rect(18, 19, 200, 34), "Каркасон", 30, White, true);
            Label(new Rect(173, 23, 230, 30), _game.ExpansionsEnabled ? "Гра з доповненнями" : "Базова гра", 15, Muted);
            if (Button(new Rect(_boardArea.xMax - 112, 23, 112, 33), "Усе поле")) {
                _fit = true;
                FitBoard();
            }
            if (Button(new Rect(_boardArea.xMax - 214, 23, 92, 33), "До меню")) {
                OpenSetup();
                return;
            }
            Label(new Rect(18, _boardArea.yMax + 7, _boardArea.width, 26),
                "Камера  ·  Коліщатко для масштабу  ·  ПКМ, СКМ або WASD для руху", 13, Muted);

            if (_paint) DrawBoardAnnotations();
            DrawCurrentTile(side);
            DrawActions(side);
            DrawPlayers(side);
        }

        private void DrawCurrentTile(Rect side) {
            float x = side.x + 17;
            Label(new Rect(x, side.y + 14, 285, 27), "Поточна плитка", 21, White, true);
            Label(new Rect(x, side.y + 44, 285, 23), $"У колоді  ·  {_game.RemainingTiles}", 15, Muted);
            var preview = new Rect(side.center.x - 59, side.y + 82, 118, 118);
            Fill(preview, Background);
            Border(preview, Outline);
            var shownTile = _game.DrawnTile ?? _game.TurnTile?.Data;
            int rotation = _game.DrawnTile != null ? _game.Rotation : _game.TurnTile?.Rotation ?? 0;
            if (shownTile != null) Art(shownTile.Sprite, new Rect(preview.x + 5, preview.y + 5, 108, 108), rotation * 90);

            if (Button(new Rect(preview.x - 59, preview.center.y - 22, 44, 44), "↶", HumanPlacingTile, fontSize: 25)) _game.Rotate(-1);
            if (Button(new Rect(preview.xMax + 15, preview.center.y - 22, 44, 44), "↷", HumanPlacingTile, fontSize: 25)) _game.Rotate(1);
            if (HumanPlacingTile) {
                Label(new Rect(x, side.y + 207, 285, 22), "Обертання  ·  ← / →", 13, Muted, false, TextAnchor.MiddleCenter);
            }
        }

        private void DrawActions(Rect side) {
            float x = side.x + 17;
            Fill(new Rect(x, side.y + 239, 286, 1), Outline);
            string title = _game.ResultsReady ? "Партію завершено" : _game.IsBotTurn ? $"Хід бота {_game.CurrentPlayerId}" : "Ваш хід";
            Label(new Rect(x, side.y + 252, 285, 29), title, 21, Gold, true);
            Label(new Rect(x, side.y + 286, 286, 47), ActionText(), 15, White, false, TextAnchor.UpperLeft, true);
            if (!HumanPlacingFigure) return;

            if (Button(new Rect(x, side.y + 336, 138, 34), "Міпл", HasOption(MeepleType.Normal), _selectedFigure == MeepleType.Normal)) {
                _selectedFigure = MeepleType.Normal;
            }
            if (_game.ExpansionsEnabled && Button(new Rect(x + 148, side.y + 336, 138, 34), "Абат", HasOption(MeepleType.Abbot),
                _selectedFigure == MeepleType.Abbot)) {
                _selectedFigure = MeepleType.Abbot;
            }
            if (Button(new Rect(x, side.y + 379, _game.CanRecallAbbot ? 106 : 286, 34), "Пропустити")) {
                if (_game.SkipMeeple()) AfterAction();
                return;
            }
            if (_game.CanRecallAbbot && Button(new Rect(x + 116, side.y + 379, 170, 34), "Відкликати абата")) {
                if (_game.TryRecallAbbot()) AfterAction();
            }
        }

        private string ActionText() {
            if (_game.ResultsReady) return "Підсумкові очки зараховано.";
            if (_game.IsBotTurn) {
                return _game.State switch {
                    TurnState.PlaceTile => "Обирає місце для плитки.",
                    TurnState.PlaceMeeple => "Обирає місце для фігурки.",
                    TurnState.ScoreCompleted => "Хід виконано. Підраховуємо очки.",
                    _ => "Підготовка наступного ходу."
                };
            }
            if (HumanPlacingTile) {
                foreach (var (_, rotation) in _game.ValidPlacements) {
                    if (rotation == _game.Rotation) return "Оберіть підсвічену клітинку на полі.";
                }
                return "Для цього повороту місця немає. Поверніть плитку.";
            }
            if (HumanPlacingFigure) {
                var segment = HoveredSegment();
                if (segment >= 0) return $"Обраний об’єкт  ·  {FeatureName(_game.TurnTile.Data.Segments[segment].Type)}";
                if (_game.MeepleOptions.Count == 0) return "На цю плитку зараз не можна поставити фігурку.";
                return "Оберіть точку на новій плитці або пропустіть дію.";
            }
            return "Підготовка наступного ходу.";
        }

        private void DrawPlayers(Rect side) {
            float x = side.x + 17;
            Fill(new Rect(x, side.y + 429, 286, 1), Outline);
            Label(new Rect(x, side.y + 442, 160, 30), "Гравці", 21, White, true);
            if (Button(new Rect(x + 172, side.y + 442, 114, 29), "Планшет", fontSize: 14)) _showTrack = true;
            for (int i = 0; i < _game.PlayerColors.Count; i++) {
                var row = new Rect(x, side.y + 483 + i * 38, 286, 33);
                bool current = !_game.ResultsReady && _game.CurrentPlayerId == i;
                Fill(row, current ? Surface : Background);
                if (current) Fill(new Rect(row.x, row.y, 3, row.height), Gold);
                Art(FigureSprite(_game.PlayerColors[i]), new Rect(row.x + 11, row.y + 4, 24, 24));
                Label(new Rect(row.x + 43, row.y, 51, 33), PlayerName(i), 15, White, true);
                string reserves = $"Міпли {_game.GetAvailableMeeples(i, MeepleType.Normal)}";
                if (_game.ExpansionsEnabled) reserves += $"  ·  Абат {_game.GetAvailableMeeples(i, MeepleType.Abbot)}";
                Label(new Rect(row.x + 100, row.y, 132, 33), reserves, 12, Muted);
                Label(new Rect(row.x + 232, row.y, 44, 33), _game.GetScore(i).ToString(), 18, Gold, true, TextAnchor.MiddleRight);
            }
        }

        private void DrawBoardAnnotations() {
            GUI.BeginGroup(_boardArea);
            var offset = _boardArea.position;
            var turnTile = _game.TurnTile;
            if (turnTile != null) Border(CellRect(turnTile.Position, offset), Gold, 2);

            if (HumanPlacingTile) {
                foreach (var (position, rotation) in _game.ValidPlacements) {
                    if (rotation != _game.Rotation) continue;

                    var cell = CellRect(position, offset);
                    bool hovered = _boardArea.Contains(_pointer) && cell.Contains(_pointer - offset);
                    if (!hovered) Fill(cell, new Color(Green.r, Green.g, Green.b, 0.13f));
                    Border(cell, hovered ? White : Green, hovered ? 3 : 2);
                }
            }
            if (HumanPlacingFigure && turnTile != null) {
                int hovered = HoveredSegment();
                foreach (var (segment, type) in _game.MeepleOptions) {
                    if (type != _selectedFigure) continue;

                    var center = ToGuiWorld((Vector2)turnTile.Position + turnTile.GetMeeplePosition(segment)) - offset;
                    var marker = new Rect(center.x - 9, center.y - 9, 18, 18);
                    Fill(marker, segment == hovered ? Gold : Black);
                    Border(marker, Gold, 2);
                    var feature = FeatureName(turnTile.Data.Segments[segment].Type);
                    Label(marker, feature.Substring(0, 1), 11, segment == hovered ? Black : White, true, TextAnchor.MiddleCenter);
                }
            }
            GUI.EndGroup();
        }

        private Rect CellRect(Vector2 position, Vector2 offset) {
            var topLeft = ToGuiWorld(position + new Vector2(-0.5f, 0.5f)) - offset;
            var bottomRight = ToGuiWorld(position + new Vector2(0.5f, -0.5f)) - offset;
            return Rect.MinMaxRect(topLeft.x + 1, topLeft.y + 1, bottomRight.x - 1, bottomRight.y - 1);
        }

        private void DrawScoreTrack() {
            Fill(new Rect(0, 0, _width, _height), new Color(0f, 0f, 0f, 0.70f));
            var card = Modal(790, 650, "Планшет підрахунку очок");
            var board = new Rect(card.x + 56, card.y + 62, 678, 468);
            Art(_scoreCard, board);
            for (int i = 0; i < _game.PlayerColors.Count; i++) {
                int score = _game.GetScore(i);
                int slot = score % ScorePositions.Length;
                var center = ScorePositions[slot];
                int overlap = 0;
                for (int other = 0; other < i; other++) {
                    if (_game.GetScore(other) % ScorePositions.Length == slot) overlap++;
                }
                var token = new Rect(board.x + board.width * center.x / 650f - 20 + overlap * 9,
                    board.y + board.height * center.y / 449f - 15, 31, 31);
                var sprite = FigureSprite(_game.PlayerColors[i]);
                Art(sprite, token);

                var entry = new Rect(card.x + 29 + i * 146, card.y + 550, 136, 32);
                Art(sprite, new Rect(entry.x, entry.y + 3, 25, 25));
                int laps = score / ScorePositions.Length * ScorePositions.Length;
                string lapLabel = laps > 0 ? $"  ·  +{laps}" : string.Empty;
                Label(new Rect(entry.x + 29, entry.y, 107, entry.height), $"{PlayerName(i)}  {score}{lapLabel}", 14, White);
            }
            if (Button(new Rect(card.x + 29, card.yMax - 55, 136, 35), "Закрити")) _showTrack = false;
        }

        private void DrawResults() {
            Fill(new Rect(0, 0, _width, _height), new Color(0f, 0f, 0f, 0.70f));
            var card = Modal(730, 458, "Підсумки партії");
            int highest = int.MinValue;
            for (int i = 0; i < _game.PlayerColors.Count; i++) highest = Mathf.Max(highest, _game.GetScore(i));
            var winners = new List<string>();
            for (int i = 0; i < _game.PlayerColors.Count; i++) {
                if (_game.GetScore(i) == highest) winners.Add(PlayerName(i));
            }
            var winnerLabel = winners.Count == 1 ? $"Переможець  ·  {winners[0]}" : $"Спільна перемога  ·  {string.Join(", ", winners)}";
            Label(new Rect(card.x + 30, card.y + 70, 670, 32), winnerLabel, 22, Gold, true);

            var header = new Rect(card.x + 30, card.y + 121, 670, 30);
            Label(header, "Гравець", 15, Muted, true);
            Label(new Rect(header.x + 250, header.y, 100, 30), "За гру", 15, Muted, true, TextAnchor.MiddleRight);
            Label(new Rect(header.x + 370, header.y, 150, 30), "Наприкінці гри", 15, Muted, true, TextAnchor.MiddleRight);
            Label(new Rect(header.x + 543, header.y, 112, 30), "Разом", 15, Muted, true, TextAnchor.MiddleRight);
            for (int i = 0; i < _game.PlayerColors.Count; i++) {
                var row = new Rect(header.x, header.yMax + i * 42, header.width, 38);
                int total = _game.GetScore(i);
                int duringGame = _game.GetTurnScore(i);
                Fill(row, total == highest ? Surface : Background);
                Art(FigureSprite(_game.PlayerColors[i]), new Rect(row.x + 10, row.y + 5, 28, 28));
                Label(new Rect(row.x + 49, row.y, 160, row.height), PlayerName(i), 17, White, true);
                Label(new Rect(row.x + 250, row.y, 100, 38), duringGame.ToString(), 17, White, false, TextAnchor.MiddleRight);
                Label(new Rect(row.x + 370, row.y, 150, 38), (total - duringGame).ToString(), 17, White, false, TextAnchor.MiddleRight);
                Label(new Rect(row.x + 543, row.y, 112, 38), total.ToString(), 19, Gold, true, TextAnchor.MiddleRight);
            }
            if (Button(new Rect(card.x + 30, card.yMax - 72, 170, 42), "До налаштувань")) OpenSetup();
            if (Button(new Rect(card.center.x - 75, card.yMax - 72, 150, 42), "Планшет")) _showTrack = true;
            if (Button(new Rect(card.xMax - 198, card.yMax - 72, 168, 42), "Нова партія", selected: true)) StartGame();
        }

        private Rect Modal(float width, float height, string title) {
            var card = new Rect((_width - width) / 2, (_height - height) / 2, width, height);
            Fill(card, Panel);
            Border(card, Outline, 2);
            Label(new Rect(card.x + 30, card.y + 19, card.width - 60, 39), title, 30, White, true);
            return card;
        }

        private bool Button(Rect rect, string text, bool enabled = true, bool selected = false, int fontSize = 16) {
            bool hovered = enabled && rect.Contains(_pointer);
            if (!_paint) {
                if (!hovered || !_click) return false;

                _click = false;
                return true;
            }

            var fill = !enabled ? Background : selected ? Gold : hovered ? Outline : Surface;
            Fill(rect, fill);
            Border(rect, enabled ? (selected ? Gold : Outline) : Surface);
            Label(rect, text, fontSize, !enabled ? Muted : selected ? Black : White, true, TextAnchor.MiddleCenter);
            return false;
        }

        private void Fill(Rect rect, Color color) {
            if (_paint) GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, 0);
        }

        private void Border(Rect rect, Color color, float width = 1) {
            if (!_paint) return;

            Fill(new Rect(rect.x, rect.y, rect.width, width), color);
            Fill(new Rect(rect.x, rect.yMax - width, rect.width, width), color);
            Fill(new Rect(rect.x, rect.y + width, width, rect.height - width * 2), color);
            Fill(new Rect(rect.xMax - width, rect.y + width, width, rect.height - width * 2), color);
        }

        private void Label(Rect rect, string text, int size, Color color, bool bold = false,
            TextAnchor alignment = TextAnchor.MiddleLeft, bool wrap = false) {
            if (!_paint) return;

            _textStyle.fontSize = size;
            _textStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            _textStyle.alignment = alignment;
            _textStyle.wordWrap = wrap;
            _textStyle.normal.textColor = color;
            GUI.Label(rect, text, _textStyle);
        }

        private void Art(Sprite sprite, Rect rect, float clockwise = 0, bool frame = false) {
            if (!_paint || sprite == null) return;

            if (frame) {
                var shadow = new Rect(rect.x - 3, rect.y - 3, rect.width + 6, rect.height + 6);
                Fill(shadow, Gold);
            }
            var originalMatrix = GUI.matrix;
            if (clockwise != 0) {
                // Повертаємо іконку навколо центра в координатах меню, а потім застосовуємо масштаб екрана.
                Vector3 center = rect.center;
                var rotation = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, clockwise));
                GUI.matrix = originalMatrix * Matrix4x4.Translate(center) * rotation * Matrix4x4.Translate(-center);
            }
            var pixels = sprite.textureRect;
            var uv = new Rect(pixels.x / sprite.texture.width, pixels.y / sprite.texture.height,
                pixels.width / sprite.texture.width, pixels.height / sprite.texture.height);
            GUI.DrawTextureWithTexCoords(rect, sprite.texture, uv);
            GUI.matrix = originalMatrix;
        }

        private static string PlayerName(int id) => id == 0 ? "Ви" : $"Бот {id}";

        private static string ColorName(PlayerColor color) => color switch {
            PlayerColor.Black => "Чорний",
            PlayerColor.Red => "Червоний",
            PlayerColor.Green => "Зелений",
            PlayerColor.Blue => "Синій",
            PlayerColor.Yellow => "Жовтий",
            _ => string.Empty
        };

        private static string FeatureName(FeatureType type) => type switch {
            FeatureType.Path => "Дорога",
            FeatureType.City => "Місто",
            FeatureType.Field => "Поле",
            FeatureType.Cloister => "Монастир",
            FeatureType.Garden => "Сад",
            _ => "Річка"
        };
    }
}
