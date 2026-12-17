using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

// Mouse sensitivity and volume sliders on the pause menu.
// GameHUD adds this automatically; it builds the sliders inside the PausePanel.
// Settings are saved (PlayerPrefs) so they stay the same next time.
public class SettingsMenu : MonoBehaviour
{
    const string SensitivityKey = "MouseSensitivity";
    const string VolumeKey = "MasterVolume";

    [Header("Sensitivity range")]
    public float minSensitivity = 0.02f;
    public float maxSensitivity = 0.5f;

    private PlayerMovement playerMovement;
    private TMP_Text sensitivityValue;
    private TMP_Text volumeValue;

    void Start()
    {
        playerMovement = FindAnyObjectByType<PlayerMovement>();

        // load saved settings (or use the current ones the first time)
        float defaultSensitivity = playerMovement != null ? playerMovement.mouseSensitivity : 0.15f;
        float sensitivity = PlayerPrefs.GetFloat(SensitivityKey, defaultSensitivity);
        float volume = PlayerPrefs.GetFloat(VolumeKey, 1f);

        SetSensitivity(sensitivity);
        SetVolume(volume);

        // build the sliders on the pause menu
        PauseMenu pauseMenu = FindAnyObjectByType<PauseMenu>();

        if (pauseMenu == null || pauseMenu.pausePanel == null)
            return;

        Transform panel = pauseMenu.pausePanel.transform;

        MakeLabel(panel, "MOUSE SENSITIVITY", new Vector2(0f, -215f));
        MakeSlider(panel, new Vector2(0f, -250f), minSensitivity, maxSensitivity, sensitivity, SetSensitivity);
        sensitivityValue = MakeLabel(panel, "", new Vector2(215f, -250f));

        MakeLabel(panel, "VOLUME", new Vector2(0f, -295f));
        MakeSlider(panel, new Vector2(0f, -330f), 0f, 1f, volume, SetVolume);
        volumeValue = MakeLabel(panel, "", new Vector2(215f, -330f));

        UpdateLabels(sensitivity, volume);
    }

    void SetSensitivity(float value)
    {
        if (playerMovement != null)
            playerMovement.mouseSensitivity = value;

        PlayerPrefs.SetFloat(SensitivityKey, value);
        UpdateLabels(value, AudioListener.volume);
    }

    void SetVolume(float value)
    {
        // master volume for everything you hear
        AudioListener.volume = value;

        PlayerPrefs.SetFloat(VolumeKey, value);
        UpdateLabels(playerMovement != null ? playerMovement.mouseSensitivity : 0f, value);
    }

    void UpdateLabels(float sensitivity, float volume)
    {
        // sensitivity shown x10 so it reads like 1.5 instead of 0.15
        if (sensitivityValue != null)
            sensitivityValue.text = (sensitivity * 10f).ToString("0.0");

        if (volumeValue != null)
            volumeValue.text = Mathf.RoundToInt(volume * 100f) + "%";
    }

    void OnDisable()
    {
        PlayerPrefs.Save();
    }

    // ---------- building the UI ----------

    TMP_Text MakeLabel(Transform parent, string text, Vector2 position)
    {
        GameObject go = new GameObject("SettingsLabel", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(300f, 30f);

        TextMeshProUGUI label = go.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = 22;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    Slider MakeSlider(Transform parent, Vector2 position, float min, float max, float value,
                      UnityAction<float> onChanged)
    {
        // slider root
        GameObject root = new GameObject("SettingsSlider", typeof(RectTransform));
        root.transform.SetParent(parent, false);

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = rootRect.anchorMax = rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = position;
        rootRect.sizeDelta = new Vector2(300f, 18f);

        // dark track
        Image background = MakeImage("Background", root.transform, new Color(0.25f, 0.25f, 0.25f, 1f));
        Stretch(background.rectTransform, 0f, 0f);

        // filled part
        RectTransform fillArea = MakeRect("Fill Area", root.transform);
        Stretch(fillArea, 0f, 0f);

        Image fill = MakeImage("Fill", fillArea, new Color(0.85f, 0.85f, 0.85f, 1f));
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0f, 1f);
        fill.rectTransform.sizeDelta = Vector2.zero;

        // draggable handle
        RectTransform handleArea = MakeRect("Handle Slide Area", root.transform);
        Stretch(handleArea, 8f, 0f);

        Image handle = MakeImage("Handle", handleArea, Color.white);
        handle.rectTransform.sizeDelta = new Vector2(16f, 12f);   // a bit taller than the track

        Slider slider = root.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.value = value;
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    RectTransform MakeRect(string objectName, Transform parent)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    Image MakeImage(string objectName, Transform parent, Color color)
    {
        RectTransform rect = MakeRect(objectName, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    static void Stretch(RectTransform rect, float horizontalInset, float verticalInset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(horizontalInset, verticalInset);
        rect.offsetMax = new Vector2(-horizontalInset, -verticalInset);
    }
}
