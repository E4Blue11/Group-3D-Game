using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor tool: Tools > Arena > Apply Wall Textures + Night Sky
// Sets up the generated textures, makes the materials, puts them on the walls/cover/floor,
// sets the night sky and the fog. Safe to run again (it just updates everything).
public static class ArenaLookSetup
{
    const string TextureFolder = "Assets/Textures/Arena/";
    const string MaterialFolder = "Assets/Materials/Arena";

    // one texture tile covers 2 x 2 meters
    static readonly Vector2 WallTiling = new Vector2(15f, 2f);   // walls are 30 x 4
    static readonly Vector2 CoverTiling = new Vector2(2f, 1f);   // cover blocks are 4 x 2
    static readonly Vector2 FloorTiling = new Vector2(7.5f, 7.5f); // floor is 30 x 30, one tile = 4 x 4 m

    // dark, thin fog so the far side of the arena fades into black
    static readonly Color FogColor = new Color(0.015f, 0.018f, 0.025f);
    const float FogDensity = 0.06f;

    [MenuItem("Tools/Arena/Apply Wall Textures + Night Sky")]
    public static void Apply()
    {
        // texture import settings
        SetupTexture(TextureFolder + "T_ArenaWall_Albedo.png", false);
        SetupTexture(TextureFolder + "T_ArenaWall_Normal.png", true);
        SetupSkyTexture(TextureFolder + "T_NightSky.png");
        SetupTexture(TextureFolder + "T_ArenaFloor_Albedo.png", false);
        SetupTexture(TextureFolder + "T_ArenaFloor_Normal.png", true);

        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "T_ArenaWall_Albedo.png");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "T_ArenaWall_Normal.png");
        Texture2D skyTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "T_NightSky.png");
        Texture2D floorAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "T_ArenaFloor_Albedo.png");
        Texture2D floorNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + "T_ArenaFloor_Normal.png");

        if (albedo == null || normal == null || skyTexture == null || floorAlbedo == null || floorNormal == null)
        {
            Debug.LogError("ArenaLookSetup: textures not found in " + TextureFolder);
            return;
        }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Shader panoramic = Shader.Find("Skybox/Panoramic");

        if (lit == null || panoramic == null)
        {
            Debug.LogError("ArenaLookSetup: couldn't find the URP Lit or Skybox/Panoramic shader.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "Arena");

        // materials
        Material wall = GetOrCreateMaterial(MaterialFolder + "/M_ArenaWall.mat", lit);
        SetupWallMaterial(wall, albedo, normal, WallTiling);

        Material cover = GetOrCreateMaterial(MaterialFolder + "/M_ArenaCover.mat", lit);
        SetupWallMaterial(cover, albedo, normal, CoverTiling);

        Material floor = GetOrCreateMaterial(MaterialFolder + "/M_ArenaFloor.mat", lit);
        SetupWallMaterial(floor, floorAlbedo, floorNormal, FloorTiling);
        floor.SetFloat("_Smoothness", 0.25f);   // a little shinier, like damp concrete

        Material sky = GetOrCreateMaterial(MaterialFolder + "/M_NightSky.mat", panoramic);
        sky.SetTexture("_MainTex", skyTexture);
        sky.SetFloat("_Mapping", 1f);       // latitude-longitude layout
        sky.SetFloat("_ImageType", 0f);     // full 360
        sky.EnableKeyword("_MAPPING_LATITUDE_LONGITUDE_LAYOUT");
        sky.DisableKeyword("_MAPPING_6_FRAMES_LAYOUT");
        sky.SetFloat("_Exposure", 1f);
        sky.SetFloat("_Rotation", 0f);
        EditorUtility.SetDirty(sky);

        // put the materials on the walls and cover in the open scene
        int walls = 0;
        int covers = 0;
        int floors = 0;

        foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>())
        {
            string objectName = r.gameObject.name;

            if (objectName.EndsWith("Wall"))
            {
                Undo.RecordObject(r, "Apply arena wall material");
                r.sharedMaterial = wall;
                walls++;
            }
            else if (objectName.StartsWith("Cover"))
            {
                Undo.RecordObject(r, "Apply arena cover material");
                r.sharedMaterial = cover;
                covers++;
            }
            else if (objectName == "ArenaFloor")
            {
                Undo.RecordObject(r, "Apply arena floor material");
                r.sharedMaterial = floor;
                floors++;
            }
        }

        // night sky (ambient light is left alone so the arena stays dark)
        RenderSettings.skybox = sky;
        DynamicGI.UpdateEnvironment();

        // fog
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogDensity = FogDensity;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log("Arena look applied: " + walls + " walls, " + covers + " cover blocks, " + floors +
                  " floor, night sky and fog set. Save the scene (Ctrl+S) to keep it.");
    }

    static void SetupTexture(string path, bool isNormalMap)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

        if (importer == null)
            return;

        importer.textureType = isNormalMap
            ? TextureImporterType.NormalMap
            : TextureImporterType.Default;

        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
    }

    static void SetupSkyTexture(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;

        if (importer == null)
            return;

        importer.textureType = TextureImporterType.Default;
        importer.wrapModeU = TextureWrapMode.Repeat;   // no seam where the panorama wraps around
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;                // mipmaps cause a visible seam on panoramas
        importer.maxTextureSize = 4096;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }

    static Material GetOrCreateMaterial(string path, Shader shader)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else if (material.shader != shader)
        {
            material.shader = shader;
        }

        return material;
    }

    static void SetupWallMaterial(Material material, Texture2D albedo, Texture2D normal, Vector2 tiling)
    {
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BaseMap", albedo);
        material.SetTextureScale("_BaseMap", tiling);
        material.mainTexture = albedo;
        material.mainTextureScale = tiling;

        material.SetTexture("_BumpMap", normal);
        material.SetFloat("_BumpScale", 1f);
        material.EnableKeyword("_NORMALMAP");

        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Smoothness", 0.15f);

        EditorUtility.SetDirty(material);
    }
}
