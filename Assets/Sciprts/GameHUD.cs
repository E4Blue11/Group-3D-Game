using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Score and kill counter, wave banners and countdown, red damage flash and
// low-health heartbeat. WaveManager creates this automatically and it builds
// its own UI on the GameUI canvas, so nothing has to be set up in the scene.
public class GameHUD : MonoBehaviour
{
    public static GameHUD Instance { get; private set; }

    [Header("Points")]
    public int normalPoints = 100;
    public int runnerPoints = 150;
    public int dodgerPoints = 200;
    public int brutePoints = 500;
    public int waveBonusPerWave = 50;          // clearing wave 4 gives +200
    public int headshotKillBonus = 50;         // extra points when the killing shot is a headshot

    [Header("Damage Feedback")]
    public Color damageFlashColor = new Color(0.8f, 0f, 0f, 0.45f);
    public float damageFlashFadeSpeed = 2.5f;
    [Range(0f, 1f)] public float lowHealthFraction = 0.3f;   // heartbeat below 30% health
    public float heartbeatVolume = 0.7f;

    public int Score { get; private set; }
    public int Kills { get; private set; }

    const string HighScoreKey = "HighScore";
    const float BannerFadeTime = 0.5f;

    private RectTransform canvasRect;
    private TMP_Text scoreText;
    private TMP_Text killsText;
    private TMP_Text bannerText;
    private TMP_Text bannerSubText;
    private Image damageFlash;
    private Image lowHealthVignette;
    private AudioSource heartbeat;

    private float flashAlpha;
    private float vignetteAlpha;
    private float bannerTimer;
    private float scorePunch;
    private bool lowHealth;
    private int lastBonus;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildUI();
        BuildHeartbeat();

        // sensitivity and volume sliders on the pause menu
        if (GetComponent<SettingsMenu>() == null)
            gameObject.AddComponent<SettingsMenu>();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    // ---------- called by other scripts ----------

    public void AddKill(ZombieVariantType type)
    {
        AddKill(type, Vector3.zero, false, false);
    }

    public void AddKill(ZombieVariantType type, Vector3 position, bool headshot)
    {
        AddKill(type, position, headshot, true);
    }

    void AddKill(ZombieVariantType type, Vector3 position, bool headshot, bool showPopup)
    {
        int points = normalPoints;

        switch (type)
        {
            case ZombieVariantType.Runner: points = runnerPoints; break;
            case ZombieVariantType.Dodger: points = dodgerPoints; break;
            case ZombieVariantType.Brute: points = brutePoints; break;
        }

        if (headshot)
            points += headshotKillBonus;

        Score += points;
        Kills++;
        scorePunch = 1f;
        UpdateScoreUI();

        // floating "+100" above where the zombie died
        if (showPopup)
        {
            Vector3 popupPosition = position + Vector3.up * 1.2f;   // zombie root is 1 m off the ground

            if (headshot)
                FloatingText.Spawn("+" + points + "  HEADSHOT", popupPosition, new Color(1f, 0.85f, 0.2f), 4.5f);
            else
                FloatingText.Spawn("+" + points, popupPosition, Color.white, 4f);
        }
    }

    public void WaveCleared(int wave)
    {
        lastBonus = wave * waveBonusPerWave;
        Score += lastBonus;
        scorePunch = 1f;
        UpdateScoreUI();
    }

    // shown every frame while waiting for the next wave
    public void ShowCountdown(int clearedWave, int secondsLeft)
    {
        bannerText.text = "WAVE " + clearedWave + " CLEARED";
        bannerSubText.text = "+" + lastBonus + "     NEXT WAVE IN " + secondsLeft;
        bannerTimer = BannerFadeTime + 0.1f;
    }

    public void ShowBanner(string title, string subtitle, float duration)
    {
        bannerText.text = title;
        bannerSubText.text = subtitle;
        bannerTimer = duration;
    }

    public void PlayerDamaged(int currentHealth, int maxHealth)
    {
        flashAlpha = damageFlashColor.a;
        HealthChanged(currentHealth, maxHealth);
    }

    public void HealthChanged(int currentHealth, int maxHealth)
    {
        float threshold = maxHealth * lowHealthFraction;
        lowHealth = currentHealth > 0 && currentHealth <= threshold;

        if (lowHealth)
        {
            // heart beats faster the lower the health
            heartbeat.pitch = Mathf.Lerp(1.5f, 1f, currentHealth / threshold);

            if (!heartbeat.isPlaying)
                heartbeat.Play();
        }
    }

    // adds score, kills and best score to the game over screen
    public void ShowFinalStats(GameObject gameOverPanel)
    {
        lowHealth = false;
        heartbeat.Stop();
        bannerTimer = 0f;

        int best = PlayerPrefs.GetInt(HighScoreKey, 0);
        bool newBest = Score > best;

        if (newBest)
        {
            PlayerPrefs.SetInt(HighScoreKey, Score);
            PlayerPrefs.Save();
        }

        if (gameOverPanel == null)
            return;

        TMP_Text stats = MakeText(
            "FinalStatsText", gameOverPanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 5f), new Vector2(800f, 80f),
            28, TextAlignmentOptions.Center);

        stats.text =
            "Score: " + Score + "     Kills: " + Kills + "\n" +
            (newBest ? "<color=#FFD54A>NEW BEST!</color>" : "Best: " + best);
    }

    // ---------- every frame ----------

    void Update()
    {
        if (damageFlash == null)
            return;

        // unscaled time so fades still finish on the game over screen (time is stopped there)
        float dt = Time.unscaledDeltaTime;

        // damage flash fades out
        flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, damageFlashFadeSpeed * dt);
        Color flash = damageFlashColor;
        flash.a = flashAlpha;
        damageFlash.color = flash;

        // red edges pulse with the heartbeat when low on health
        float targetVignette = 0f;

        if (lowHealth && heartbeat.clip != null)
        {
            float beat = heartbeat.time / heartbeat.clip.length;
            float pulse = Mathf.Exp(-beat * 8f) + 0.6f * Mathf.Exp(-Mathf.Abs(beat - 0.3f) * 14f);
            targetVignette = 0.35f + 0.3f * Mathf.Clamp01(pulse);
        }

        vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, targetVignette, 3f * dt);
        lowHealthVignette.color = new Color(0.6f, 0f, 0f, vignetteAlpha);

        // heartbeat fades in and out
        heartbeat.volume = Mathf.MoveTowards(heartbeat.volume, lowHealth ? heartbeatVolume : 0f, dt);

        if (!lowHealth && heartbeat.volume <= 0f && heartbeat.isPlaying)
            heartbeat.Stop();

        // wave banner
        bannerTimer = Mathf.Max(bannerTimer - dt, 0f);
        float bannerAlpha = Mathf.Clamp01(bannerTimer / BannerFadeTime);
        bannerText.alpha = bannerAlpha;
        bannerSubText.alpha = bannerAlpha;

        // score pops a little when it goes up
        scorePunch = Mathf.MoveTowards(scorePunch, 0f, 4f * dt);
        scoreText.transform.localScale = Vector3.one * (1f + 0.2f * scorePunch);
    }

    void UpdateScoreUI()
    {
        scoreText.text = "SCORE " + Score;
        killsText.text = "KILLS " + Kills;
    }

    // ---------- building the UI ----------

    void BuildUI()
    {
        Canvas canvas = null;
        GameObject gameUI = GameObject.Find("GameUI");

        if (gameUI != null)
            canvas = gameUI.GetComponent<Canvas>();

        if (canvas == null)
            canvas = FindAnyObjectByType<Canvas>();

        if (canvas == null)
        {
            canvas = new GameObject("HUDCanvas").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<CanvasScaler>();
        }

        canvasRect = canvas.GetComponent<RectTransform>();

        // the crosshair "+" was aligned to the top of its text box, so it sat above
        // the real center of the screen (where bullets go); center the symbol itself
        Transform crosshair = canvasRect.Find("Crosshair");

        if (crosshair != null)
        {
            TMP_Text crosshairText = crosshair.GetComponent<TMP_Text>();

            if (crosshairText != null)
            {
                crosshairText.horizontalAlignment = HorizontalAlignmentOptions.Geometry;
                crosshairText.verticalAlignment = VerticalAlignmentOptions.Geometry;
            }
        }

        // full-screen overlays first, so the HUD text draws on top of them
        damageFlash = MakeFullScreenImage("DamageFlash", null);
        lowHealthVignette = MakeFullScreenImage("LowHealthVignette", MakeVignetteSprite());

        scoreText = MakeText("ScoreText", canvasRect,
            new Vector2(1f, 1f), new Vector2(-40f, -25f), new Vector2(400f, 55f),
            36, TextAlignmentOptions.TopRight);

        killsText = MakeText("KillsText", canvasRect,
            new Vector2(1f, 1f), new Vector2(-40f, -78f), new Vector2(400f, 40f),
            24, TextAlignmentOptions.TopRight);

        bannerText = MakeText("WaveBanner", canvasRect,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 170f), new Vector2(1200f, 100f),
            72, TextAlignmentOptions.Center);
        bannerText.fontStyle = FontStyles.Bold;

        bannerSubText = MakeText("WaveBannerSub", canvasRect,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(1200f, 50f),
            32, TextAlignmentOptions.Center);

        bannerText.alpha = 0f;
        bannerSubText.alpha = 0f;
        UpdateScoreUI();
    }

    Image MakeFullScreenImage(string objectName, Sprite sprite)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(canvasRect, false);
        go.transform.SetAsFirstSibling();

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = Color.clear;
        image.raycastTarget = false;
        return image;
    }

    TMP_Text MakeText(string objectName, Transform parent, Vector2 anchor, Vector2 position,
                      Vector2 size, float fontSize, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        TextMeshProUGUI text = go.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;

        // the outline needs the text's material, which doesn't exist yet on a hidden
        // object (like the game over panel before it's shown) and would crash
        if (go.activeInHierarchy)
        {
            text.outlineWidth = 0.15f;
            text.outlineColor = new Color32(0, 0, 0, 200);
        }

        return text;
    }

    // soft red edges, clear in the middle
    Sprite MakeVignetteSprite()
    {
        const int size = 256;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;

        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, distance));
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    // ---------- heartbeat sound (made in code, no audio file needed) ----------

    void BuildHeartbeat()
    {
        heartbeat = gameObject.AddComponent<AudioSource>();
        heartbeat.clip = MakeHeartbeatClip();
        heartbeat.loop = true;
        heartbeat.playOnAwake = false;
        heartbeat.spatialBlend = 0f;
        heartbeat.volume = 0f;
    }

    AudioClip MakeHeartbeatClip()
    {
        const int sampleRate = 44100;
        const float length = 0.85f;          // about 70 beats per minute at normal pitch
        int samples = (int)(sampleRate * length);
        float[] data = new float[samples];

        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / sampleRate;
            data[i] = 0.9f * (Thump(t, 0f, 1f) + Thump(t, 0.26f, 0.7f));   // "lub-dub"
        }

        AudioClip clip = AudioClip.Create("Heartbeat", samples, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float Thump(float t, float start, float amplitude)
    {
        float x = t - start;

        if (x < 0f || x > 0.2f)
            return 0f;

        float envelope = Mathf.Exp(-x * 25f) * (1f - Mathf.Exp(-x * 400f));
        float frequency = 60f - 120f * x;    // low thud that drops in pitch
        return amplitude * envelope * Mathf.Sin(2f * Mathf.PI * frequency * x);
    }
}
