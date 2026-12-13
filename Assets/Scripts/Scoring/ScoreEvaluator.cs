using System;
using System.Collections.Generic;
using UnityEngine;

namespace Carcassonne {
    // Веде рахунок, запаси фігурок і дію гравця після викладання плитки.
    public sealed class ScoreEvaluator {
        // Порядок пріоритетів для вибору позиції й повороту плитки.
        internal enum PlacementPriority {
            Any,
            Extend,
            Complete
        }

        private sealed class PlayerState {
            public int Score { get; set; }
            public Dictionary<FeatureType, int> FeatureScores { get; } = new();
            public int NormalMeeples { get; set; } = 7;
            public int Abbots { get; set; }
        }

        private readonly BoardGrid _board;
        private readonly FeatureGraphManager _graph;
        private readonly Dictionary<int, PlayerState> _players = new();
        private readonly Dictionary<(PlacedTile Tile, int SegmentIndex), Meeple> _meeples = new();
        private readonly Dictionary<(PlacedTile Tile, int SegmentIndex), List<int>> _owners = new();
        private readonly HashSet<(PlacedTile Tile, int SegmentIndex)> _scored = new();
        private PlacedTile _turnTile;
        private int _activePlayerId;
        private bool _figureActionTaken;
        private bool _finalScoringDone;

        public ScoreEvaluator(BoardGrid board, IEnumerable<int> playerIds, bool abbotEnabled) {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _graph = new FeatureGraphManager(board);
            if (playerIds == null) throw new ArgumentNullException(nameof(playerIds));

            foreach (int playerId in playerIds)
                _players.Add(playerId, new PlayerState { Abbots = abbotEnabled ? 1 : 0 });
        }

        public int GetScore(int playerId) => _players[playerId].Score;

        // Повертає суму очок за цей тип об’єкта за всю партію.
        public int GetFeatureScore(int playerId, FeatureType type) =>
            _players[playerId].FeatureScores.GetValueOrDefault(type);

        public int GetAvailableMeeples(int playerId, MeepleType type) => type switch {
            MeepleType.Normal => _players[playerId].NormalMeeples,
            MeepleType.Abbot => _players[playerId].Abbots,
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        public bool TryGetMeeple(Vector2Int position, int segmentIndex, out Meeple meeple) {
            meeple = default;
            return _board.TryGetTile(position, out var tile) && _meeples.TryGetValue((tile, segmentIndex), out meeple);
        }

        // Перевіряє, чи хід завершить або продовжить свій об’єкт, без зміни поля.
        internal PlacementPriority GetPlacementPriority(int playerId, PlacedTile preview) {
            var priority = PlacementPriority.Any;
            var checkedSegments = new HashSet<(PlacedTile Tile, int SegmentIndex)>();
            for (int index = 0; index < preview.Data.Segments.Count; index++) {
                var type = preview.Data.Segments[index].Type;
                if ((type != FeatureType.City && type != FeatureType.Path) || checkedSegments.Contains((preview, index))) continue;

                var connected = _graph.CollectConnectedSegments(preview, index, out bool hasOpenConnection, preview);
                checkedSegments.UnionWith(connected);
                if (!GetConnectedOwners(connected).Contains(playerId)) continue;

                if (!hasOpenConnection) return PlacementPriority.Complete;
                priority = PlacementPriority.Extend;
            }

            // Сусідня плитка наближає до завершення власний монастир або сад.
            foreach (var entry in _meeples) {
                if (entry.Value.PlayerId != playerId || entry.Value.Type == MeepleType.Abbot ||
                    _scored.Contains(entry.Key)) continue;

                var (tile, index) = entry.Key;
                var type = tile.Data.Segments[index].Type;
                if (type != FeatureType.Cloister && type != FeatureType.Garden) continue;

                var offset = tile.Position - preview.Position;
                if (Math.Abs(offset.x) > 1 || Math.Abs(offset.y) > 1) continue;

                if (GetSurroundedFeaturePoints(tile, finalScoring: false, preview) > 0) return PlacementPriority.Complete;
                priority = PlacementPriority.Extend;
            }

            return priority;
        }

        // Після стартової плитки викладаємо плитки через цей метод, щоб прив’язати фігурку до поточного ходу.
        public bool TryPlaceTile(int playerId, TileData tile, Vector2Int position, int rotation) {
            if (_finalScoringDone || _turnTile != null || !_players.ContainsKey(playerId) ||
                !_board.TryPlaceTile(tile, position, rotation)) return false;

            _board.TryGetTile(position, out _turnTile);
            _activePlayerId = playerId;
            _figureActionTaken = false;
            return true;
        }

        // Перевіряє запас, допустиму роль і зайнятість обраного сегмента.
        public bool CanPlaceMeeple(int segmentIndex, MeepleType type) {
            if (_turnTile == null || _figureActionTaken || segmentIndex < 0 || segmentIndex >= _turnTile.Data.Segments.Count) return false;

            var segment = _turnTile.Data.Segments[segmentIndex];
            if (!CanOccupy(segment, type) || GetAvailableMeeples(_activePlayerId, type) == 0) return false;

            // Обхід у ширину перевіряє фігурки на всіх зв’язаних плитках.
            var connected = _graph.CollectConnectedSegments(_turnTile, segmentIndex, out _);
            foreach (var node in connected) {
                if (_meeples.ContainsKey(node)) return false;
            }

            return true;
        }

        public bool TryPlaceMeeple(int segmentIndex, MeepleType type) {
            if (!CanPlaceMeeple(segmentIndex, type)) return false;

            var player = _players[_activePlayerId];
            var node = (_turnTile, segmentIndex);
            _meeples.Add(node, new Meeple(_activePlayerId, type));
            var featureType = _turnTile.Data.Segments[segmentIndex].Type;
            if (type == MeepleType.Abbot) {
                player.Abbots--;
                // Абат приносить очки за оточення на момент розміщення.
                AddPoints(player, featureType, _graph.CountTilesAround(_turnTile));
            } else {
                player.NormalMeeples--;
                if (IsConnectedFeature(featureType)) _owners.Add(node, new List<int> { _activePlayerId });
            }
            _figureActionTaken = true;
            return true;
        }

        // На початку наступного ходу власника абат повертається з поля в запас.
        internal void ReturnAbbot(int playerId) {
            foreach (var entry in _meeples) {
                if (entry.Value.PlayerId != playerId || entry.Value.Type != MeepleType.Abbot) continue;

                _meeples.Remove(entry.Key);
                _players[playerId].Abbots++;
                return;
            }
        }

        // Завершує хід після розміщення фігурки або пропуску цієї дії.
        public void ScoreCompleted() {
            if (_turnTile == null) return;

            ScoreConnectedFeaturesOnTurn();
            ScoreSurroundedFeaturesOnTurn();

            _turnTile = null;
        }

        // Нова плитка може завершити монастир або сад на собі чи в одній із восьми сусідніх клітинок.
        private void ScoreSurroundedFeaturesOnTurn() {
            for (int y = -1; y <= 1; y++) {
                for (int x = -1; x <= 1; x++) {
                    var position = _turnTile.Position + new Vector2Int(x, y);
                    if (!_board.TryGetTile(position, out var tile)) continue;

                    for (int index = 0; index < tile.Data.Segments.Count; index++) {
                        var type = tile.Data.Segments[index].Type;
                        var node = (tile, index);
                        if ((type != FeatureType.Cloister && type != FeatureType.Garden) || _scored.Contains(node)) continue;

                        int points = GetSurroundedFeaturePoints(tile, finalScoring: false);
                        if (points < 0) continue;

                        int playerId = _meeples.TryGetValue(node, out var meeple) ? meeple.PlayerId : _activePlayerId;
                        AddPoints(_players[playerId], type, points);
                        _scored.Add(node);
                    }
                }
            }
        }

        // Спочатку закриває останній хід, потім оцінює решту об’єктів і ферми.
        public void ScoreFinal() {
            if (_finalScoringDone) return;

            ScoreCompleted();
            foreach (var entry in _meeples) {
                var node = entry.Key;
                // Абат уже приніс очки за своє розміщення.
                if (entry.Value.Type == MeepleType.Abbot || _scored.Contains(node)) continue;

                var type = node.Tile.Data.Segments[node.SegmentIndex].Type;
                var connected = _graph.CollectConnectedSegments(node.Tile, node.SegmentIndex, out bool hasOpenConnection);
                int points = GetFeaturePoints(node.Tile, type, connected, hasOpenConnection, finalScoring: true);
                if (IsConnectedFeature(type)) {
                    if (_owners.TryGetValue(node, out var owners)) AwardPoints(owners, type, points);
                } else {
                    AddPoints(_players[entry.Value.PlayerId], type, points);
                }
                _scored.UnionWith(connected);
            }

            _finalScoringDone = true;
        }

        private static bool CanOccupy(FeatureSegment segment, MeepleType type) => type switch {
            MeepleType.Abbot => segment.Type == FeatureType.Cloister || segment.Type == FeatureType.Garden,
            MeepleType.Normal => segment.Type == FeatureType.Path || segment.Type == FeatureType.City ||
                segment.Type == FeatureType.Cloister || (segment.Type == FeatureType.Field && segment.HasFarm),
            _ => false
        };

        private static bool IsConnectedFeature(FeatureType type) =>
            type is FeatureType.Path or FeatureType.City or FeatureType.Field;

        // Нові з’єднання та завершення доріг і міст проходять через плитку поточного ходу.
        private void ScoreConnectedFeaturesOnTurn() {
            var checkedIndexes = new HashSet<int>();
            for (int index = 0; index < _turnTile.Data.Segments.Count; index++) {
                var type = _turnTile.Data.Segments[index].Type;
                if (!IsConnectedFeature(type) || checkedIndexes.Contains(index)) continue;

                var connected = _graph.CollectConnectedSegments(_turnTile, index, out bool hasOpenConnection);
                var owners = GetConnectedOwners(connected);
                foreach (var node in connected) {
                    if (node.Tile == _turnTile) checkedIndexes.Add(node.SegmentIndex);
                    if (owners.Count > 0) _owners[node] = owners;
                }

                if (type == FeatureType.Field || hasOpenConnection || _scored.Contains((_turnTile, index))) continue;

                int points = GetFeaturePoints(_turnTile, type, connected, hasOpenConnection, finalScoring: false);
                if (owners.Count == 0) AddPoints(_players[_activePlayerId], type, points);
                else AwardPoints(owners, type, points);

                _scored.UnionWith(connected);
            }
        }

        // Від’ємне значення означає, що об’єкт слід залишити до наступного ходу.
        private int GetFeaturePoints(PlacedTile tile, FeatureType type,
            HashSet<(PlacedTile Tile, int SegmentIndex)> connected, bool hasOpenConnection, bool finalScoring) {
            if (type == FeatureType.Cloister || type == FeatureType.Garden) {
                return GetSurroundedFeaturePoints(tile, finalScoring);
            }

            if (type == FeatureType.Field) return CountCompletedCities(connected) * 3;

            if (hasOpenConnection && !finalScoring) return -1;

            int shields = 0;
            var tiles = new HashSet<PlacedTile>();
            foreach (var node in connected) {
                tiles.Add(node.Tile);
                shields += node.Tile.Data.Segments[node.SegmentIndex].Shields;
            }

            if (type == FeatureType.City) return (tiles.Count + shields) * (hasOpenConnection ? 1 : 2);

            return tiles.Count;
        }

        // Монастир або сад приносить очки після заповнення всіх восьми сусідніх клітинок.
        private int GetSurroundedFeaturePoints(PlacedTile tile, bool finalScoring, PlacedTile preview = null) {
            int tilesAround = _graph.CountTilesAround(tile, preview);
            return finalScoring || tilesAround == 9 ? tilesAround : -1;
        }

        // Усі сегменти вже перевіреного міста позначаються разом, навіть якщо місто відкрите.
        private int CountCompletedCities(HashSet<(PlacedTile Tile, int SegmentIndex)> field) {
            int completedCities = 0;
            var checkedCities = new HashSet<(PlacedTile Tile, int SegmentIndex)>();
            foreach (var (tile, segmentIndex) in field) {
                foreach (int cityIndex in tile.Data.Segments[segmentIndex].AdjacentCitySegments) {
                    if (cityIndex < 0 || cityIndex >= tile.Data.Segments.Count ||
                        tile.Data.Segments[cityIndex].Type != FeatureType.City || checkedCities.Contains((tile, cityIndex))) continue;

                    var city = _graph.CollectConnectedSegments(tile, cityIndex, out bool hasOpenConnection);
                    checkedCities.UnionWith(city);
                    if (!hasOpenConnection) completedCities++;
                }
            }

            return completedCities;
        }

        // Під час злиття рахуємо різні плитки, які належали кожному гравцеві до з’єднання.
        private List<int> GetConnectedOwners(HashSet<(PlacedTile Tile, int SegmentIndex)> connected) {
            var tilesByPlayer = new Dictionary<int, HashSet<PlacedTile>>();
            foreach (var node in connected) {
                if (!_owners.TryGetValue(node, out var owners)) continue;

                foreach (int owner in owners) {
                    if (!tilesByPlayer.TryGetValue(owner, out var tiles)) {
                        tiles = new HashSet<PlacedTile>();
                        tilesByPlayer.Add(owner, tiles);
                    }
                    tiles.Add(node.Tile);
                }
            }

            var leaders = new List<int>();
            int mostTiles = 0;
            foreach (var entry in tilesByPlayer) {
                int count = entry.Value.Count;
                if (count < mostTiles) continue;
                if (count > mostTiles) leaders.Clear();
                leaders.Add(entry.Key);
                mostTiles = count;
            }
            return leaders;
        }

        // Кожен співвласник отримує повну суму очок за об’єкт.
        private void AwardPoints(List<int> owners, FeatureType type, int points) {
            foreach (int owner in owners) AddPoints(_players[owner], type, points);
        }

        // Загальний рахунок і розбивку оновлюємо разом у місці нарахування.
        private static void AddPoints(PlayerState player, FeatureType type, int points) {
            player.Score += points;
            player.FeatureScores[type] = player.FeatureScores.GetValueOrDefault(type) + points;
        }
    }
}
