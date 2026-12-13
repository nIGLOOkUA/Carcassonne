using System;
using UnityEngine;

namespace Carcassonne {
    // Спільний опис усіх копій плитки в початковій орієнтації.
    [CreateAssetMenu(fileName = "TileData", menuName = "Carcassonne/Плитка")]
    public class TileData : ScriptableObject {
        [SerializeField] private Sprite _sprite = null;
        [SerializeField] private TileSet _set = TileSet.Base;
        [SerializeField, Min(0)] private int _count = 0;

        [SerializeField] private EdgeType _north = EdgeType.Field;
        [SerializeField] private EdgeType _east = EdgeType.Field;
        [SerializeField] private EdgeType _south = EdgeType.Field;
        [SerializeField] private EdgeType _west = EdgeType.Field;

        [SerializeField] private FeatureSegment[] _segments = new FeatureSegment[0];

        public Sprite Sprite {
            get { return _sprite; }
        }
        public TileSet Set {
            get { return _set; }
        }
        public int Count {
            get { return _count; }
        }
        public FeatureSegment[] Segments {
            get { return _segments; }
        }

        // Повертає грань із початкового опису плитки.
        public EdgeType GetEdge(TileSide side) {
            switch (side) {
                case TileSide.North:
                    return _north;
                case TileSide.East:
                    return _east;
                case TileSide.South:
                    return _south;
                case TileSide.West:
                    return _west;
                default:
                    throw new ArgumentOutOfRangeException(nameof(side));
            }
        }
    }
}
