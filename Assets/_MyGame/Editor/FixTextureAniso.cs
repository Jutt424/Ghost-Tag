using UnityEngine;
using UnityEditor;

public static class FixTextureAniso
{
    [MenuItem("Tools/Fix Texture Anisotropic (Hospital Pack)")]
    public static void Run()
    {
        string[] folders = new[] { "Assets/_MyGame" };
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", folders);

        int changed = 0;
        int skipped = 0;

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { skipped++; continue; }

            bool dirty = false;

            // Set aniso level to 4 for all textures (was 0 or 1 by default)
            if (importer.anisoLevel < 4)
            {
                importer.anisoLevel = 4;
                dirty = true;
            }

            // Ensure mipmaps are enabled
            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                dirty = true;
            }

            // Use Trilinear filter mode for smoother mip transitions
            if (importer.filterMode != FilterMode.Trilinear)
            {
                importer.filterMode = FilterMode.Trilinear;
                dirty = true;
            }

            if (dirty)
            {
                importer.SaveAndReimport();
                changed++;
            }
            else
            {
                skipped++;
            }
        }

        Debug.Log($"[FixTextureAniso] Done. Changed: {changed}, Already OK: {skipped}");
        EditorUtility.DisplayDialog("Texture Fix Complete",
            $"Updated {changed} textures.\n{skipped} already had correct settings.", "OK");
    }
}
