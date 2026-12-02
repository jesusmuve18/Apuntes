using UnityEditor;

namespace Totem.EditorTools
{
    /// <summary>
    /// Importa los planos tal cual: sin reescalarlos a potencia de dos (deformaría las proporciones
    /// del mapa 3D), sin mipmaps y sin compresión, para que se lean nítidos en la pantalla grande.
    /// </summary>
    public class TotemPlanImport : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Resources/Totem/plans/")) return;
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
