using System;
using System.IO;
using UnityEngine;

// Главное меню по референсу image/menu.png: живой фон, пять кнопок, вступление и переход в игру.
public partial class GameUI
{
    const float IntroLength = 3.7f, LeaveLength = 1.2f, ArriveLength = 0.7f;
    static readonly Vector4[] StreetLamps =
    {
        new Vector4(1041, 252, 60, 1f), new Vector4(1129, 470, 32, 0.9f), new Vector4(1186, 520, 22, 0.8f), new Vector4(1218, 548, 16, 0.7f),
        new Vector4(1292, 591, 14, 0.6f), new Vector4(1329, 577, 12, 0.5f), new Vector4(1382, 594, 12, 0.5f), new Vector4(1553, 592, 22, 0.8f),
        new Vector4(1665, 593, 18, 0.7f), new Vector4(697, 520, 48, 0.45f),
    };
    // Фонари на фоне экрана управления (image/controls.png).
    static readonly Vector4[] ControlLamps =
    {
        new Vector4(110, 378, 70, 0.55f), new Vector4(152, 465, 40, 0.6f), new Vector4(1445, 470, 42, 0.9f), new Vector4(1411, 517, 28, 0.8f),
        new Vector4(1384, 545, 18, 0.6f), new Vector4(1553, 590, 30, 0.8f), new Vector4(1662, 592, 18, 0.6f), new Vector4(1537, 243, 50, 0.4f),
        Vector4.zero, Vector4.zero,
    };
    static readonly Vector4[] BlurredLamps =
    {
        new Vector4(1553, 590, 34, 0.8f), new Vector4(1542, 242, 52, 0.45f), new Vector4(110, 520, 80, 0.5f), new Vector4(1668, 592, 30, 0.6f),
        Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero, Vector4.zero,
    };

    static bool introSeen;
    Material scene;
    float introStart, skippedAt = -9f, leaving = -1f, arriving = -1f, flashAt = -9f, reveal, gearAngle, handAngle = 5.683f;
    string overlay = "settings"; // какая панель сейчас проявляется или растворяется
    int cursor, flashed;
    bool menuShown, hasSave;
    Action departure;
    Vector2 parallax;
    Vector3 lastMouse;
    readonly float[] glow = new float[5];

    string askTitle = "", askBody = "", askYes = "", askBack = "menu";
    Action askAction;

    bool FullPanel => Panel == "settings" || Panel == "controls";
    bool OptionsOpen => FullPanel || Panel == "confirm";
    bool Revealed => reveal > 0f;
    // Переход между меню и панелью ещё идёт: нажатия в это время не принимаются.
    public bool Transitioning => FullPanel ? reveal < 1f : reveal > 0f;
    bool ShowsControls => overlay == "controls";
    // Этапы перехода в долях всего времени. У управления 0,7 с: меню 0–150 мс, панель 150–300 мс.
    float MenuGone => ShowsControls ? 150f / 700f : 0.3f;
    float Veil => Mathf.SmoothStep(0, 1, ShowsControls ? Stage(150, 300) : Mathf.InverseLerp(0.3f, 0.7f, reveal)); // фон и сама панель
    float Stage(float from, float to) => Mathf.InverseLerp(from / 700f, to / 700f, reveal);
    public bool InMainMenu => !M.Playing && (Panel == "menu" || OptionsOpen);
    public bool IntroDone => Time.unscaledTime - introStart >= IntroLength;
    public bool Departing => leaving >= 0;

    static Texture2D MenuArt(string name)
    {
        var key = "menu/" + name;
        if (!sprites.TryGetValue(key, out var t) || !t) sprites[key] = t = Resources.Load<Texture2D>("Menu/" + name);
        return t;
    }

    void MenuOpened()
    {
        if (!menuShown || !introSeen) introStart = Time.unscaledTime - (introSeen ? 10f : 0f);
        introSeen = menuShown = true;
        hasSave = File.Exists(SaveSystem.DefaultPath);
        cursor = 0;
        lastMouse = Input.mousePosition;
    }

    public void SkipIntro()
    {
        introStart = Time.unscaledTime - 10f;
        skippedAt = Time.unscaledTime;
    }

    // Нажатие кнопки меню: мышью, клавиатурой или из самопроверки.
    public void Press(int index)
    {
        if (Panel != "menu" || Departing || Revealed || (index == 1 && !hasSave)) return;
        cursor = flashed = index;
        flashAt = Time.unscaledTime;
        M.Sounds.Press();
        switch (index)
        {
            case 0:
                if (hasSave) Ask("Начать заново?", "Сохранённое прохождение будет перезаписано.", "Начать", () => Leave(() => M.NewGame()));
                else Leave(() => M.NewGame());
                break;
            case 1:
                Leave(() =>
                {
                    if (!M.Continue()) Ask("Сохранение", "Сохранение повреждено или другой версии. Начните новую игру.", "Новая игра", () => Leave(() => M.NewGame()));
                });
                break;
            case 2:
                returnTo = "menu";
                Open("settings");
                break;
            case 3:
                returnTo = "menu";
                Open("controls");
                break;
            default:
                Ask("Выйти из игры?", "Прохождение сохраняется само, ничего не пропадёт.", "Выйти", Quit);
                break;
        }
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void Ask(string heading, string body, string yes, Action action)
    {
        askBack = "menu";
        askTitle = heading;
        askBody = body;
        askYes = yes;
        askAction = action;
        Open("confirm");
    }

    public void Confirm(bool yes)
    {
        if (Panel != "confirm") return;
        M.Sounds.Press();
        var action = askAction;
        Open(askBack);
        if (yes) action?.Invoke();
    }

    void Leave(Action then)
    {
        Panel = "menu";
        leaving = Time.unscaledTime;
        departure = then;
        M.Sounds.Windup();
    }

    void UpdateMenu()
    {
        var now = Time.unscaledTime;
        var dt = Time.unscaledDeltaTime;
        var hurry = Departing ? Mathf.Clamp01((now - leaving) / LeaveLength) : 0f;
        M.Sounds.Hurry = hurry;
        gearAngle += dt * (0.11f + hurry * hurry * 7f);
        handAngle += dt * (0.07f + hurry * hurry * 11f);
        for (var i = 0; i < glow.Length; i++)
            glow[i] = Mathf.MoveTowards(glow[i], Panel == "menu" && cursor == i && IntroDone ? 1f : 0f, dt / 0.21f);
        if (FullPanel) overlay = Panel;
        var length = ShowsControls ? (FullPanel ? 0.7f : 0.35f) : 0.5f;
        reveal = Mathf.MoveTowards(reveal, FullPanel ? 1f : 0f, dt / length);
        var mouse = Input.mousePosition;
        var aim = new Vector2(Mathf.Clamp(mouse.x / Screen.width * 2 - 1, -1, 1) * -5f, Mathf.Clamp(mouse.y / Screen.height * 2 - 1, -1, 1) * 3f);
        parallax = Vector2.Lerp(parallax, aim, 1f - Mathf.Exp(-3f * dt));

        if (Departing)
        {
            if (now - leaving < LeaveLength) return;
            var then = departure;
            leaving = -1f;
            departure = null;
            arriving = now;
            then?.Invoke();
            return;
        }
        if (arriving >= 0 && M.Busy) arriving = now; // чёрный экран держится, пока локация грузится

        if (Transitioning) return;
        if (OptionsOpen)
        {
            UpdateOptions();
            return;
        }
        if (Panel != "menu") return;
        if (!IntroDone)
        {
            if (Input.anyKeyDown) SkipIntro();
            return;
        }
        var step = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? -1 : 0;
        if (step != 0)
        {
            var next = cursor;
            do next = (next + step + 5) % 5; while (next == 1 && !hasSave);
            Select(next);
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) Press(cursor);
        // Наведение мышью: только когда мышь действительно двигают, иначе она перебивала бы клавиатуру.
        if ((mouse - lastMouse).sqrMagnitude < 1f) return;
        lastMouse = mouse;
        var rect = MenuLayout.Cover(Screen.width, Screen.height);
        var at = (new Vector2(mouse.x, Screen.height - mouse.y) - rect.position) / (rect.width / MenuLayout.Width);
        for (var i = 0; i < MenuLayout.Buttons.Length; i++)
            if (MenuLayout.Buttons[i].Contains(at) && (i != 1 || hasSave)) Select(i);
    }

    void Select(int index)
    {
        if (cursor == index) return;
        cursor = index;
        M.Sounds.Hover();
    }

    float Intro(float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, Time.unscaledTime - introStart));

    static Matrix4x4 Fit(Rect rect) =>
        Matrix4x4.TRS(new Vector3(rect.x, rect.y), Quaternion.identity, new Vector3(rect.width / MenuLayout.Width, rect.height / MenuLayout.Height, 1));

    // Всё меню рисуется поверх экрана; координаты берутся из MenuLayout.
    void DrawMenuLayer()
    {
        var old = GUI.matrix;
        ReleaseSlider();
        if (InMainMenu)
        {
            GUI.matrix = Matrix4x4.identity;
            if (Event.current.type == EventType.Repaint) DrawScene();
            // Сначала гаснут название и кнопки, потом размывается фон и проявляется панель.
            var main = 1f - Mathf.InverseLerp(0f, MenuGone, reveal);
            if (main > 0f)
            {
                GUI.matrix = Fit(MenuLayout.Cover(Screen.width, Screen.height));
                DrawMain(main * (Departing ? 1f - Mathf.Clamp01((Time.unscaledTime - leaving) / 0.4f) : 1f));
            }
        }
        if (Revealed || Panel == "confirm")
        {
            GUI.matrix = Matrix4x4.identity;
            if (M.Playing) Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.72f * Veil));
            GUI.matrix = Fit(MenuLayout.Panels(Screen.width, Screen.height));
            if (Revealed) DrawOptions(overlay, Veil, Mathf.InverseLerp(0.7f, 1f, reveal));
            else DrawOptions("confirm", 1f, 1f);
        }
        GUI.matrix = old;
    }

    // Затемнение перехода в игру и самый первый кадр до появления меню.
    void DrawCurtain()
    {
        var now = Time.unscaledTime;
        var dark = 0f;
        if (Departing) dark = Mathf.InverseLerp(0.35f, LeaveLength - 0.05f, now - leaving);
        else if (arriving >= 0)
        {
            dark = 1f - (now - arriving) / ArriveLength;
            if (dark <= 0) arriving = -1f;
        }
        else if (!menuShown && !M.Playing && Panel == "") dark = 1f;
        dark = Mathf.Max(dark, M.Curtain); // проход через дверь
        if (dark <= 0) return;
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, Mathf.Clamp01(dark)));
        GUI.matrix = old;
    }

    bool SceneReady()
    {
        if (scene) return true;
        var shader = Resources.Load<Shader>("Menu/MenuScene");
        if (!shader || !shader.isSupported) return false;
        scene = new Material(shader);
        scene.SetTexture("_Noise", MenuArt("noise"));
        scene.SetTexture("_Masks", MenuArt("masks"));
        scene.SetTexture("_Gear", MenuArt("gear"));
        scene.SetTexture("_CogTex", BookArt("gear"));
        return true;
    }

    void DrawScene()
    {
        if (!SceneReady())
        {
            Graphics.DrawTexture(MenuLayout.Cover(Screen.width, Screen.height), MenuArt("background"));
            return;
        }
        if (Veil < 1f) Pass(MenuArt("background"), StreetLamps, true, 1f);
        if (Veil > 0f) Pass(MenuArt(ShowsControls ? "controls_bg" : "settings_bg"), ShowsControls ? ControlLamps : BlurredLamps, false, Veil);
    }

    // cog — малая шестерня (центр, угол, включена ли) за ободом циферблата dial (x, y, радиус); wet — отражения на брусчатке без механики меню.
    void Pass(Texture2D texture, Vector4[] lamps, bool mechanics, float alpha, Vector4 cog = default, Vector3 dial = default, bool wet = false)
    {
        scene.SetVector("_Cog", cog);
        scene.SetVector("_CogDial", dial.z > 0 ? dial : new Vector3(64.5f, 164.5f, 198f)); // по умолчанию циферблат инвентаря
        var image = Intro(0.5f, 1.5f);
        scene.SetVectorArray("_Lamps", lamps);
        scene.SetVector("_State", new Vector4(Time.unscaledTime % 3600f, Intro(0.7f, 1.8f), image, image));
        scene.SetVector("_Move", new Vector4(parallax.x, parallax.y, gearAngle, handAngle));
        scene.SetVector("_Reveal", new Vector4(image, Intro(1.5f, 2.3f), mechanics ? 1 : 0, wet ? 1 : 0));
        scene.SetFloat("_Alpha", alpha);
        Graphics.DrawTexture(mechanics ? MenuLayout.Cover(Screen.width, Screen.height) : MenuLayout.Centred(Screen.width, Screen.height), texture, scene);
    }

    static void Picture(Texture2D texture, Rect rect, float alpha, float light = 1f)
    {
        if (!texture || alpha <= 0 || Event.current.type != EventType.Repaint) return;
        var old = GUI.color;
        GUI.color = new Color(light, light, light, alpha * old.a);
        GUI.DrawTexture(rect, texture);
        GUI.color = old;
    }

    void DrawMain(float alpha)
    {
        if (alpha <= 0) return;
        Picture(MenuArt("title"), MenuLayout.Title, alpha * Intro(1.5f, 2.3f));
        var line = MenuLayout.Line;
        var drawn = Intro(2.3f, 3f);
        if (drawn > 0 && Event.current.type == EventType.Repaint)
        {
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, alpha * drawn);
            GUI.DrawTextureWithTexCoords(new Rect(line.x, line.y, line.width * drawn, line.height), MenuArt("line"), new Rect(0, 0, drawn, 1));
            GUI.color = old;
        }
        Picture(MenuArt("subtitle"), MenuLayout.Subtitle, alpha * Intro(2.4f, 3f));

        var ready = IntroDone && !Departing && Panel == "menu" && !Revealed && Time.unscaledTime - skippedAt > 0.3f;
        for (var i = 0; i < MenuLayout.Buttons.Length; i++)
        {
            var rect = MenuLayout.Buttons[i];
            var enabled = i != 1 || hasSave;
            var shown = alpha * Intro(3f + i * 0.1f, 3.3f + i * 0.1f);
            var lit = glow[i];
            Picture(MenuArt("button"), rect, shown * (1f - lit) * (enabled ? 1f : 0.6f), enabled ? 1f : 0.7f);
            var wide = new Rect(rect.x - 14, rect.y - 14, rect.width + 28, rect.height + 28);
            Picture(MenuArt("button_active"), wide, shown * lit);
            if (flashed == i) Picture(MenuArt("button_active"), wide, shown * (1f - (Time.unscaledTime - flashAt) / 0.25f), 1.35f);
            Picture(MenuArt("label" + i), new Rect(96, rect.y + 7, 304, 58), shown * (enabled ? 1f : 0.55f), enabled ? 1f + lit * 0.08f : 0.55f);
            GUI.enabled = ready && enabled;
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) Press(i);
            GUI.enabled = true;
        }
    }
}
