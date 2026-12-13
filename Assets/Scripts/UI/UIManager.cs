using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Carcassonne {
    // Перемикає панелі Canvas і передає дії з кнопок до GameManager.
    public class UIManager : MonoBehaviour {
        [SerializeField] private GameManager _gameManager;
        [SerializeField] private GameObject _menu;
        [SerializeField] private GameObject _hud;
        [SerializeField] private GameObject _rules;
        [SerializeField] private GameObject _track;
        [SerializeField] private GameObject _results;
        [SerializeField] private GameObject _exitConfirmation;
        [SerializeField] private TilePreviewUI _tilePreview;
        [SerializeField] private ScoreboardUI _scoreboard;
        [SerializeField] private Button[] _modes;
        [SerializeField] private Button[] _bots;
        [SerializeField] private Button[] _colors;
        [SerializeField] private Button _start;
        [SerializeField] private Button _fitBoard;
        [SerializeField] private Button _openRules;
        [SerializeField] private Button _closeRules;
        [SerializeField] private ScrollRect _rulesScroll;
        [SerializeField] private Image _rulesPage;
        [SerializeField] private Sprite[] _rulesPages;
        [SerializeField] private Button _previousRule;
        [SerializeField] private Button _nextRule;
        [SerializeField] private TMP_Text _rulesPageNumber;
        [SerializeField] private Button _openTrack;
        [SerializeField] private Button _openResultsTrack;
        [SerializeField] private Button _closeTrack;
        [SerializeField] private Button _backToMenu;
        [SerializeField] private Button _resultsMenu;
        [SerializeField] private Button _confirmExit;
        [SerializeField] private Button _cancelExit;
        [SerializeField] private TMP_Text _mode;
        [SerializeField] private TMP_Text _activePlayer;
        [SerializeField] private Image _activeMeeple;
        [SerializeField] private Toggle _legalMoves;
        [SerializeField] private Button _confirmTile;
        [SerializeField] private GameObject _figureActions;
        [SerializeField] private Button _normalMeeple;
        [SerializeField] private Button _abbot;
        [SerializeField] private Button _skipMeeple;
        [SerializeField] private Button _recallAbbot;

        private static Color _selected = new Color32(224, 161, 38, 255);
        private static Color _unselected = new Color32(179, 151, 117, 255);
        private static Color _choiceInk = new Color32(36, 22, 11, 255);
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
            // Порядок кнопок відповідає масивам у сцені.
            _modes[0].onClick.AddListener(() => SelectMode(false));
            _modes[1].onClick.AddListener(() => SelectMode(true));
            _bots[0].onClick.AddListener(() => SelectBotCount(1));
            _bots[1].onClick.AddListener(() => SelectBotCount(2));
            _bots[2].onClick.AddListener(() => SelectBotCount(3));
            _bots[3].onClick.AddListener(() => SelectBotCount(4));
            _colors[0].onClick.AddListener(() => SelectColor(PlayerColor.Black));
            _colors[1].onClick.AddListener(() => SelectColor(PlayerColor.Red));
            _colors[2].onClick.AddListener(() => SelectColor(PlayerColor.Green));
            _colors[3].onClick.AddListener(() => SelectColor(PlayerColor.Blue));
            _colors[4].onClick.AddListener(() => SelectColor(PlayerColor.Yellow));

            _start.onClick.AddListener(StartGame);
            _backToMenu.onClick.AddListener(() => SetExitConfirmationVisible(true));
            _resultsMenu.onClick.AddListener(() => SetExitConfirmationVisible(true));
            _confirmExit.onClick.AddListener(OpenMenu);
            _cancelExit.onClick.AddListener(() => SetExitConfirmationVisible(false));
            _fitBoard.onClick.AddListener(_gameManager.FrameBoard);
            _confirmTile.onClick.AddListener(_gameManager.ConfirmTile);
            _openRules.onClick.AddListener(() => SetRulesVisible(true));
            _closeRules.onClick.AddListener(() => SetRulesVisible(false));
            _previousRule.onClick.AddListener(() => ShowRulesPage(_rulesPageIndex - 1));
            _nextRule.onClick.AddListener(() => ShowRulesPage(_rulesPageIndex + 1));
            _openTrack.onClick.AddListener(() => SetTrackVisible(true));
            _openResultsTrack.onClick.AddListener(() => SetTrackVisible(true));
            _closeTrack.onClick.AddListener(() => SetTrackVisible(false));
            _skipMeeple.onClick.AddListener(_gameManager.SkipMeeple);
            if (_recallAbbot != null) _recallAbbot.gameObject.SetActive(false);
            _normalMeeple.onClick.AddListener(() => _gameManager.SelectFigure(MeepleType.Normal));
            _abbot.onClick.AddListener(() => _gameManager.SelectFigure(MeepleType.Abbot));
            _legalMoves.onValueChanged.AddListener(_gameManager.SetShowLegalMoves);
            _tilePreview.Bind(_gameManager);
        }

        private void OnEnable() {
            _gameManager.SetUIManager(this);
        }

        private void OnDisable() {
            if (_gameManager != null) _gameManager.SetUIManager(null);
        }

        private void Start() {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            Screen.fullScreenMode = FullScreenMode.MaximizedWindow;
#endif
            Refresh();
        }

        // Після зміни налаштування оновлюємо виділення кнопок.
        private void SelectMode(bool expansions) {
            _expansions = expansions;
            RefreshMenu();
        }

        private void SelectBotCount(int count) {
            _botCount = count;
            RefreshMenu();
        }

        private void SelectColor(PlayerColor color) {
            _humanColor = color;
            RefreshMenu();
        }

        // Передає налаштування партії та закриває попередні діалоги.
        private void StartGame() {
            _track.SetActive(false);
            _rules.SetActive(false);
            _gameManager.StartGame(_expansions, _botCount, _humanColor);
            Focus(_fitBoard);
        }

        private void OpenMenu() {
            _track.SetActive(false);
            _rules.SetActive(false);
            _exitConfirmation.SetActive(false);
            _gameManager.SetInputBlocked(false);
            _gameManager.OpenSetup();
            Focus(_start);
        }

        // Поки гравець вирішує, зупиняємо керування полем і просування ходу.
        private void SetExitConfirmationVisible(bool visible) {
            _exitConfirmation.SetActive(visible);
            _gameManager.SetInputBlocked(visible);
            RefreshInteractivity();
            if (visible) Focus(_cancelExit);
            else if (_results.activeSelf) Focus(_resultsMenu);
            else Focus(_backToMenu);
        }

        private void SetRulesVisible(bool visible) {
            _rules.SetActive(visible);
            RefreshInteractivity();
            if (visible) ShowRulesPage(0);
            if (visible) Focus(_closeRules);
            else Focus(_openRules);
        }

        // Показує скан на ширину області перегляду та повертає прокрутку на початок сторінки.
        private void ShowRulesPage(int index) {
            _rulesPageIndex = Mathf.Clamp(index, 0, _rulesPages.Length - 1);
            Sprite page = _rulesPages[_rulesPageIndex];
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
            _gameManager.SetInputBlocked(visible);
            if (visible) _scoreboard.RenderTrack(_gameManager);
            RefreshInteractivity();
            if (visible) Focus(_closeTrack);
            else if (_results.activeSelf) Focus(_openResultsTrack);
            else Focus(_openTrack);
        }

        // При відкритому діалозі клавіатура керує лише його кнопками.
        private void RefreshInteractivity() {
            bool gameDialogOpen = _track.activeSelf || _exitConfirmation.activeSelf;
            _menuGroup.interactable = !_rules.activeSelf;
            _hudGroup.interactable = !gameDialogOpen && !_results.activeSelf;
            _resultsGroup.interactable = !gameDialogOpen;
        }

        private static CanvasGroup GroupFor(GameObject layer) {
            CanvasGroup group;
            if (layer.TryGetComponent(out group)) return group;
            return layer.AddComponent<CanvasGroup>();
        }

        private static void Focus(Selectable control) {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(control.gameObject);
        }

        private void RefreshMenu() {
            if (_expansions) MarkChoice(_modes, 1);
            else MarkChoice(_modes, 0);
            MarkChoice(_bots, _botCount - 1);
            MarkChoice(_colors, (int)_humanColor);
        }

        private static void MarkChoice(Button[] choices, int selected) {
            for (int i = 0; i < choices.Length; i++)
                SetChoiceStyle(choices[i], i == selected);
        }

        // Вибір у групі залишається помітним після переходу фокуса на іншу кнопку.
        private static void SetChoiceStyle(Button button, bool selected) {
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(includeInactive: true);
            label.color = _choiceInk;
            Outline outline = button.GetComponent<Outline>();
            if (selected) {
                button.image.color = _selected;
                button.transform.localScale = Vector3.one * 1.04f;
                outline.effectDistance = Vector2.one * 3f;
            }
            else {
                button.image.color = _unselected;
                button.transform.localScale = Vector3.one;
                outline.effectDistance = Vector2.one * 1.5f;
            }
        }

        // Панелі оновлюються після зміни ходу, рахунку чи вибраної дії.
        public void Refresh() {
            GameStateMachine game = _gameManager.Game;
            bool resultsWereVisible = _results.activeSelf;
            _menu.SetActive(game == null);
            _hud.SetActive(game != null);
            _results.SetActive(game != null && game.ResultsReady);
            RefreshInteractivity();
            if (game == null) {
                RefreshMenu();
                return;
            }

            if (game.ExpansionsEnabled) _mode.text = "Гра з доповненнями";
            else _mode.text = "Базова гра";

            if (game.ResultsReady) _activePlayer.text = "Партію завершено";
            else if (game.IsBotTurn) _activePlayer.text = $"Хід бота {game.CurrentPlayerId}";
            else _activePlayer.text = "Ваш хід";
            _activeMeeple.sprite = _gameManager.FigureSprite(game.PlayerColors[game.CurrentPlayerId]);
            _activeMeeple.enabled = !game.ResultsReady;
            _legalMoves.SetIsOnWithoutNotify(_gameManager.ShowLegalMoves);
            _confirmTile.gameObject.SetActive(_gameManager.HumanPlacingTile);
            _confirmTile.interactable = _gameManager.CanConfirmTile;
            _figureActions.SetActive(_gameManager.HumanPlacingFigure);
            _normalMeeple.interactable = _gameManager.HasOption(MeepleType.Normal);
            _abbot.gameObject.SetActive(_gameManager.HumanPlacingFigure && _gameManager.HasOption(MeepleType.Abbot));
            SetChoiceStyle(_normalMeeple, _gameManager.SelectedFigure == MeepleType.Normal);
            SetChoiceStyle(_abbot, _gameManager.SelectedFigure == MeepleType.Abbot);

            _tilePreview.Render(game, _gameManager.HumanPlacingTile);
            _scoreboard.Render(_gameManager);
            if (game.ResultsReady) {
                _scoreboard.RenderResults(_gameManager);
                if (!resultsWereVisible) Focus(_resultsMenu);
            }
        }
    }
}
