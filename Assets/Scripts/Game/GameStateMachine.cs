using System;
using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Carcassonne {
    public enum TurnState {
        Setup,
        DrawTile,
        PlaceTile,
        PlaceMeeple,
        ScoreCompleted,
        NextTurn,
        FinalScoring
    }

    // Керує перебігом партії. Сцена лише показує стан та передає дії гравця.
    public class GameStateMachine {
        private BoardGrid _board = new BoardGrid();
        private Queue<TileData> _deck = new Queue<TileData>();
        private Random _random;
        private BotPlayerController _bot;
        private List<PlayerColor> _playerColors = new List<PlayerColor>();
        private List<PlacedTile> _placedTiles = new List<PlacedTile>();
        private List<(int segmentIndex, MeepleType type)> _meepleOptions =
            new List<(int segmentIndex, MeepleType type)>();
        private List<(Vector2Int pos, int rotation)> _validPlacements =
            new List<(Vector2Int pos, int rotation)>();
        private IGameState _state;
        private ScoreEvaluator _scoring;
        private int[] _turnScores;

        public TurnState State {
            get { return _state.Phase; }
        }
        public int CurrentPlayerId { get; private set; }
        public bool IsBotTurn {
            get { return CurrentPlayerId != 0; }
        }
        public bool ExpansionsEnabled { get; }
        public int RemainingTiles {
            get { return _deck.Count; }
        }
        public TileData DrawnTile { get; private set; }
        public int Rotation { get; private set; }
        public bool ResultsReady { get; private set; }
        public PlacedTile TurnTile { get; private set; }
        public List<PlayerColor> PlayerColors {
            get { return _playerColors; }
        }
        public List<PlacedTile> PlacedTiles {
            get { return _placedTiles; }
        }
        public List<(Vector2Int pos, int rotation)> ValidPlacements {
            get { return _validPlacements; }
        }
        public List<(int segmentIndex, MeepleType type)> MeepleOptions {
            get { return _meepleOptions; }
        }

        public GameStateMachine(TileData[] tiles, TileData baseStarter, TileData riverSource,
            TileData riverLake, bool expansionsEnabled, int botCount, PlayerColor humanColor = PlayerColor.Black,
            Random random = null) {
            if (tiles == null) throw new ArgumentNullException(nameof(tiles));
            if (botCount < 1 || botCount > 4) throw new ArgumentOutOfRangeException(nameof(botCount));
            int colorIndex = (int)humanColor;
            if (colorIndex < (int)PlayerColor.Black || colorIndex > (int)PlayerColor.Yellow) {
                throw new ArgumentOutOfRangeException(nameof(humanColor));
            }
            if (expansionsEnabled) {
                if (riverSource == null || riverLake == null || riverSource == riverLake) {
                    throw new ArgumentException("Потрібні окремі плитки витоку й озера.");
                }
            }
            if (baseStarter == null) throw new ArgumentNullException(nameof(baseStarter));

            CurrentPlayerId = 0; // Людина завжди починає партію.
            ExpansionsEnabled = expansionsEnabled;
            if (random == null) random = new Random();
            _random = random;
            _bot = new BotPlayerController(_random);
            _state = new SetupState(tiles, baseStarter, riverSource, riverLake, botCount, humanColor);
        }

        // Виконує один автоматичний стан, щоб сцена могла показати кожну дію бота.
        public void Advance() {
            _state.Advance(this);
        }

        // Поворот зберігається в чвертях кола за годинниковою стрілкою.
        public void Rotate(int steps) {
            if (State == TurnState.PlaceTile && !IsBotTurn) Rotation = (Rotation + steps % 4 + 4) % 4;
        }

        public bool TryPlaceTile(Vector2Int position) {
            if (State != TurnState.PlaceTile) return false;
            if (IsBotTurn) return false;

            return PlaceTile(position, Rotation);
        }

        public bool TryPlaceMeeple(int segmentIndex, MeepleType type) {
            if (State != TurnState.PlaceMeeple) return false;
            if (IsBotTurn) return false;

            return PlaceMeeple(segmentIndex, type);
        }

        public bool SkipMeeple() {
            if (State != TurnState.PlaceMeeple || IsBotTurn) return false;

            ChangeState(new EvaluateTurnState());
            return true;
        }

        public int GetScore(int playerId) {
            return _scoring.GetScore(playerId);
        }
        public int GetTurnScore(int playerId) {
            if (ResultsReady) return _turnScores[playerId];
            return GetScore(playerId);
        }
        public int GetFeatureScore(int playerId, FeatureType type) {
            return _scoring.GetFeatureScore(playerId, type);
        }
        public int GetAvailableMeeples(int playerId, MeepleType type) {
            return _scoring.GetAvailableMeeples(playerId, type);
        }

        public bool TryGetMeeple(Vector2Int position, int segmentIndex, out Meeple meeple) {
            meeple = null;
            if (_scoring == null) return false;
            return _scoring.TryGetMeeple(position, segmentIndex, out meeple);
        }

        public void ChangeState(IGameState state) {
            _state = state;
        }

        // Готує початкове поле та колоду до першого ходу.
        public void StartGame(TileData baseStarter, TileData riverSource, List<TileData> river, TileData lake,
            List<TileData> terrain, PlayerColor humanColor, int botCount) {
            _playerColors.Add(humanColor);
            for (int index = (int)PlayerColor.Black; index <= (int)PlayerColor.Yellow; index++) {
                PlayerColor color = (PlayerColor)index;
                if (_playerColors.Count == botCount + 1) break;
                if (color != humanColor) _playerColors.Add(color);
            }

            int[] playerIds = new int[_playerColors.Count];
            for (int index = 0; index < playerIds.Length; index++) playerIds[index] = index;
            _scoring = new ScoreEvaluator(_board, playerIds, ExpansionsEnabled);

            TileData firstTile = baseStarter;
            int firstRotation = 0;
            if (ExpansionsEnabled) {
                firstTile = riverSource;
                firstRotation = _random.Next(4);
            }
            _board.TryPlaceStartingTile(firstTile, firstRotation);
            PlacedTile placedFirstTile;
            _board.TryGetTile(Vector2Int.zero, out placedFirstTile);
            _placedTiles.Add(placedFirstTile);

            if (ExpansionsEnabled) {
                Shuffle(river);
                river.Add(lake);
                _placedTiles.AddRange(_board.PlaceRiver(river, _random));

                // Після озера обираємо випадкову допустиму позицію й поворот стартової плитки.
                var placements = _board.GetValidPlacements(baseStarter);
                if (placements.Count == 0)
                    throw new InvalidOperationException("Не вдалося розмістити стартову плитку біля річки.");

                var (position, rotation) = placements[_random.Next(placements.Count)];
                _board.TryPlaceTile(baseStarter, position, rotation);
                PlacedTile placedStarter;
                _board.TryGetTile(position, out placedStarter);
                _placedTiles.Add(placedStarter);
            }

            // Усі гравці починають ходити зі звичайної колоди.
            Shuffle(terrain);
            foreach (TileData tile in terrain) _deck.Enqueue(tile);
        }

        // Фішер—Єйтс перемішує копії плиток усередині кожного набору.
        private void Shuffle(List<TileData> tiles) {
            for (int index = tiles.Count - 1; index > 0; index--) {
                int other = _random.Next(index + 1);
                TileData temp = tiles[index];
                tiles[index] = tiles[other];
                tiles[other] = temp;
            }
        }

        // Недопустима плитка вилучається з колоди в межах того самого ходу.
        public bool DrawPlayableTile() {
            while (_deck.Count > 0) {
                TileData tile = _deck.Dequeue();
                var placements = _board.GetValidPlacements(tile);
                if (placements.Count == 0) continue;

                DrawnTile = tile;
                Rotation = 0;
                _validPlacements = placements;
                return true;
            }

            return false;
        }

        private bool PlaceTile(Vector2Int position, int rotation) {
            if (!_scoring.TryPlaceTile(CurrentPlayerId, DrawnTile, position, rotation)) return false;

            Rotation = rotation;
            PlacedTile tile;
            _board.TryGetTile(position, out tile);
            TurnTile = tile;
            _placedTiles.Add(tile);
            _validPlacements.Clear();
            _meepleOptions.Clear();
            for (int index = 0; index < tile.Data.Segments.Length; index++) {
                if (_scoring.CanPlaceMeeple(index, MeepleType.Normal)) _meepleOptions.Add((index, MeepleType.Normal));
                if (ExpansionsEnabled && _scoring.CanPlaceMeeple(index, MeepleType.Abbot))
                    _meepleOptions.Add((index, MeepleType.Abbot));
            }

            ChangeState(new PlaceMeepleState());
            return true;
        }

        private bool PlaceMeeple(int segmentIndex, MeepleType type) {
            if (!_scoring.TryPlaceMeeple(segmentIndex, type)) return false;

            ChangeState(new EvaluateTurnState());
            return true;
        }

        // Викладає обрану ботом плитку через звичайні правила ходу.
        public void PlaceBotTile() {
            var selected = _bot.ChooseTile(CurrentPlayerId, DrawnTile, _validPlacements, _scoring);
            PlaceTile(selected.pos, selected.rotation);
        }

        // Без доступного розміщення бот пропускає дію з фігуркою.
        public void PlayBotMeeple() {
            (int segmentIndex, MeepleType type) selected;
            if (_bot.TryChooseMeeple(_meepleOptions, out selected)) {
                if (PlaceMeeple(selected.segmentIndex, selected.type)) return;
            }

            ChangeState(new EvaluateTurnState());
        }

        public void ScoreCompleted() {
            _scoring.ScoreCompleted();
        }

        public void NextPlayer() {
            CurrentPlayerId = (CurrentPlayerId + 1) % _playerColors.Count;
            _scoring.ReturnAbbot(CurrentPlayerId);
            TurnTile = null;
            DrawnTile = null;
            _meepleOptions.Clear();
        }

        // Зберігаємо рахунок до фіналу, щоб показати додаткові очки в підсумку.
        public void ScoreFinal() {
            if (ResultsReady) return;

            _turnScores = new int[_playerColors.Count];
            for (int index = 0; index < _turnScores.Length; index++) _turnScores[index] = GetScore(index);
            _scoring.ScoreFinal();
            ResultsReady = true;
        }
    }
}
