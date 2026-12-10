using System;
using System.Collections.Generic;
using UnityEngine;

namespace Carcassonne
{
    // Місце, де сегмент доходить до грані або її підзони.
    [Serializable]
    public struct SegmentConnection
    {
        [SerializeField] private TileSide _side;
        [SerializeField] private EdgeZone _zone;

        public TileSide Side => _side;
        public EdgeZone Zone => _zone;

        public SegmentConnection(TileSide side, EdgeZone zone)
        {
            _side = side;
            _zone = zone;
        }
    }

    // Один зв'язаний об'єкт на плитці. Його виходи на грані належать одній групі.
    [Serializable]
    public sealed class FeatureSegment
    {
        [SerializeField] private FeatureType _type = FeatureType.Road;
        [SerializeField, Min(0)] private int _shields = 0;
        [SerializeField] private Vector2 _meeplePosition = Vector2.zero;
        [SerializeField] private SegmentConnection[] _connections = Array.Empty<SegmentConnection>();

        public FeatureType Type => _type;
        public int Shields => _shields;
        // Координати відносно центра плитки, вісь Y спрямована вгору.
        public Vector2 MeeplePosition => _meeplePosition;
        public IReadOnlyList<SegmentConnection> Connections => _connections;
    }
}