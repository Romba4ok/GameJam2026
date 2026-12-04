using UnityEngine;

// Пауза по image/pause.png: игра застыла за тёмной панелью. Координаты в пикселях референса 1672x941.
public partial class GameUI
{
    static readonly Color Bronze = Hex("9A7248");

    static readonly Rect PausePanel = new Rect(580, 128, 512, 632), PauseLine = new Rect(665, 241, 342, 22);
    static readonly float[] PauseRows = { 292, 383, 472, 561, 650 };
    static readonly string[] PauseItems = { "Продолжить", "Сохранить", "Настройки", "Управление", "В главное меню" };

    int pauseChoice, pauseFrame = -9;
    Vector2 pauseMouse;

    void UpdatePause()
    {
        var step = (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : 0)
            - (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? 1 : 0);
        if (step != 0)
        {
            pauseChoice = (pauseChoice + step + PauseItems.Length) % PauseItems.Length;
            M.Sounds.Hover();
        }
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) PausePress(pauseChoice);
    }

    void PausePress(int i)
    {
        M.Sounds.Press();
        if (i == 0) Close();
        else if (i == 1) { M.Save(); Notify("Сохранено."); }
        else if (i == 4) M.ToMenu();
        else { returnTo = "pause"; Open(i == 2 ? "settings" : "controls"); }
    }

    void DrawPause()
    {
        if (Time.frameCount - pauseFrame > 5) pauseChoice = 0; // пауза открыта заново
        pauseFrame = Time.frameCount;
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.45f));
        GUI.matrix = Fit(ExpiredLayout.Frame(Screen.width, Screen.height));

        Fill(PausePanel, new Color(0.03f, 0.04f, 0.042f, 0.95f));
        Outline(PausePanel, Bronze, 2f);
        Typeset(new Rect(536, 128, 600, 130), "Пауза", 84, Ivory, 1f);
        Picture(ExpiredArt("line"), PauseLine, 1f);

        // Мышь перехватывает выбор, только когда движется: иначе она спорит с клавиатурой.
        var mouse = Event.current.mousePosition;
        var moved = Event.current.type == EventType.Repaint && (mouse - pauseMouse).sqrMagnitude > 1f;
        if (Event.current.type == EventType.Repaint) pauseMouse = mouse;
        for (var i = 0; i < PauseItems.Length; i++)
        {
            var rect = new Rect(620, PauseRows[i], 435, 70);
            if (moved && rect.Contains(mouse) && pauseChoice != i)
            {
                pauseChoice = i;
                M.Sounds.Hover();
            }
            PlateButton(rect, PauseItems[i], 40, pauseChoice == i, true);
            if (Hit(rect, true)) { PausePress(i); break; }
        }
        GUI.matrix = old;
    }

    static void Outline(Rect r, Color color, float thick)
    {
        Fill(new Rect(r.x, r.y, r.width, thick), color);
        Fill(new Rect(r.x, r.yMax - thick, r.width, thick), color);
        Fill(new Rect(r.x, r.y + thick, thick, r.height - thick * 2), color);
        Fill(new Rect(r.xMax - thick, r.y + thick, thick, r.height - thick * 2), color);
    }

    // Выбранная кнопка золотая (картинка с экрана «Время истекло»), остальные в тонкой бронзовой рамке.
    void PlateButton(Rect r, string text, int size, bool lit, bool enabled)
    {
        var alpha = enabled ? 1f : 0.4f;
        if (lit && enabled)
            Picture(ExpiredArt("button"), new Rect(r.x - r.width * 20f / 565f, r.y - r.height * 21f / 72f, r.width * 605f / 565f, r.height * 113f / 72f), 1f);
        else
        {
            Fill(r, new Color(0.02f, 0.028f, 0.03f, 0.75f));
            Outline(r, Alpha(Bronze, enabled ? 0.85f : 0.4f), 1.5f);
        }
        Typeset(r, text, size, lit && enabled ? Color.Lerp(Ivory, Color.white, 0.4f) : Ivory, alpha);
    }
}
