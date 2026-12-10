using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Carcassonne {
    // Обирає допустиму плитку та фігурку для поточного бота.
    internal sealed class BotPlayerController {
        private readonly Random _random;

        public BotPlayerController(Random random) {
            _random = random;
        }

        // Навіть одне миттєве очко важить більше за всі продовження на цій плитці.
        public (Vector2Int pos, int rotation) ChooseTile(int playerId, TileData tile,
            IReadOnlyList<(Vector2Int pos, int rotation)> placements, ScoreEvaluator scoring) {
            int pointsWeight = tile.Segments.Count + 1;
            int bestScore = 0;
            var choices = new List<(Vector2Int pos, int rotation)>();
            foreach (var placement in placements) {
                var preview = new PlacedTile(tile, placement.pos, placement.rotation);
                var (points, extensions) = scoring.EvaluatePlacement(playerId, preview);
                int score = points * pointsWeight + extensions;
                if (score > bestScore) {
                    bestScore = score;
                    choices.Clear();
                }

                if (score == bestScore) choices.Add(placement);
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
