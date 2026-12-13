using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Carcassonne {
    // Показує запаси, очки за категоріями та фігурки на доріжці 0–49.
    public class ScoreboardUI : MonoBehaviour {
        [Serializable]
        private class PlayerRow {
            [SerializeField] public GameObject Root;
            [SerializeField] public Image Meeple;
            [SerializeField] public TMP_Text Name;
            [SerializeField] public TMP_Text Reserve;
            [SerializeField] public TMP_Text Total;
        }

        [Serializable]
        private class ResultRow {
            [SerializeField] public GameObject Root;
            [SerializeField] public Image Meeple;
            [SerializeField] public TMP_Text Name;
            [SerializeField] public TMP_Text Roads;
            [SerializeField] public TMP_Text Cities;
            [SerializeField] public TMP_Text Cloisters;
            [SerializeField] public TMP_Text Farms;
            [SerializeField] public TMP_Text DuringPlay;
            [SerializeField] public TMP_Text FinalScoring;
            [SerializeField] public TMP_Text Total;
        }

        [Serializable]
        private class TrackRow {
            [SerializeField] public GameObject Root;
            [SerializeField] public Image Token;
            [SerializeField] public Image Meeple;
            [SerializeField] public TMP_Text Label;
        }

        [SerializeField] private PlayerRow[] _players;
        [SerializeField] private ResultRow[] _results;
        [SerializeField] private TrackRow[] _trackRows;
        [SerializeField] private TMP_Text _winner;
        private static Color _gold = new Color32(242, 193, 78, 255);
        private static Color _cream = new Color32(245, 239, 230, 255);
        private const float TrackWidth = 650f;
        private const float TrackHeight = 449f;
        private const float MaxTokenSize = 26f;

        // Центр і сторона квадрата для фішок на кожній поділці зображення 650 × 449.
        // Координати відлічуються від лівого верхнього кута зображення.
        private static (int X, int Y, int Size)[] _scorePositions = {
            (580, 387, 62), (483, 385, 48), (423, 383, 52), (362, 384, 52), (300, 383, 48),
            (243, 385, 48), (181, 390, 48), (112, 398, 44), (52, 366, 42), (35, 302, 40),
            (41, 248, 42), (35, 188, 42), (41, 138, 40), (50, 92, 29), (85, 61, 32),
            (144, 46, 42), (189, 41, 38), (244, 47, 46), (298, 42, 39), (346, 45, 38),
            (395, 45, 40), (446, 42, 38), (495, 40, 38), (541, 37, 36), (591, 37, 38),
            (625, 84, 32), (616, 128, 25), (583, 151, 26), (511, 133, 39), (464, 142, 38),
            (413, 147, 40), (369, 145, 38), (317, 150, 36), (274, 149, 34), (232, 145, 28),
            (198, 153, 35), (149, 167, 26), (143, 205, 31), (136, 251, 31), (181, 259, 39),
            (238, 263, 41), (285, 253, 36), (332, 248, 40), (382, 246, 35), (425, 246, 36),
            (474, 244, 42), (520, 239, 37), (565, 231, 34), (613, 249, 33), (610, 293, 34)
        };

        // Схеми для 1–5 фішок. Розмір і зміщення задані в частках сторони квадрата.
        private static (float TokenSize, Vector2[] Offsets)[] _tokenLayouts = {
            (0.8f, new Vector2[] { Vector2.zero }),
            (0.41f, new Vector2[] { new Vector2(-0.24f, 0f), new Vector2(0.24f, 0f) }),
            (0.36f, new Vector2[] { new Vector2(-0.24f, 0.15f), new Vector2(0.24f, 0.15f), new Vector2(0f, -0.3f) }),
            (0.41f, new Vector2[] { new Vector2(-0.24f, -0.24f), new Vector2(0.24f, -0.24f),
                new Vector2(-0.24f, 0.24f), new Vector2(0.24f, 0.24f) }),
            (0.29f, new Vector2[] { new Vector2(-0.315f, -0.315f), new Vector2(0.315f, -0.315f), Vector2.zero,
                new Vector2(-0.315f, 0.315f), new Vector2(0.315f, 0.315f) })
        };

        public void Render(GameManager view) {
            GameStateMachine game = view.Game;
            for (int id = 0; id < _players.Length; id++) {
                PlayerRow row = _players[id];
                bool visible = id < game.PlayerColors.Count;
                row.Root.SetActive(visible);
                if (!visible) continue;

                if (!game.ResultsReady && id == game.CurrentPlayerId) row.Name.color = _gold;
                else row.Name.color = _cream;
                row.Total.color = row.Name.color;
                row.Meeple.sprite = view.FigureSprite(game.PlayerColors[id]);
                row.Name.text = PlayerName(id);
                row.Reserve.text = $"Підданці: {game.GetAvailableMeeples(id, MeepleType.Normal)}";
                if (game.ExpansionsEnabled) row.Reserve.text += $"  ·  Абати: {game.GetAvailableMeeples(id, MeepleType.Abbot)}";
                row.Total.text = game.GetScore(id).ToString();
            }
        }

        // Кожен стовпець містить очки за відповідний тип об’єктів за всю партію.
        public void RenderResults(GameManager view) {
            GameStateMachine game = view.Game;
            int highest = 0;
            for (int id = 0; id < game.PlayerColors.Count; id++) highest = Mathf.Max(highest, game.GetScore(id));

            List<string> winners = new List<string>();
            for (int id = 0; id < _results.Length; id++) {
                ResultRow row = _results[id];
                bool visible = id < game.PlayerColors.Count;
                row.Root.SetActive(visible);
                if (!visible) continue;

                int total = game.GetScore(id);
                if (total == highest) winners.Add(PlayerName(id));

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
            if (winners.Count == 1) _winner.text = $"Переможець  ·  {winners[0]}";
            else _winner.text = $"Спільна перемога  ·  {string.Join(", ", winners)}";
        }

        // Ставимо фігурку на поділку; під планшетом показуємо лише імена.
        public void RenderTrack(GameManager view) {
            GameStateMachine game = view.Game;
            for (int id = 0; id < _trackRows.Length; id++) {
                TrackRow row = _trackRows[id];
                bool visible = id < game.PlayerColors.Count;
                row.Root.SetActive(visible);
                row.Token.gameObject.SetActive(visible);
                if (!visible) continue;

                int slot = game.GetScore(id) % _scorePositions.Length;
                int tokenCount = 0;
                int tokenIndex = 0;
                for (int other = 0; other < game.PlayerColors.Count; other++) {
                    if (game.GetScore(other) % _scorePositions.Length != slot) continue;

                    tokenCount++;
                    if (other < id) tokenIndex++;
                }

                var (x, y, cellSize) = _scorePositions[slot];
                var (tokenSize, offsets) = _tokenLayouts[tokenCount - 1];
                Vector2 center = new Vector2(x, y) + offsets[tokenIndex] * cellSize;
                Vector2 anchor = new Vector2(center.x / TrackWidth, 1f - center.y / TrackHeight);
                // Пропорційні прив’язки масштабують фігурку разом із планшетом.
                float radius = Mathf.Min(MaxTokenSize, tokenSize * cellSize) / 2f;
                Vector2 halfSize = new Vector2(radius / TrackWidth, radius / TrackHeight);
                row.Token.rectTransform.anchorMin = anchor - halfSize;
                row.Token.rectTransform.anchorMax = anchor + halfSize;
                row.Token.rectTransform.offsetMin = Vector2.zero;
                row.Token.rectTransform.offsetMax = Vector2.zero;
                row.Token.sprite = row.Meeple.sprite = view.FigureSprite(game.PlayerColors[id]);
                row.Label.text = PlayerName(id);
            }
        }

        public static string PlayerName(int id) {
            if (id == 0) return "Ви";
            return $"Бот {id}";
        }
    }
}
