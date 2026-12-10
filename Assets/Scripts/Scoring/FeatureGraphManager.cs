using System.Collections.Generic;
using UnityEngine;

namespace Carcassonne {
    // Збирає зв’язані сегменти одного типу на полі.
    internal sealed class FeatureGraphManager {
        private readonly BoardGrid _board;

        public FeatureGraphManager(BoardGrid board) {
            _board = board;
        }

        // Для дороги або міста hasOpenConnection показує, чи лишився нез’єднаний вихід.
        public HashSet<(PlacedTile Tile, int SegmentIndex)> CollectConnectedSegments(
            PlacedTile startTile, int startIndex, out bool hasOpenConnection, PlacedTile preview = null) {
            var start = (startTile, startIndex);
            var visited = new HashSet<(PlacedTile Tile, int SegmentIndex)> { start };
            hasOpenConnection = false;
            var type = startTile.Data.Segments[startIndex].Type;
            if (type == FeatureType.Cloister || type == FeatureType.Garden) return visited;

            var queue = new Queue<(PlacedTile Tile, int SegmentIndex)>();
            queue.Enqueue(start);

            while (queue.Count > 0) {
                var (tile, segmentIndex) = queue.Dequeue();
                var segment = tile.Data.Segments[segmentIndex];
                for (int i = 0; i < segment.Connections.Count; i++) {
                    var connection = tile.GetConnection(segmentIndex, i);
                    if (!TryGetConnectedSegment(tile, segment.Type, connection, preview, out var next)) {
                        hasOpenConnection = true;
                        continue;
                    }

                    if (visited.Add(next)) queue.Enqueue(next);
                }
            }

            return visited;
        }

        // Рахує плитку об’єкта та всіх зайнятих сусідів, включно з діагональними.
        public int CountTilesAround(PlacedTile tile, PlacedTile preview = null) {
            int count = 0;
            for (int y = -1; y <= 1; y++) {
                for (int x = -1; x <= 1; x++) {
                    var position = tile.Position + new Vector2Int(x, y);
                    if (preview?.Position == position || _board.TryGetTile(position, out _)) count++;
                }
            }

            return count;
        }

        // Підзони на протилежних гранях віддзеркалюються, бо відлік іде за годинниковою стрілкою.
        private bool TryGetConnectedSegment(PlacedTile tile, FeatureType type, SegmentConnection connection,
            PlacedTile preview, out (PlacedTile Tile, int SegmentIndex) next) {
            next = default;
            if (!_board.TryGetNeighbor(tile.Position, connection.Side, out var neighbor, preview)) return false;

            var side = BoardGrid.Opposite(connection.Side);
            var zone = connection.Zone switch {
                EdgeZone.Clockwise => EdgeZone.CounterClockwise,
                EdgeZone.CounterClockwise => EdgeZone.Clockwise,
                _ => EdgeZone.Center
            };

            for (int i = 0; i < neighbor.Data.Segments.Count; i++) {
                var segment = neighbor.Data.Segments[i];
                if (segment.Type != type) continue;

                for (int j = 0; j < segment.Connections.Count; j++) {
                    var candidate = neighbor.GetConnection(i, j);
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
