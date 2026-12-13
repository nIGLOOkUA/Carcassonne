using System;
using System.Collections.Generic;
using UnityEngine;

namespace Carcassonne {
    // Веде рахунок, запаси фігурок і дію гравця після викладання плитки.
    public class ScoreEvaluator {
        // Порядок пріоритетів для вибору позиції й повороту плитки.
        public enum PlacementPriority {
            Any,
            Extend,
            Complete
        }

        // Рахунок і запас фігурок одного гравця на початку партії.
        private class PlayerState {
            public int Score;
            public int NormalMeeples;
            public int Abbots;
            public Dictionary<FeatureType, int> FeatureScores;

            public PlayerState(bool abbotEnabled) {
                Score = 0;
                NormalMeeples = 7;
                Abbots = 0;
                if (abbotEnabled) Abbots = 1;
                FeatureScores = new Dictionary<FeatureType, int>();
            }
        }

        private BoardGrid _board;
        private FeatureGraphManager _graph;
        private Dictionary<int, PlayerState> _players =
            new Dictionary<int, PlayerState>();
        private Dictionary<(PlacedTile Tile, int SegmentIndex), Meeple> _meeples =
            new Dictionary<(PlacedTile Tile, int SegmentIndex), Meeple>();
        private Dictionary<(PlacedTile Tile, int SegmentIndex), List<int>> _owners =
            new Dictionary<(PlacedTile Tile, int SegmentIndex), List<int>>();
        private HashSet<(PlacedTile Tile, int SegmentIndex)> _scored =
            new HashSet<(PlacedTile Tile, int SegmentIndex)>();
        private PlacedTile _turnTile;
        private int _activePlayerId;
        private bool _figureActionTaken;
        private bool _finalScoringDone;

        public ScoreEvaluator(BoardGrid board, int[] playerIds, bool abbotEnabled) {
            if (board == null) throw new ArgumentNullException(nameof(board));
            _board = board;
            _graph = new FeatureGraphManager(board);
            if (playerIds == null) throw new ArgumentNullException(nameof(playerIds));

            foreach (int playerId in playerIds) {
                PlayerState player = new PlayerState(abbotEnabled);
                _players.Add(playerId, player);
            }
        }

        public int GetScore(int playerId) {
            return _players[playerId].Score;
        }

        // Повертає суму очок за цей тип об’єкта за всю партію.
        public int GetFeatureScore(int playerId, FeatureType type) {
            PlayerState player = _players[playerId];
            if (player.FeatureScores.ContainsKey(type)) return player.FeatureScores[type];
            return 0;
        }

        public int GetAvailableMeeples(int playerId, MeepleType type) {
            switch (type) {
                case MeepleType.Normal:
                    return _players[playerId].NormalMeeples;
                case MeepleType.Abbot:
                    return _players[playerId].Abbots;
                default:
                    throw new ArgumentOutOfRangeException(nameof(type));
            }
        }

        public bool TryGetMeeple(Vector2Int position, int segmentIndex, out Meeple meeple) {
            meeple = null;
            PlacedTile tile;
            if (!_board.TryGetTile(position, out tile)) return false;
            return _meeples.TryGetValue((tile, segmentIndex), out meeple);
        }

        // Перевіряє, чи хід завершить або продовжить свій об’єкт, без зміни поля.
        public PlacementPriority GetPlacementPriority(int playerId, PlacedTile preview) {
            PlacementPriority priority = PlacementPriority.Any;
            var checkedSegments = new HashSet<(PlacedTile Tile, int SegmentIndex)>();
            for (int index = 0; index < preview.Data.Segments.Length; index++) {
                FeatureType type = preview.Data.Segments[index].Type;
                if (type != FeatureType.City && type != FeatureType.Path) continue;
                if (checkedSegments.Contains((preview, index))) continue;

                bool hasOpenConnection;
                var connected = _graph.CollectConnectedSegments(preview, index, out hasOpenConnection, preview);
                foreach (var segmentKey in connected) {
                    checkedSegments.Add(segmentKey);
                }
                if (!GetConnectedOwners(connected).Contains(playerId)) continue;

                if (!hasOpenConnection) return PlacementPriority.Complete;
                priority = PlacementPriority.Extend;
            }

            // Сусідня плитка наближає до завершення власний монастир або сад.
            foreach (var entry in _meeples) {
                if (entry.Value.PlayerId != playerId) continue;
                if (entry.Value.Type == MeepleType.Abbot) continue;
                if (_scored.Contains(entry.Key)) continue;

                var (tile, index) = entry.Key;
                FeatureType type = tile.Data.Segments[index].Type;
                if (type != FeatureType.Cloister && type != FeatureType.Garden) continue;

                Vector2Int offset = tile.Position - preview.Position;
                if (Math.Abs(offset.x) > 1 || Math.Abs(offset.y) > 1) continue;

                if (GetSurroundedFeaturePoints(tile, finalScoring: false, preview) > 0) return PlacementPriority.Complete;
                priority = PlacementPriority.Extend;
            }

            return priority;
        }

        // Після стартової плитки викладаємо плитки через цей метод, щоб прив’язати фігурку до поточного ходу.
        public bool TryPlaceTile(int playerId, TileData tile, Vector2Int position, int rotation) {
            if (_finalScoringDone || _turnTile != null) return false;
            if (!_players.ContainsKey(playerId)) return false;
            if (!_board.TryPlaceTile(tile, position, rotation)) return false;

            _board.TryGetTile(position, out _turnTile);
            _activePlayerId = playerId;
            _figureActionTaken = false;
            return true;
        }

        // Перевіряє запас, допустиму роль і зайнятість обраного сегмента.
        public bool CanPlaceMeeple(int segmentIndex, MeepleType type) {
            if (_turnTile == null || _figureActionTaken) return false;
            if (segmentIndex < 0 || segmentIndex >= _turnTile.Data.Segments.Length) return false;

            FeatureSegment segment = _turnTile.Data.Segments[segmentIndex];
            if (!CanOccupy(segment, type) || GetAvailableMeeples(_activePlayerId, type) == 0) return false;

            // Обхід у ширину перевіряє фігурки на всіх зв’язаних плитках.
            bool hasOpenConnection;
            var connected = _graph.CollectConnectedSegments(_turnTile, segmentIndex, out hasOpenConnection);
            foreach (var node in connected) {
                if (_meeples.ContainsKey(node)) return false;
            }

            return true;
        }

        public bool TryPlaceMeeple(int segmentIndex, MeepleType type) {
            if (!CanPlaceMeeple(segmentIndex, type)) return false;

            PlayerState player = _players[_activePlayerId];
            var node = (_turnTile, segmentIndex);
            _meeples.Add(node, new Meeple(_activePlayerId, type));
            FeatureType featureType = _turnTile.Data.Segments[segmentIndex].Type;
            if (type == MeepleType.Abbot) {
                player.Abbots--;
                // Абат приносить очки за оточення на момент розміщення.
                AddPoints(player, featureType, _graph.CountTilesAround(_turnTile));
            } else {
                player.NormalMeeples--;
                if (IsConnectedFeature(featureType)) {
                    List<int> owners = new List<int>();
                    owners.Add(_activePlayerId);
                    _owners.Add(node, owners);
                }
            }
            _figureActionTaken = true;
            return true;
        }

        // На початку наступного ходу власника абат повертається з поля в запас.
        public void ReturnAbbot(int playerId) {
            PlacedTile abbotTile = null;
            int abbotSegment = -1;
            foreach (var entry in _meeples) {
                if (entry.Value.PlayerId != playerId) continue;
                if (entry.Value.Type != MeepleType.Abbot) continue;

                abbotTile = entry.Key.Tile;
                abbotSegment = entry.Key.SegmentIndex;
                break;
            }

            // Змінюємо словник лише після завершення перебору.
            if (abbotTile == null) return;
            _meeples.Remove((abbotTile, abbotSegment));
            _players[playerId].Abbots++;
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
                    Vector2Int position = _turnTile.Position + new Vector2Int(x, y);
                    PlacedTile tile;
                    if (!_board.TryGetTile(position, out tile)) continue;

                    for (int index = 0; index < tile.Data.Segments.Length; index++) {
                        FeatureType type = tile.Data.Segments[index].Type;
                        var node = (tile, index);
                        if (type != FeatureType.Cloister && type != FeatureType.Garden) continue;
                        if (_scored.Contains(node)) continue;

                        int points = GetSurroundedFeaturePoints(tile, finalScoring: false);
                        if (points < 0) continue;

                        int playerId = _activePlayerId;
                        Meeple meeple;
                        if (_meeples.TryGetValue(node, out meeple)) playerId = meeple.PlayerId;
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

                FeatureType type = node.Tile.Data.Segments[node.SegmentIndex].Type;
                bool hasOpenConnection;
                var connected = _graph.CollectConnectedSegments(node.Tile, node.SegmentIndex, out hasOpenConnection);
                int points = GetFeaturePoints(node.Tile, type, connected, hasOpenConnection, finalScoring: true);
                if (IsConnectedFeature(type)) {
                    List<int> owners;
                    if (_owners.TryGetValue(node, out owners)) AwardPoints(owners, type, points);
                } else {
                    AddPoints(_players[entry.Value.PlayerId], type, points);
                }
                foreach (var segmentKey in connected) {
                    _scored.Add(segmentKey);
                }
            }

            _finalScoringDone = true;
        }

        private static bool CanOccupy(FeatureSegment segment, MeepleType type) {
            switch (type) {
                case MeepleType.Abbot:
                    return segment.Type == FeatureType.Cloister || segment.Type == FeatureType.Garden;
                case MeepleType.Normal:
                    if (segment.Type == FeatureType.Field) return segment.HasFarm;
                    if (segment.Type == FeatureType.Cloister) return true;
                    return segment.Type == FeatureType.Path || segment.Type == FeatureType.City;
                default:
                    return false;
            }
        }

        private static bool IsConnectedFeature(FeatureType type) {
            return type == FeatureType.Path || type == FeatureType.City || type == FeatureType.Field;
        }

        // Нові з’єднання та завершення доріг і міст проходять через плитку поточного ходу.
        private void ScoreConnectedFeaturesOnTurn() {
            HashSet<int> checkedIndexes = new HashSet<int>();
            for (int index = 0; index < _turnTile.Data.Segments.Length; index++) {
                FeatureType type = _turnTile.Data.Segments[index].Type;
                if (!IsConnectedFeature(type) || checkedIndexes.Contains(index)) continue;

                bool hasOpenConnection;
                var connected = _graph.CollectConnectedSegments(_turnTile, index, out hasOpenConnection);
                List<int> owners = GetConnectedOwners(connected);
                foreach (var node in connected) {
                    if (node.Tile == _turnTile) checkedIndexes.Add(node.SegmentIndex);
                    if (owners.Count > 0) _owners[node] = owners;
                }

                if (type == FeatureType.Field || hasOpenConnection) continue;
                if (_scored.Contains((_turnTile, index))) continue;

                int points = GetFeaturePoints(_turnTile, type, connected, hasOpenConnection, finalScoring: false);
                if (owners.Count == 0) AddPoints(_players[_activePlayerId], type, points);
                else AwardPoints(owners, type, points);

                foreach (var segmentKey in connected) {
                    _scored.Add(segmentKey);
                }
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
            HashSet<PlacedTile> tiles = new HashSet<PlacedTile>();
            foreach (var node in connected) {
                tiles.Add(node.Tile);
                shields += node.Tile.Data.Segments[node.SegmentIndex].Shields;
            }

            if (type == FeatureType.City) {
                int points = tiles.Count + shields;
                if (!hasOpenConnection) points *= 2;
                return points;
            }

            return tiles.Count;
        }

        // Монастир або сад приносить очки після заповнення всіх восьми сусідніх клітинок.
        private int GetSurroundedFeaturePoints(PlacedTile tile, bool finalScoring, PlacedTile preview = null) {
            int tilesAround = _graph.CountTilesAround(tile, preview);
            if (finalScoring || tilesAround == 9) return tilesAround;
            return -1;
        }

        // Усі сегменти вже перевіреного міста позначаються разом, навіть якщо місто відкрите.
        private int CountCompletedCities(HashSet<(PlacedTile Tile, int SegmentIndex)> field) {
            int completedCities = 0;
            var checkedCities = new HashSet<(PlacedTile Tile, int SegmentIndex)>();
            foreach (var (tile, segmentIndex) in field) {
                foreach (int cityIndex in tile.Data.Segments[segmentIndex].AdjacentCitySegments) {
                    if (cityIndex < 0 || cityIndex >= tile.Data.Segments.Length) continue;
                    if (tile.Data.Segments[cityIndex].Type != FeatureType.City) continue;
                    if (checkedCities.Contains((tile, cityIndex))) continue;

                    bool hasOpenConnection;
                    var city = _graph.CollectConnectedSegments(tile, cityIndex, out hasOpenConnection);
                    foreach (var segmentKey in city) {
                        checkedCities.Add(segmentKey);
                    }
                    if (!hasOpenConnection) completedCities++;
                }
            }

            return completedCities;
        }

        // Після злиття об’єкта визначаємо всіх гравців із найбільшою кількістю плиток.
        private List<int> GetConnectedOwners(HashSet<(PlacedTile Tile, int SegmentIndex)> connected) {
            // Множина для кожного гравця не дає порахувати ту саму плитку двічі.
            Dictionary<int, HashSet<PlacedTile>> tilesByPlayer =
                new Dictionary<int, HashSet<PlacedTile>>();
            foreach (var node in connected) {
                List<int> owners;
                if (!_owners.TryGetValue(node, out owners)) continue;

                foreach (int owner in owners) {
                    HashSet<PlacedTile> tiles;
                    if (!tilesByPlayer.TryGetValue(owner, out tiles)) {
                        tiles = new HashSet<PlacedTile>();
                        tilesByPlayer.Add(owner, tiles);
                    }
                    tiles.Add(node.Tile);
                }
            }

            List<int> leaders = new List<int>();
            int mostTiles = 0;
            foreach (KeyValuePair<int, HashSet<PlacedTile>> entry in tilesByPlayer) {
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
            if (player.FeatureScores.ContainsKey(type)) {
                player.FeatureScores[type] += points;
            }
            else {
                player.FeatureScores[type] = points;
            }
        }
    }
}
