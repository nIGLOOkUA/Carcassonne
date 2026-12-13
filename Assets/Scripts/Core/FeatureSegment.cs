using System;
using UnityEngine;

namespace Carcassonne {
    // Місце, де сегмент доходить до грані або її підзони.
    [Serializable]
    public class SegmentConnection {
        [SerializeField] private TileSide _side;
        [SerializeField] private EdgeZone _zone;

        public TileSide Side {
            get { return _side; }
        }
        public EdgeZone Zone {
            get { return _zone; }
        }

        public SegmentConnection(TileSide side, EdgeZone zone) {
            _side = side;
            _zone = zone;
        }
    }

    // Один зв'язаний об'єкт на плитці. Його виходи на грані належать одній групі.
    [Serializable]
    public class FeatureSegment {
        [SerializeField] private FeatureType _type = FeatureType.Path;
        [SerializeField, Min(0)] private int _shields = 0;
        [SerializeField] private Vector2 _meeplePosition = Vector2.zero;
        [SerializeField] private SegmentConnection[] _connections =
            new SegmentConnection[0];
        [SerializeField] private bool _hasFarm;
        // Індекси міських сегментів цієї плитки, чиї мури межують із полем.
        [SerializeField] private int[] _adjacentCitySegments = new int[0];

        public FeatureType Type {
            get { return _type; }
        }
        public int Shields {
            get { return _shields; }
        }
        // Координати відносно центра плитки, вісь Y спрямована вгору.
        public Vector2 MeeplePosition {
            get { return _meeplePosition; }
        }
        public SegmentConnection[] Connections {
            get { return _connections; }
        }
        public bool HasFarm {
            get { return _hasFarm; }
        }
        public int[] AdjacentCitySegments {
            get { return _adjacentCitySegments; }
        }
    }
}
