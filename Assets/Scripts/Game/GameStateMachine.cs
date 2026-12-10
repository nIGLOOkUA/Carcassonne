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
    public sealed class GameStateMachine {
        private readonly BoardGrid _board = new();
        private readonly Queue<TileData> _deck = new();
        private readonly Random _random;
        private readonly List<PlayerColor> _playerColors = new();
        private readonly List<PlacedTile> _placedTiles = new();
        private readonly List<(int segmentIndex, MeepleType type)> _meepleOptions = new();
        private List<(Vector2Int pos, int rotation)> _validPlacements = new();
        private IGameState _state;
        private ScoreEvaluator _scoring;
        private int[] _turnScores;

        public TurnState State => _state.Phase;
        public int CurrentPlayerId { get; private set; }
        public bool IsBotTurn => CurrentPlayerId != 0;
        public bool ExpansionsEnabled { get; }
        public int RemainingTiles => _deck.Count;
        public TileData DrawnTile { get; private set; }
        public int Rotation { get; private set; }
        public bool ResultsReady { get; private set; }
        public PlacedTile TurnTile { get; private set; }
        public IReadOnlyList<PlayerColor> PlayerColors => _playerColors;
        public IReadOnlyList<PlacedTile> PlacedTiles => _placedTiles;
        public IReadOnlyList<(Vector2Int pos, int rotation)> ValidPlacements => _validPlacements;
        public IReadOnlyList<(int segmentIndex, MeepleType type)> MeepleOptions => _meepleOptions;
        public bool CanRecallAbbot => State == TurnState.PlaceMeeple && _scoring.TryGetRecallableAbbot(out _, out _);

        public GameStateMachine(IEnumerable<TileData> tiles, TileData baseStarter, TileData riverSource,
            TileData riverLake, bool expansionsEnabled, int botCount, PlayerColor humanColor = PlayerColor.Black,
            int firstPlayerId = 0, Random random = null) {
            if (tiles == null) throw new ArgumentNullException(nameof(tiles));
            if (botCount < 1 || botCount > 4) throw new ArgumentOutOfRangeException(nameof(botCount));
            if (firstPlayerId < 0 || firstPlayerId > botCount) throw new ArgumentOutOfRangeException(nameof(firstPlayerId));
            if (!Enum.IsDefined(typeof(PlayerColor), humanColor)) throw new ArgumentOutOfRangeException(nameof(humanColor));
            if (expansionsEnabled && (riverSource == null || riverLake == null || riverSource == riverLake))
                throw new ArgumentException("Потрібні окремі плитки витоку й озера.");
            if (!expansionsEnabled && baseStarter == null) throw new ArgumentNullException(nameof(baseStarter));

            ExpansionsEnabled = expansionsEnabled;
            CurrentPlayerId = firstPlayerId;
            _random = random ?? new Random();
            _state = new SetupState(tiles, baseStarter, riverSource, riverLake, botCount, humanColor);
        }

        // Виконує один автоматичний стан, щоб сцена могла показати кожну дію бота.
        public void Advance() => _state.Advance(this);

        // Поворот зберігається в чвертях кола за годинниковою стрілкою.
        public void Rotate(int steps) {
            if (State == TurnState.PlaceTile && !IsBotTurn) Rotation = (Rotation + steps % 4 + 4) % 4;
        }

        public bool TryPlaceTile(Vector2Int position) =>
            State == TurnState.PlaceTile && !IsBotTurn && PlaceTile(position, Rotation);

        public bool TryPlaceMeeple(int segmentIndex, MeepleType type) =>
            State == TurnState.PlaceMeeple && !IsBotTurn && PlaceMeeple(segmentIndex, type);

        public bool TryRecallAbbot() => State == TurnState.PlaceMeeple && !IsBotTurn && RecallAbbot();

        public bool SkipMeeple() {
            if (State != TurnState.PlaceMeeple || IsBotTurn) return false;

            ChangeState(new EvaluateTurnState());
            return true;
        }

        public int GetScore(int playerId) => _scoring.GetScore(playerId);
        public int GetTurnScore(int playerId) => ResultsReady ? _turnScores[playerId] : GetScore(playerId);
        public int GetAvailableMeeples(int playerId, MeepleType type) => _scoring.GetAvailableMeeples(playerId, type);

        public bool TryGetMeeple(Vector2Int position, int segmentIndex, out Meeple meeple) {
            meeple = default;
            return _scoring != null && _scoring.TryGetMeeple(position, segmentIndex, out meeple);
        }

        internal void ChangeState(IGameState state) => _state = state;

        // Під час підготовки стартова плитка або вся річка одразу з’являється на полі.
        internal void StartGame(TileData starter, List<TileData> river, TileData lake, List<TileData> terrain,
            PlayerColor humanColor, int botCount) {
            _playerColors.Add(humanColor);
            foreach (PlayerColor color in Enum.GetValues(typeof(PlayerColor))) {
                if (_playerColors.Count == botCount + 1) break;
                if (color != humanColor) _playerColors.Add(color);
            }

            var playerIds = new int[_playerColors.Count];
            for (int index = 0; index < playerIds.Length; index++) playerIds[index] = index;
            _scoring = new ScoreEvaluator(_board, playerIds, ExpansionsEnabled);

            int startRotation = ExpansionsEnabled ? _random.Next(4) : 0;
            _board.TryPlaceStartingTile(starter, startRotation);
            _board.TryGetTile(Vector2Int.zero, out var placedStarter);
            _placedTiles.Add(placedStarter);

            if (ExpansionsEnabled) {
                Shuffle(river);
                river.Add(lake);
                _placedTiles.AddRange(_board.PlaceRiver(river, _random));
            }

            // Усі гравці починають ходити зі звичайної колоди.
            Shuffle(terrain);
            foreach (var tile in terrain) _deck.Enqueue(tile);
        }

        // Фішер—Єйтс перемішує копії плиток усередині кожного набору.
        private void Shuffle(List<TileData> tiles) {
            for (int index = tiles.Count - 1; index > 0; index--) {
                int other = _random.Next(index + 1);
                (tiles[index], tiles[other]) = (tiles[other], tiles[index]);
            }
        }

        // Недопустима плитка вилучається з колоди в межах того самого ходу.
        internal bool DrawPlayableTile() {
            while (_deck.Count > 0) {
                var tile = _deck.Dequeue();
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
            _board.TryGetTile(position, out var tile);
            TurnTile = tile;
            _placedTiles.Add(tile);
            _validPlacements.Clear();
            _meepleOptions.Clear();
            for (int index = 0; index < tile.Data.Segments.Count; index++) {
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

        private bool RecallAbbot() {
            if (!_scoring.TryGetRecallableAbbot(out var position, out int segmentIndex) ||
                !_scoring.TryRecallAbbot(position, segmentIndex)) return false;

            ChangeState(new EvaluateTurnState());
            return true;
        }

        // Бот випадково обирає серед ходів однакового пріоритету.
        internal void PlaceBotTile() {
            int bestPriority = 0;
            var choices = new List<(Vector2Int pos, int rotation)>();
            foreach (var placement in _validPlacements) {
                var preview = new PlacedTile(DrawnTile, placement.pos, placement.rotation);
                int priority = _scoring.GetCityPlacementPriority(CurrentPlayerId, preview);
                if (priority > bestPriority) {
                    bestPriority = priority;
                    choices.Clear();
                }

                if (priority == bestPriority) choices.Add(placement);
            }

            var selected = choices[_random.Next(choices.Count)];
            PlaceTile(selected.pos, selected.rotation);
        }

        // Серед дій із фігуркою є також відкликання абата й пропуск.
        internal void PlayBotMeeple() {
            bool canRecall = CanRecallAbbot;
            int option = _random.Next(_meepleOptions.Count + (canRecall ? 2 : 1));
            if (option < _meepleOptions.Count) {
                var (segmentIndex, type) = _meepleOptions[option];
                PlaceMeeple(segmentIndex, type);
            } else if (canRecall && option == _meepleOptions.Count) {
                RecallAbbot();
            } else {
                ChangeState(new EvaluateTurnState());
            }
        }

        internal void ScoreCompleted() => _scoring.ScoreCompleted();

        internal void NextPlayer() {
            CurrentPlayerId = (CurrentPlayerId + 1) % _playerColors.Count;
            TurnTile = null;
            DrawnTile = null;
            _meepleOptions.Clear();
        }

        // Зберігаємо рахунок до фіналу, щоб показати додаткові очки в підсумку.
        internal void ScoreFinal() {
            if (ResultsReady) return;

            _turnScores = new int[_playerColors.Count];
            for (int index = 0; index < _turnScores.Length; index++) _turnScores[index] = GetScore(index);
            _scoring.ScoreFinal();
            ResultsReady = true;
        }
    }
}
