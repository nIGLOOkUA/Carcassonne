namespace Carcassonne {
    // Тип місцевості по центру грані плитки.
    public enum EdgeType {
        Field,
        Path,
        City,
        River
    }

    // Порядок граней за годинниковою стрілкою від верхньої.
    public enum TileSide {
        North,
        East,
        South,
        West
    }

    public enum FeatureType {
        Path,
        City,
        Field,
        Cloister,
        Garden,
        River
    }

    public enum TileSet {
        Base,
        River,
        Abbot
    }

    // Підзони йдуть уздовж краю плитки за годинниковою стрілкою.
    // Наприклад, на північній грані CounterClockwise ліворуч, а Clockwise праворуч.
    public enum EdgeZone {
        Center,
        CounterClockwise,
        Clockwise
    }
}
