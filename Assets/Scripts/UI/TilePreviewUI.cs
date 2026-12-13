using UnityEngine;
using UnityEngine.UI;

namespace Carcassonne {
    // Показує витягнуту плитку в тій самій орієнтації, що й на полі.
    public class TilePreviewUI : MonoBehaviour {
        [SerializeField] private Image _art;
        [SerializeField] private Button _rotateCounterclockwise;
        [SerializeField] private Button _rotateClockwise;

        public void Bind(GameManager gameManager) {
            _rotateCounterclockwise.onClick.AddListener(() => gameManager.Rotate(-1));
            _rotateClockwise.onClick.AddListener(() => gameManager.Rotate(1));
        }

        public void Render(GameStateMachine game, bool canRotate) {
            TileData tile = game.DrawnTile;
            int rotation = 0;
            if (tile != null) {
                rotation = game.Rotation;
            }
            else if (game.TurnTile != null) {
                tile = game.TurnTile.Data;
                rotation = game.TurnTile.Rotation;
            }

            if (tile != null) _art.sprite = tile.Sprite;
            else _art.sprite = null;
            _art.enabled = _art.sprite != null;
            _art.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f * rotation);
            _rotateClockwise.interactable = canRotate;
            _rotateCounterclockwise.interactable = canRotate;
        }
    }
}
