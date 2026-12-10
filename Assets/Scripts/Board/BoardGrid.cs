using System.Collections.Generic;
using UnityEngine;

namespace Carcassonne {
    // Зберігає стан поля та перевіряє ходи
    public sealed class BoardGrid {
        private static readonly Vector2Int[] _neighborOffsets = {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        private readonly Dictionary<Vector2Int, PlacedTile> _tiles = new();

        public bool TryGetTile(Vector2Int pos, out PlacedTile tile) => _tiles.TryGetValue(pos, out tile);

        // Повертає сусіда з боку грані у світовій орієнтації плитки.
        internal bool TryGetNeighbor(Vector2Int pos, TileSide side, out PlacedTile tile, PlacedTile preview = null) {
            var neighborPosition = pos + _neighborOffsets[(int)side];
            if (preview != null && preview.Position == neighborPosition) {
                tile = preview;
                return true;
            }

            return TryGetTile(neighborPosition, out tile);
        }

        // Початкова плитка або витік завжди займає клітинку (0, 0).
        public bool TryPlaceStartingTile(TileData tile, int rotation = 0) {
            if (_tiles.Count != 0 || tile == null || rotation < 0 || rotation > 3) return false;

            var origin = Vector2Int.zero;
            _tiles.Add(origin, new PlacedTile(tile, origin, rotation));
            return true;
        }

        // Додає плитку лише після перевірки всіх правил викладання.
        public bool TryPlaceTile(TileData tile, Vector2Int pos, int rotation) {
            if (!CanPlaceTile(tile, pos, rotation)) return false;

            _tiles.Add(pos, new PlacedTile(tile, pos, rotation));
            return true;
        }

        // Порожня клітинка має хоча б одного сусіда зі спільною гранню.
        public bool CanPlaceTile(TileData tile, Vector2Int pos, int rotation) {
            if (tile == null || rotation < 0 || rotation > 3 || _tiles.ContainsKey(pos)) return false;

            var candidate = new PlacedTile(tile, pos, rotation);
            bool hasNeighbor = false;
            int riverConnections = 0;

            for (int i = 0; i < _neighborOffsets.Length; i++) {
                var side = (TileSide)i;
                if (!TryGetNeighbor(pos, side, out var neighbor)) continue;

                hasNeighbor = true;
                var neighborSide = Opposite(side);
                var edge = candidate.GetEdge(side);
                if (edge != neighbor.GetEdge(neighborSide)) return false;

                if (tile.Set == TileSet.River && edge == EdgeType.River) {
                    riverConnections++;
                    if (riverConnections > 1 || MakesRiverUTurn(candidate, side, neighbor, neighborSide)) return false;
                }
            }

            // Річка приєднується до одного відкритого кінця, інакше утвориться розрив або петля.
            return hasNeighbor && (tile.Set != TileSet.River || riverConnections == 1);
        }

        // Кожну вільну клітинку поруч із полем перевіряємо один раз у всіх орієнтаціях.
        public List<(Vector2Int pos, int rotation)> GetValidPlacements(TileData tile) {
            var placements = new List<(Vector2Int pos, int rotation)>();
            var checkedPositions = new HashSet<Vector2Int>();

            foreach (var occupiedPosition in _tiles.Keys) {
                foreach (var offset in _neighborOffsets) {
                    var pos = occupiedPosition + offset;
                    if (_tiles.ContainsKey(pos) || !checkedPositions.Add(pos)) continue;

                    for (int rotation = 0; rotation < 4; rotation++) {
                        if (CanPlaceTile(tile, pos, rotation)) placements.Add((pos, rotation));
                    }
                }
            }

            return placements;
        }

        // Добудовує річку до озера під час підготовки партії.
        internal List<PlacedTile> PlaceRiver(IReadOnlyList<TileData> river, System.Random random) {
            var placed = new List<PlacedTile>(river.Count);
            if (!TryCompleteRiver(river, placed, random))
                throw new System.InvalidOperationException("Не вдалося викласти річку до озера.");

            return placed;
        }

        // Пробує допустимі ходи у випадковому порядку й відступає з глухого кута.
        private bool TryCompleteRiver(IReadOnlyList<TileData> river, List<PlacedTile> placed, System.Random random) {
            if (placed.Count == river.Count) return true;

            var tile = river[placed.Count];
            var options = GetValidPlacements(tile);
            while (options.Count > 0) {
                int choice = random.Next(options.Count);
                var (position, rotation) = options[choice];
                options.RemoveAt(choice);

                var riverTile = new PlacedTile(tile, position, rotation);
                _tiles.Add(position, riverTile);
                placed.Add(riverTile);
                if (TryCompleteRiver(river, placed, random)) return true;

                placed.RemoveAt(placed.Count - 1);
                _tiles.Remove(position);
            }

            return false;
        }

        // Порівнює два суміжні вигини в напрямку потоку від старої плитки до нової.
        private static bool MakesRiverUTurn(PlacedTile tile, TileSide entry, PlacedTile previous, TileSide previousExit) {
            var previousEntry = FindOtherRiverSide(previous, previousExit);
            var exit = FindOtherRiverSide(tile, entry);
            if (!previousEntry.HasValue || !exit.HasValue) return false;

            int previousTurn = GetRiverTurn(previousEntry.Value, previousExit);
            int turn = GetRiverTurn(entry, exit.Value);
            return turn != 0 && turn == previousTurn;
        }

        private static TileSide? FindOtherRiverSide(PlacedTile tile, TileSide connectedSide) {
            for (int i = 0; i < _neighborOffsets.Length; i++) {
                var side = (TileSide)i;
                if (side != connectedSide && tile.GetEdge(side) == EdgeType.River) return side;
            }

            return null;
        }

        // Напрямок входу в плитку протилежний грані, з якої приходить вода.
        private static int GetRiverTurn(TileSide entry, TileSide exit) =>
            ((int)exit - (int)Opposite(entry) + 4) % 4;

        internal static TileSide Opposite(TileSide side) => (TileSide)(((int)side + 2) % 4);
    }
}
