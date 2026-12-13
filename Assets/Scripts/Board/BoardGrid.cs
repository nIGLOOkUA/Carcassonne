using System.Collections.Generic;
using UnityEngine;

namespace Carcassonne {
    // Зберігає стан поля та перевіряє ходи
    public class BoardGrid {
        private static Vector2Int[] _neighborOffsets = {
            Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
        };

        private Dictionary<Vector2Int, PlacedTile> _tiles =
            new Dictionary<Vector2Int, PlacedTile>();

        public bool TryGetTile(Vector2Int pos, out PlacedTile tile) {
            return _tiles.TryGetValue(pos, out tile);
        }

        // Повертає сусіда з боку грані у світовій орієнтації плитки.
        public bool TryGetNeighbor(Vector2Int pos, TileSide side, out PlacedTile tile, PlacedTile preview = null) {
            Vector2Int neighborPosition = pos + _neighborOffsets[(int)side];
            if (preview != null && preview.Position == neighborPosition) {
                tile = preview;
                return true;
            }

            return TryGetTile(neighborPosition, out tile);
        }

        // Початкова плитка або витік завжди займає клітинку (0, 0).
        public bool TryPlaceStartingTile(TileData tile, int rotation = 0) {
            if (_tiles.Count != 0 || tile == null) return false;
            if (rotation < 0 || rotation > 3) return false;

            Vector2Int origin = Vector2Int.zero;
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
            if (tile == null) return false;
            if (rotation < 0 || rotation > 3) return false;
            if (_tiles.ContainsKey(pos)) return false;

            PlacedTile candidate = new PlacedTile(tile, pos, rotation);
            bool hasNeighbor = false;
            int riverConnections = 0;

            for (int i = 0; i < _neighborOffsets.Length; i++) {
                TileSide side = (TileSide)i;
                PlacedTile neighbor;
                if (!TryGetNeighbor(pos, side, out neighbor)) continue;

                hasNeighbor = true;
                TileSide neighborSide = Opposite(side);
                EdgeType edge = candidate.GetEdge(side);
                if (edge != neighbor.GetEdge(neighborSide)) return false;

                if (tile.Set == TileSet.River && edge == EdgeType.River) {
                    riverConnections++;
                    if (riverConnections > 1) return false;
                    if (MakesRiverUTurn(candidate, side, neighbor, neighborSide)) return false;
                }
            }

            // Річка приєднується до одного відкритого кінця, інакше утвориться розрив або петля.
            if (!hasNeighbor) return false;
            if (tile.Set == TileSet.River) return riverConnections == 1;
            return true;
        }

        // Кожну вільну клітинку поруч із полем перевіряємо один раз у всіх орієнтаціях.
        public List<(Vector2Int pos, int rotation)> GetValidPlacements(TileData tile) {
            var placements = new List<(Vector2Int pos, int rotation)>();
            HashSet<Vector2Int> checkedPositions = new HashSet<Vector2Int>();

            foreach (Vector2Int occupiedPosition in _tiles.Keys) {
                foreach (Vector2Int offset in _neighborOffsets) {
                    Vector2Int pos = occupiedPosition + offset;
                    if (_tiles.ContainsKey(pos)) continue;
                    if (checkedPositions.Contains(pos)) continue;
                    checkedPositions.Add(pos);

                    for (int rotation = 0; rotation < 4; rotation++) {
                        if (CanPlaceTile(tile, pos, rotation)) placements.Add((pos, rotation));
                    }
                }
            }

            return placements;
        }

        // Добудовує річку до озера під час підготовки партії.
        public List<PlacedTile> PlaceRiver(List<TileData> river, System.Random random) {
            List<PlacedTile> placed = new List<PlacedTile>(river.Count);
            if (!TryCompleteRiver(river, placed, random))
                throw new System.InvalidOperationException("Не вдалося викласти річку до озера.");

            return placed;
        }

        // Пробує допустимі ходи у випадковому порядку й відступає з глухого кута.
        private bool TryCompleteRiver(List<TileData> river, List<PlacedTile> placed, System.Random random) {
            if (placed.Count == river.Count) return true;

            TileData tile = river[placed.Count];
            var options = GetValidPlacements(tile);
            while (options.Count > 0) {
                int choice = random.Next(options.Count);
                var (position, rotation) = options[choice];
                options.RemoveAt(choice);

                PlacedTile riverTile = new PlacedTile(tile, position, rotation);
                _tiles.Add(position, riverTile);
                placed.Add(riverTile);
                // Пробуємо продовжити річку від щойно викладеної плитки.
                if (TryCompleteRiver(river, placed, random)) return true;

                // У глухому куті скасовуємо хід і пробуємо інший варіант.
                placed.RemoveAt(placed.Count - 1);
                _tiles.Remove(position);
            }

            return false;
        }

        // Порівнює два суміжні вигини в напрямку потоку від старої плитки до нової.
        private static bool MakesRiverUTurn(PlacedTile tile, TileSide entry, PlacedTile previous, TileSide previousExit) {
            TileSide previousEntry;
            TileSide exit;
            if (!TryFindOtherRiverSide(previous, previousExit, out previousEntry)) return false;
            if (!TryFindOtherRiverSide(tile, entry, out exit)) return false;

            int previousTurn = GetRiverTurn(previousEntry, previousExit);
            int turn = GetRiverTurn(entry, exit);
            return turn != 0 && turn == previousTurn;
        }

        // Витік та озеро мають лише одну річкову грань.
        private static bool TryFindOtherRiverSide(PlacedTile tile, TileSide connectedSide, out TileSide otherSide) {
            for (int i = 0; i < _neighborOffsets.Length; i++) {
                TileSide side = (TileSide)i;
                if (side == connectedSide) continue;
                if (tile.GetEdge(side) == EdgeType.River) {
                    otherSide = side;
                    return true;
                }
            }

            otherSide = TileSide.North;
            return false;
        }

        // Напрямок входу в плитку протилежний грані, з якої приходить вода.
        private static int GetRiverTurn(TileSide entry, TileSide exit) {
            return ((int)exit - (int)Opposite(entry) + 4) % 4;
        }

        public static TileSide Opposite(TileSide side) {
            return (TileSide)(((int)side + 2) % 4);
        }
    }
}
