using System;
using System.Collections.Generic;
using UnityEngine;

namespace Carcassonne
{
    // Спільний опис усіх копій плитки в початковій орієнтації.
    [CreateAssetMenu(fileName = "TileData", menuName = "Carcassonne/Плитка")]
    public sealed class TileData : ScriptableObject
    {
        [SerializeField] private Sprite _sprite = null;
        [SerializeField] private TileSet _set = TileSet.Base;
        [SerializeField, Min(0)] private int _count = 0;

        [SerializeField] private EdgeType _north = EdgeType.Field;
        [SerializeField] private EdgeType _east = EdgeType.Field;
        [SerializeField] private EdgeType _south = EdgeType.Field;
        [SerializeField] private EdgeType _west = EdgeType.Field;

        [SerializeField] private FeatureSegment[] _segments = Array.Empty<FeatureSegment>();

        public Sprite Sprite => _sprite;
        public TileSet Set => _set;
        public int Count => _count;
        public IReadOnlyList<FeatureSegment> Segments => _segments;

        // Повертає грань із початкового опису плитки.
        public EdgeType GetEdge(TileSide side) => side switch
        {
            TileSide.North => _north,
            TileSide.East => _east,
            TileSide.South => _south,
            TileSide.West => _west,
            _ => throw new ArgumentOutOfRangeException(nameof(side))
        };
    }
}