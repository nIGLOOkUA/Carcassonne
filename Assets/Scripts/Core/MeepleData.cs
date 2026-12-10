using UnityEngine;

namespace Carcassonne {
    // Кольори фігурок, доступні гравцям.
    public enum PlayerColor {
        Black,
        Red,
        Green,
        Blue,
        Yellow
    }

    // Спільний опис спрайта фігурок одного типу й кольору.
    [CreateAssetMenu(fileName = "MeepleData", menuName = "Carcassonne/Фігурка")]
    public sealed class MeepleData : ScriptableObject {
        [SerializeField] private Sprite _sprite = null;
        [SerializeField] private MeepleType _type = MeepleType.Normal;
        [SerializeField] private PlayerColor _color = PlayerColor.Black;

        public Sprite Sprite => _sprite;
        public MeepleType Type => _type;
        public PlayerColor Color => _color;
    }
}
