using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Carcassonne {
    // Обирає позицію й поворот плитки та фігурку для поточного бота.
    internal sealed class BotPlayerController {
        private readonly Random _random;

        public BotPlayerController(Random random) {
            _random = random;
        }

        // Кожна допустима пара з найвищим пріоритетом має однаковий шанс.
        public (Vector2Int pos, int rotation) ChooseTile(int playerId, TileData tile,
            IReadOnlyList<(Vector2Int pos, int rotation)> placements, ScoreEvaluator scoring) {
            var bestPriority = ScoreEvaluator.PlacementPriority.Any;
            var choices = new List<(Vector2Int pos, int rotation)>();
            foreach (var placement in placements) {
                var preview = new PlacedTile(tile, placement.pos, placement.rotation);
                var priority = scoring.GetPlacementPriority(playerId, preview);
                if (priority > bestPriority) {
                    bestPriority = priority;
                    choices.Clear();
                }

                if (priority == bestPriority) choices.Add(placement);
            }

            return choices[_random.Next(choices.Count)];
        }

        // Усі варіанти перевірені машиною станів після викладання плитки.
        public (int segmentIndex, MeepleType type)? ChooseMeeple(
            IReadOnlyList<(int segmentIndex, MeepleType type)> options) {
            if (options.Count == 0) return null;

            return options[_random.Next(options.Count)];
        }
    }
}
