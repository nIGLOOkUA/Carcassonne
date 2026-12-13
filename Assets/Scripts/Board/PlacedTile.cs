using System;
using UnityEngine;

namespace Carcassonne {
    // Плитка на сітці з власною позицією та поворотом.
    public class PlacedTile {
        public TileData Data { get; }
        public Vector2Int Position { get; }
        public int Rotation { get; }
        public int RotationDegrees {
            get { return Rotation * 90; }
        }

        public PlacedTile(TileData data, Vector2Int position, int rotation) {
            if (data == null) throw new ArgumentNullException(nameof(data));

            if (rotation < 0 || rotation > 3) throw new ArgumentOutOfRangeException(nameof(rotation));

            Data = data;
            Position = position;
            Rotation = rotation;
        }

        // Щоб прочитати грань на полі, обертаємо її назад до орієнтації асета.
        public EdgeType GetEdge(TileSide side) {
            if ((int)side < 0 || (int)side > 3) throw new ArgumentOutOfRangeException(nameof(side));

            TileSide originalSide = (TileSide)(((int)side - Rotation + 4) % 4);
            return Data.GetEdge(originalSide);
        }

        // Підзона рухається разом із гранню, її положення відносно грані зберігається.
        public SegmentConnection GetConnection(int segmentIndex, int connectionIndex) {
            SegmentConnection connection = Data.Segments[segmentIndex].Connections[connectionIndex];
            TileSide rotatedSide = (TileSide)(((int)connection.Side + Rotation) % 4);
            return new SegmentConnection(rotatedSide, connection.Zone);
        }

        // Повертає локальну точку навколо центра плитки за годинниковою стрілкою.
        public Vector2 GetMeeplePosition(int segmentIndex) {
            Vector2 position = Data.Segments[segmentIndex].MeeplePosition;
            switch (Rotation) {
                case 1:
                    return new Vector2(position.y, -position.x);
                case 2:
                    return new Vector2(-position.x, -position.y);
                case 3:
                    return new Vector2(-position.y, position.x);
                default:
                    return position;
            }
        }
    }
}
