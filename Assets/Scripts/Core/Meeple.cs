namespace Carcassonne {
    public enum MeepleType {
        Normal,
        Abbot
    }

    // Фігурка на полі зберігає тип і власника.
    public readonly struct Meeple {
        public int PlayerId { get; }
        public MeepleType Type { get; }

        public Meeple(int playerId, MeepleType type) {
            PlayerId = playerId;
            Type = type;
        }
    }
}
