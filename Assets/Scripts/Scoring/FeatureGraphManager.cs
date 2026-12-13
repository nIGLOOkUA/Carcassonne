using System.Collections.Generic;
using UnityEngine;

namespace Carcassonne {
    // Збирає зв’язані сегменти одного типу на полі.
    public class FeatureGraphManager {
        private BoardGrid _board;

        public FeatureGraphManager(BoardGrid board) {
            _board = board;
        }

        // Для дороги або міста hasOpenConnection показує, чи лишився нез’єднаний вихід.
        public HashSet<(PlacedTile Tile, int SegmentIndex)> CollectConnectedSegments(
            PlacedTile startTile, int startIndex, out bool hasOpenConnection, PlacedTile preview = null) {
            var start = (startTile, startIndex);
            var visited = new HashSet<(PlacedTile Tile, int SegmentIndex)>();
            visited.Add(start);
            hasOpenConnection = false;
            FeatureType type = startTile.Data.Segments[startIndex].Type;
            if (type == FeatureType.Cloister || type == FeatureType.Garden) return visited;

            var queue = new Queue<(PlacedTile Tile, int SegmentIndex)>();
            queue.Enqueue(start);

            while (queue.Count > 0) {
                var (tile, segmentIndex) = queue.Dequeue();
                FeatureSegment segment = tile.Data.Segments[segmentIndex];
                for (int i = 0; i < segment.Connections.Length; i++) {
                    SegmentConnection connection = tile.GetConnection(segmentIndex, i);
                    (PlacedTile Tile, int SegmentIndex) next;
                    if (!TryGetConnectedSegment(tile, segment.Type, connection, preview, out next)) {
                        hasOpenConnection = true;
                        continue;
                    }

                    // Кожен сегмент додаємо до черги лише один раз.
                    if (visited.Contains(next)) continue;
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }

            return visited;
        }

        // Рахує плитку об’єкта та всіх зайнятих сусідів, включно з діагональними.
        public int CountTilesAround(PlacedTile tile, PlacedTile preview = null) {
            int count = 0;
            for (int y = -1; y <= 1; y++) {
                for (int x = -1; x <= 1; x++) {
                    Vector2Int position = tile.Position + new Vector2Int(x, y);
                    PlacedTile neighbor;
                    if (preview != null && preview.Position == position) {
                        count++;
                    }
                    else if (_board.TryGetTile(position, out neighbor)) {
                        count++;
                    }
                }
            }

            return count;
        }

        // Підзони на протилежних гранях віддзеркалюються, бо відлік іде за годинниковою стрілкою.
        private bool TryGetConnectedSegment(PlacedTile tile, FeatureType type, SegmentConnection connection,
            PlacedTile preview, out (PlacedTile Tile, int SegmentIndex) next) {
            next = (null, 0);
            PlacedTile neighbor;
            if (!_board.TryGetNeighbor(tile.Position, connection.Side, out neighbor, preview)) return false;

            TileSide side = BoardGrid.Opposite(connection.Side);
            EdgeZone zone;
            switch (connection.Zone) {
                case EdgeZone.Clockwise:
                    zone = EdgeZone.CounterClockwise;
                    break;
                case EdgeZone.CounterClockwise:
                    zone = EdgeZone.Clockwise;
                    break;
                default:
                    zone = EdgeZone.Center;
                    break;
            }

            for (int i = 0; i < neighbor.Data.Segments.Length; i++) {
                FeatureSegment segment = neighbor.Data.Segments[i];
                if (segment.Type != type) continue;

                for (int j = 0; j < segment.Connections.Length; j++) {
                    SegmentConnection candidate = neighbor.GetConnection(i, j);
                    if (candidate.Side == side && candidate.Zone == zone) {
                        next = (neighbor, i);
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
