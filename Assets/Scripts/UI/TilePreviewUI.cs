using UnityEngine;
using UnityEngine.UI;

namespace Carcassonne {
    // Показує витягнуту плитку в тій самій орієнтації, що й на полі.
    public sealed class TilePreviewUI : MonoBehaviour {
        [SerializeField] private Image _art;
        [SerializeField] private Text _remaining;
        [SerializeField] private Button _rotateCounterclockwise;
        [SerializeField] private Button _rotateClockwise;

        public void Bind(GameView gameView) {
            _rotateCounterclockwise.onClick.AddListener(() => gameView.Rotate(-1));
            _rotateClockwise.onClick.AddListener(() => gameView.Rotate(1));
        }

        public void Render(GameStateMachine game, bool canRotate) {
            var tile = game.DrawnTile ?? game.TurnTile?.Data;
            int rotation = game.DrawnTile != null ? game.Rotation : game.TurnTile?.Rotation ?? 0;
            _art.sprite = tile?.Sprite;
            _art.enabled = _art.sprite != null;
            _art.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f * rotation);
            _remaining.text = $"У колоді  ·  {game.RemainingTiles}";
            _rotateClockwise.interactable = canRotate;
            _rotateCounterclockwise.interactable = canRotate;
        }
    }
}
