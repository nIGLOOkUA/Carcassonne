using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Carcassonne {
    // Обирає позицію й поворот плитки та фігурку для поточного бота.
    public class BotPlayerController {
        private Random _random;

        public BotPlayerController(Random random) {
            _random = random;
        }

        // Кожна допустима пара з найвищим пріоритетом має однаковий шанс.
        public (Vector2Int pos, int rotation) ChooseTile(int playerId, TileData tile,
            List<(Vector2Int pos, int rotation)> placements, ScoreEvaluator scoring) {
            ScoreEvaluator.PlacementPriority bestPriority = ScoreEvaluator.PlacementPriority.Any;
            var choices = new List<(Vector2Int pos, int rotation)>();
            foreach (var placement in placements) {
                PlacedTile preview = new PlacedTile(tile, placement.pos, placement.rotation);
                ScoreEvaluator.PlacementPriority priority = scoring.GetPlacementPriority(playerId, preview);
                if (priority > bestPriority) {
                    bestPriority = priority;
                    choices.Clear();
                }

                if (priority == bestPriority) choices.Add(placement);
            }

            return choices[_random.Next(choices.Count)];
        }

        // Усі варіанти перевірені машиною станів після викладання плитки.
        public bool TryChooseMeeple(List<(int segmentIndex, MeepleType type)> options,
            out (int segmentIndex, MeepleType type) selected) {
            if (options.Count == 0) {
                selected = (-1, MeepleType.Normal);
                return false;
            }

            selected = options[_random.Next(options.Count)];
            return true;
        }
    }
}
