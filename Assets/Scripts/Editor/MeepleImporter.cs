using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Carcassonne.Editor {
    // Створює або оновлює описи фігурок за спрайтами проєкту.
    public static class MeepleImporter {
        private const string SourceFolder = "Assets/Sprites/Figures";
        private const string OutputFolder = "Assets/Resources/Meeples";

        [MenuItem("Carcassonne/Import Meeples")]
        public static void ImportMeeples() {
            if (!AssetDatabase.IsValidFolder(SourceFolder)) {
                Debug.LogWarning($"Не знайдено папку зі спрайтами фігурок: {SourceFolder}.");
                return;
            }

            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");

            if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder("Assets/Resources", "Meeples");

            var guids = AssetDatabase.FindAssets(string.Empty, new[] { SourceFolder });
            int imported = 0;

            foreach (var guid in guids) {
                string sourcePath = AssetDatabase.GUIDToAssetPath(guid);
                if (sourcePath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && ImportMeeple(sourcePath)) imported++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"Імпортовано описів фігурок: {imported}.");
        }

        private static bool ImportMeeple(string sourcePath) {
            string name = Path.GetFileNameWithoutExtension(sourcePath);
            if (!TryReadMeeple(name, out var type, out var color)) {
                Debug.LogWarning($"Очікується назва meeple_<колір> або abbot_<колір>: {sourcePath}.");
                return false;
            }

            var sprites = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<Sprite>().ToArray();
            if (sprites.Length != 1) {
                Debug.LogWarning($"Очікується один Sprite у файлі {sourcePath}.");
                return false;
            }

            string assetPath = $"{OutputFolder}/{name}.asset";
            var existing = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (existing != null && !(existing is MeepleData)) {
                Debug.LogWarning($"Шлях зайнятий іншим типом асета: {assetPath}.");
                return false;
            }

            var meeple = existing as MeepleData;
            bool isNew = meeple == null;
            if (isNew) meeple = ScriptableObject.CreateInstance<MeepleData>();

            using var serialized = new SerializedObject(meeple);
            serialized.FindProperty("_sprite").objectReferenceValue = sprites[0];
            serialized.FindProperty("_type").intValue = (int)type;
            serialized.FindProperty("_color").intValue = (int)color;

            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (isNew) AssetDatabase.CreateAsset(meeple, assetPath);

            return true;
        }

        // Тип і колір читаємо з імені meeple_<color> або abbot_<color>.
        private static bool TryReadMeeple(string name, out MeepleType type, out PlayerColor color) {
            type = MeepleType.Normal;
            color = default;
            string[] parts = name.Split('_');
            if (parts.Length != 2) return false;

            switch (parts[0]) {
                case "meeple": type = MeepleType.Normal; break;
                case "abbot": type = MeepleType.Abbot; break;
                default: return false;
            }

            return Enum.TryParse(parts[1], ignoreCase: true, out color) &&
                string.Equals(Enum.GetName(typeof(PlayerColor), color), parts[1], StringComparison.OrdinalIgnoreCase);
        }
    }
}