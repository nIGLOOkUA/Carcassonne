using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Carcassonne {
    // Показує запаси, очки за категоріями та фігурки на доріжці 0–49.
    public sealed class ScoreboardUI : MonoBehaviour {
        [Serializable]
        private sealed class PlayerRow {
            [SerializeField] public GameObject Root;
            [SerializeField] public Image Meeple;
            [SerializeField] public Text Name;
            [SerializeField] public Text Reserve;
            [SerializeField] public Text Total;
        }

        [Serializable]
        private sealed class ResultRow {
            [SerializeField] public GameObject Root;
            [SerializeField] public Image Background;
            [SerializeField] public Image Meeple;
            [SerializeField] public Text Name;
            [SerializeField] public Text Roads;
            [SerializeField] public Text Cities;
            [SerializeField] public Text Cloisters;
            [SerializeField] public Text Farms;
            [SerializeField] public Text DuringPlay;
            [SerializeField] public Text FinalScoring;
            [SerializeField] public Text Total;
        }

        [Serializable]
        private sealed class TrackRow {
            [SerializeField] public GameObject Root;
            [SerializeField] public Image Token;
            [SerializeField] public Image Meeple;
            [SerializeField] public Text Label;
        }

        [SerializeField] private PlayerRow[] _players;
        [SerializeField] private ResultRow[] _results;
        [SerializeField] private TrackRow[] _trackRows;
        [SerializeField] private Text _winner;
        private static readonly Color _active = new Color32(109, 71, 40, 255);
        private static readonly Color _inactive = new Color32(59, 38, 24, 255);
        private static readonly Color _gold = new Color32(242, 193, 78, 255);
        private static readonly Color _cream = new Color32(245, 239, 230, 255);
        private const float TrackWidth = 650f;
        private const float TrackHeight = 449f;
        private const float TrackCellWidth = 58f;

        // Центри клітинок на наявному зображенні планшета, 650 × 449.
        private static readonly Vector2Int[] _scorePositions = {
            new(580, 389), new(482, 386), new(420, 382), new(354, 383), new(298, 385),
            new(239, 390), new(181, 391), new(115, 395), new(65, 374), new(37, 324),
            new(35, 246), new(29, 183), new(31, 132), new(38, 96), new(77, 61),
            new(139, 40), new(193, 32), new(235, 35), new(296, 34), new(345, 37),
            new(403, 31), new(449, 29), new(498, 28), new(541, 27), new(585, 30),
            new(619, 76), new(609, 116), new(590, 147), new(530, 134), new(470, 136),
            new(424, 137), new(367, 134), new(317, 137), new(269, 137), new(229, 139),
            new(194, 136), new(147, 169), new(125, 201), new(130, 247), new(179, 241),
            new(239, 249), new(282, 243), new(333, 233), new(378, 234), new(426, 236),
            new(474, 229), new(519, 230), new(560, 227), new(612, 244), new(607, 283)
        };

        public void Render(GameView view) {
            var game = view.Game;
            for (int id = 0; id < _players.Length; id++) {
                var row = _players[id];
                bool visible = id < game.PlayerColors.Count;
                row.Root.SetActive(visible);
                if (!visible) continue;

                row.Name.color = !game.ResultsReady && id == game.CurrentPlayerId ? _gold : _cream;
                row.Meeple.sprite = view.FigureSprite(game.PlayerColors[id]);
                row.Name.text = PlayerName(id);
                row.Reserve.text = $"Міпли {game.GetAvailableMeeples(id, MeepleType.Normal)}";
                if (game.ExpansionsEnabled) row.Reserve.text += $"  ·  Абат {game.GetAvailableMeeples(id, MeepleType.Abbot)}";
                row.Total.text = game.GetScore(id).ToString();
            }
        }

        // Кожен стовпець містить очки за відповідний тип об’єктів за всю партію.
        public void RenderResults(GameView view) {
            var game = view.Game;
            int highest = 0;
            for (int id = 0; id < game.PlayerColors.Count; id++) highest = Mathf.Max(highest, game.GetScore(id));

            var winners = new List<string>();
            for (int id = 0; id < _results.Length; id++) {
                var row = _results[id];
                bool visible = id < game.PlayerColors.Count;
                row.Root.SetActive(visible);
                if (!visible) continue;

                int total = game.GetScore(id);
                bool isWinner = total == highest;
                if (isWinner) winners.Add(PlayerName(id));

                row.Background.color = isWinner ? _active : _inactive;
                row.Meeple.sprite = view.FigureSprite(game.PlayerColors[id]);
                row.Name.text = PlayerName(id);
                row.Roads.text = game.GetFeatureScore(id, FeatureType.Path).ToString();
                row.Cities.text = game.GetFeatureScore(id, FeatureType.City).ToString();
                row.Cloisters.text = (game.GetFeatureScore(id, FeatureType.Cloister) + game.GetFeatureScore(id, FeatureType.Garden)).ToString();
                row.Farms.text = game.GetFeatureScore(id, FeatureType.Field).ToString();
                int duringPlay = game.GetTurnScore(id);
                row.DuringPlay.text = duringPlay.ToString();
                row.FinalScoring.text = (total - duringPlay).ToString();
                row.Total.text = total.ToString();
            }
            _winner.text = winners.Count == 1 ? $"Переможець  ·  {winners[0]}" : $"Спільна перемога  ·  {string.Join(", ", winners)}";
        }

        // Ставимо фігурку на поділку; під планшетом показуємо лише імена.
        public void RenderTrack(GameView view) {
            var game = view.Game;
            for (int id = 0; id < _trackRows.Length; id++) {
                var row = _trackRows[id];
                bool visible = id < game.PlayerColors.Count;
                row.Root.SetActive(visible);
                row.Token.gameObject.SetActive(visible);
                if (!visible) continue;

                int score = game.GetScore(id);
                int slot = score % _scorePositions.Length;
                int overlap = 0;
                for (int other = 0; other < id; other++) {
                    if (game.GetScore(other) % _scorePositions.Length == slot) overlap++;
                }

                var center = _scorePositions[slot];
                var anchor = new Vector2((center.x - 5 + overlap * 8) / TrackWidth, 1f - center.y / TrackHeight);
                // Пропорційні прив’язки масштабують фігурку разом із планшетом.
                float radius = TrackCellWidth * GameView.MeepleSizeInTiles / 2f;
                var halfSize = new Vector2(radius / TrackWidth, radius / TrackHeight);
                row.Token.rectTransform.anchorMin = anchor - halfSize;
                row.Token.rectTransform.anchorMax = anchor + halfSize;
                row.Token.rectTransform.offsetMin = Vector2.zero;
                row.Token.rectTransform.offsetMax = Vector2.zero;
                row.Token.sprite = row.Meeple.sprite = view.FigureSprite(game.PlayerColors[id]);
                row.Label.text = PlayerName(id);
            }
        }

        public static string PlayerName(int id) => id == 0 ? "Ви" : $"Бот {id}";
    }
}
