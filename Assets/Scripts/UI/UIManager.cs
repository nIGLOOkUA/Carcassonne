using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Carcassonne {
    // Перемикає панелі Canvas і передає дії з кнопок до GameView.
    public sealed class UIManager : MonoBehaviour {
        [SerializeField] private GameView _gameView;
        [SerializeField] private GameObject _menu;
        [SerializeField] private GameObject _hud;
        [SerializeField] private GameObject _rules;
        [SerializeField] private GameObject _track;
        [SerializeField] private GameObject _results;
        [SerializeField] private TilePreviewUI _tilePreview;
        [SerializeField] private ScoreboardUI _scoreboard;
        [SerializeField] private Button[] _modes;
        [SerializeField] private Button[] _bots;
        [SerializeField] private Button[] _colors;
        [SerializeField] private Button _start;
        [SerializeField] private Button _restart;
        [SerializeField] private Button _fitBoard;
        [SerializeField] private Button _openRules;
        [SerializeField] private Button _closeRules;
        [SerializeField] private ScrollRect _rulesScroll;
        [SerializeField] private Image _rulesPage;
        [SerializeField] private Sprite[] _rulesPages;
        [SerializeField] private Button _previousRule;
        [SerializeField] private Button _nextRule;
        [SerializeField] private Text _rulesPageNumber;
        [SerializeField] private Button _openTrack;
        [SerializeField] private Button _openResultsTrack;
        [SerializeField] private Button _closeTrack;
        [SerializeField] private Button _backToMenu;
        [SerializeField] private Button _resultsMenu;
        [SerializeField] private Text _mode;
        [SerializeField] private Text _activePlayer;
        [SerializeField] private Text _instruction;
        [SerializeField] private Image _activeMeeple;
        [SerializeField] private Toggle _legalMoves;
        [SerializeField] private Button _confirmTile;
        [SerializeField] private GameObject _figureActions;
        [SerializeField] private Button _normalMeeple;
        [SerializeField] private Button _abbot;
        [SerializeField] private Button _skipMeeple;
        [SerializeField] private Button _recallAbbot;

        private static readonly Color _selected = new Color32(66, 99, 148, 255);
        private static readonly Color _unselected = new Color32(38, 71, 119, 255);
        private int _botCount = 1;
        private int _rulesPageIndex;
        private PlayerColor _humanColor = PlayerColor.Black;
        private bool _expansions;
        private CanvasGroup _menuGroup;
        private CanvasGroup _hudGroup;
        private CanvasGroup _resultsGroup;

        private void Awake() {
            _menuGroup = GroupFor(_menu);
            _hudGroup = GroupFor(_hud);
            _resultsGroup = GroupFor(_results);
            BindChoices(_modes, index => _expansions = index == 1);
            BindChoices(_bots, index => _botCount = index + 1);
            BindChoices(_colors, index => _humanColor = (PlayerColor)index);

            _start.onClick.AddListener(StartGame);
            _restart.onClick.AddListener(StartGame);
            _backToMenu.onClick.AddListener(OpenMenu);
            _resultsMenu.onClick.AddListener(OpenMenu);
            _fitBoard.onClick.AddListener(_gameView.FrameBoard);
            _confirmTile.onClick.AddListener(_gameView.ConfirmTile);
            _openRules.onClick.AddListener(() => SetRulesVisible(true));
            _closeRules.onClick.AddListener(() => SetRulesVisible(false));
            _previousRule.onClick.AddListener(() => ShowRulesPage(_rulesPageIndex - 1));
            _nextRule.onClick.AddListener(() => ShowRulesPage(_rulesPageIndex + 1));
            _openTrack.onClick.AddListener(() => SetTrackVisible(true));
            _openResultsTrack.onClick.AddListener(() => SetTrackVisible(true));
            _closeTrack.onClick.AddListener(() => SetTrackVisible(false));
            _skipMeeple.onClick.AddListener(_gameView.SkipMeeple);
            _recallAbbot.onClick.AddListener(_gameView.RecallAbbot);
            _normalMeeple.onClick.AddListener(() => _gameView.SelectFigure(MeepleType.Normal));
            _abbot.onClick.AddListener(() => _gameView.SelectFigure(MeepleType.Abbot));
            _legalMoves.onValueChanged.AddListener(_gameView.SetShowLegalMoves);
            _tilePreview.Bind(_gameView);
        }

        private void OnEnable() {
            _gameView.Changed += Refresh;
            _gameView.HoveredFeatureChanged += RefreshInstruction;
        }

        private void OnDisable() {
            _gameView.Changed -= Refresh;
            _gameView.HoveredFeatureChanged -= RefreshInstruction;
        }

        private void Start() {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Screen.SetResolution(1920, 1080, FullScreenMode.FullScreenWindow);
#endif
            Refresh();
        }

        private void BindChoices(Button[] choices, Action<int> select) {
            for (int index = 0; index < choices.Length; index++) {
                int choice = index;
                choices[choice].onClick.AddListener(() => {
                    select(choice);
                    RefreshMenu();
                });
            }
        }

        // Передає налаштування партії та закриває попередні діалоги.
        private void StartGame() {
            _track.SetActive(false);
            _rules.SetActive(false);
            _gameView.StartGame(_expansions, _botCount, _humanColor);
            Focus(_fitBoard);
        }

        private void OpenMenu() {
            _track.SetActive(false);
            _rules.SetActive(false);
            _gameView.OpenSetup();
            Focus(_start);
        }

        private void SetRulesVisible(bool visible) {
            _rules.SetActive(visible);
            RefreshInteractivity();
            if (visible) ShowRulesPage(0);
            Focus(visible ? _closeRules : _openRules);
        }

        // Показує скан на ширину області перегляду та повертає прокрутку на початок сторінки.
        private void ShowRulesPage(int index) {
            _rulesPageIndex = Mathf.Clamp(index, 0, _rulesPages.Length - 1);
            var page = _rulesPages[_rulesPageIndex];
            _rulesPage.sprite = page;
            _rulesPageNumber.text = $"{_rulesPageIndex + 1} / {_rulesPages.Length}";
            _previousRule.interactable = _rulesPageIndex > 0;
            _nextRule.interactable = _rulesPageIndex < _rulesPages.Length - 1;

            Canvas.ForceUpdateCanvases();
            float height = _rulesScroll.viewport.rect.width * page.rect.height / page.rect.width;
            _rulesPage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            _rulesScroll.StopMovement();
            Canvas.ForceUpdateCanvases();
            _rulesScroll.verticalNormalizedPosition = 1f;
        }

        private void SetTrackVisible(bool visible) {
            _track.SetActive(visible);
            _gameView.SetInputBlocked(visible);
            if (visible) _scoreboard.RenderTrack(_gameView);
            RefreshInteractivity();
            Focus(visible ? _closeTrack : _results.activeSelf ? _openResultsTrack : _openTrack);
        }

        // При відкритому діалозі клавіатура керує лише його кнопками.
        private void RefreshInteractivity() {
            _menuGroup.interactable = !_rules.activeSelf;
            _hudGroup.interactable = !_track.activeSelf && !_results.activeSelf;
            _resultsGroup.interactable = !_track.activeSelf;
        }

        private static CanvasGroup GroupFor(GameObject layer) =>
            layer.TryGetComponent(out CanvasGroup group) ? group : layer.AddComponent<CanvasGroup>();

        private static void Focus(Selectable control) {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(control.gameObject);
        }

        private void RefreshMenu() {
            MarkChoice(_modes, _expansions ? 1 : 0);
            MarkChoice(_bots, _botCount - 1);
            MarkChoice(_colors, (int)_humanColor);
        }

        private static void MarkChoice(Button[] choices, int selected) {
            for (int i = 0; i < choices.Length; i++)
                choices[i].image.color = i == selected ? _selected : _unselected;
        }

        // Панелі оновлюються після зміни ходу, рахунку чи вибраної дії.
        private void Refresh() {
            var game = _gameView.Game;
            bool resultsWereVisible = _results.activeSelf;
            _menu.SetActive(game == null);
            _hud.SetActive(game != null);
            _results.SetActive(game?.ResultsReady == true);
            RefreshInteractivity();
            if (game == null) {
                RefreshMenu();
                return;
            }

            _mode.text = game.ExpansionsEnabled ? "Гра з доповненнями" : "Базова гра";
            _activePlayer.text = game.ResultsReady ? "Партію завершено" :
                game.IsBotTurn ? $"Хід бота {game.CurrentPlayerId}" : "Ваш хід";
            _activeMeeple.sprite = _gameView.FigureSprite(game.PlayerColors[game.CurrentPlayerId]);
            _activeMeeple.enabled = !game.ResultsReady;
            RefreshInstruction();
            _legalMoves.SetIsOnWithoutNotify(_gameView.ShowLegalMoves);
            _confirmTile.gameObject.SetActive(_gameView.HumanPlacingTile);
            _confirmTile.interactable = _gameView.CanConfirmTile;
            _figureActions.SetActive(_gameView.HumanPlacingFigure);
            _normalMeeple.interactable = _gameView.HasOption(MeepleType.Normal);
            _abbot.gameObject.SetActive(game.ExpansionsEnabled);
            _abbot.interactable = _gameView.HasOption(MeepleType.Abbot);
            _recallAbbot.gameObject.SetActive(_gameView.HumanPlacingFigure && game.CanRecallAbbot);
            _normalMeeple.image.color = _gameView.SelectedFigure == MeepleType.Normal ? _selected : _unselected;
            _abbot.image.color = _gameView.SelectedFigure == MeepleType.Abbot ? _selected : _unselected;

            _tilePreview.Render(game, _gameView.HumanPlacingTile);
            _scoreboard.Render(_gameView);
            if (game.ResultsReady) {
                _scoreboard.RenderResults(_gameView);
                if (!resultsWereVisible) Focus(_restart);
            }
        }

        private void RefreshInstruction() {
            if (_gameView.Game is { } game) _instruction.text = GetInstruction(game);
        }

        private string GetInstruction(GameStateMachine game) {
            if (game.ResultsReady) return string.Empty;
            if (game.IsBotTurn) {
                return game.State switch {
                    TurnState.PlaceTile => "Бот обирає місце для плитки.",
                    TurnState.PlaceMeeple => "Бот обирає місце для фігурки.",
                    TurnState.ScoreCompleted => "Підрахунок очок за хід.",
                    _ => "Підготовка наступного ходу."
                };
            }
            if (_gameView.HumanPlacingTile) {
                if (_gameView.CanConfirmTile) return "Підтвердьте плитку або оберіть іншу клітинку.";
                foreach (var (_, rotation) in game.ValidPlacements) {
                    if (rotation == game.Rotation) return "Оберіть клітинку на полі.";
                }
                return "Для цього повороту місця немає. Поверніть плитку.";
            }
            if (_gameView.HumanPlacingFigure) {
                if (_gameView.HoveredFeature is { } feature) return $"Обраний об’єкт  ·  {FeatureName(feature)}";
                return game.MeepleOptions.Count > 0
                    ? "Оберіть позначку на плитці або пропустіть дію."
                    : "Вільних місць для фігурки немає.";
            }
            return "Підготовка наступного ходу.";
        }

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
