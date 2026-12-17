using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor only.
// 1. Pressing Play always starts from the main menu (turn off with Tools > Play From Main Menu).
// 2. Makes sure MainMenu is the first scene in the build, so the built game opens on the title screen.
[InitializeOnLoad]
public static class PlayFromMainMenu
{
    const string MenuPath = "Tools/Play From Main Menu";
    const string PrefKey = "PlayFromMainMenu";
    const string MainMenuPath = "Assets/Scenes/MainMenu.unity";

    static PlayFromMainMenu()
    {
        // wait until the editor has finished loading
        EditorApplication.delayCall += Apply;
    }

    static bool Enabled
    {
        get => EditorPrefs.GetBool(PrefKey, true);
        set => EditorPrefs.SetBool(PrefKey, value);
    }

    [MenuItem(MenuPath)]
    static void Toggle()
    {
        Enabled = !Enabled;
        Apply();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return true;
    }

    static void Apply()
    {
        SceneAsset mainMenu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuPath);

        // Play button starts on the title screen
        EditorSceneManager.playModeStartScene = Enabled ? mainMenu : null;

        MakeMainMenuFirstInBuild();
    }

    static void MakeMainMenuFirstInBuild()
    {
        List<EditorBuildSettingsScene> scenes =
            new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        int index = scenes.FindIndex(s => s.path == MainMenuPath);

        if (index == 0)
            return;

        if (index > 0)
        {
            EditorBuildSettingsScene menu = scenes[index];
            scenes.RemoveAt(index);
            scenes.Insert(0, menu);
        }
        else
        {
            scenes.Insert(0, new EditorBuildSettingsScene(MainMenuPath, true));
        }

        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("PlayFromMainMenu: moved MainMenu to the top of the build scene list.");
    }
}
