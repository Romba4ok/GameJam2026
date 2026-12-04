using System.Linq;
using UnityEngine;

// Экран «Улучшения» по макету (стол улучшений в кабинете). Цены и покупки берутся из Progression.
public partial class GameUI
{
    static readonly Color Gilded = Hex("E8B45C");
    static readonly Color[] BranchGlass = { Hex("241309"), Hex("14130F"), Hex("131C12") };

    int upgradeChoice, upgradeFrame = -9;

    static Texture2D UpgradeArt(string name)
    {
        var key = "upgrades/" + name;
        if (!sprites.TryGetValue(key, out var t) || !t) sprites[key] = t = Resources.Load<Texture2D>("Upgrades/" + name);
        return t;
    }

    void UpdateUpgrades()
    {
        var step = (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) ? 1 : 0)
            - (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ? 1 : 0);
        if (step != 0) ChooseUpgrade((upgradeChoice + step + UpgradeTree.Nodes.Length) % UpgradeTree.Nodes.Length);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) BuyUpgrade();
    }

    void ChooseUpgrade(int i)
    {
        if (upgradeChoice == i) return;
        upgradeChoice = i;
        M.Sounds.Hover();
    }

    void BuyUpgrade()
    {
        var next = UpgradeTree.Next(S.Progression, UpgradeTree.Nodes[upgradeChoice]);
        if (next == null || !S.Progression.CanBuy(next.id, S.Inventory)) return;
        M.Sounds.Press();
        if (S.Buy(next.id)) Sounds.Play(Sfx.Mystic);
        else Notify("Улучшение не поддерживается персонажем.");
    }

    void DrawUpgrades()
    {
        if (Time.frameCount - upgradeFrame > 5) // открыт заново: выбрано первое доступное
            upgradeChoice = Mathf.Max(0, System.Array.FindIndex(UpgradeTree.Nodes, n =>
                UpgradeTree.Next(S.Progression, n) is Upgrade u && S.Progression.CanBuy(u.id, S.Inventory)));
        upgradeFrame = Time.frameCount;

        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        Fill(new Rect(0, 0, Screen.width, Screen.height), Color.black);
        GUI.matrix = Fit(ExpiredLayout.Frame(Screen.width, Screen.height));
        Picture(UpgradeArt("background"), new Rect(0, 0, MenuLayout.Width, MenuLayout.Height), 1f);

        Typeset(new Rect(436, -5, 800, 120), "Улучшения", 92, Ivory, 1f);
        Picture(ExpiredArt("line"), new Rect(520, 103, 632, 22), 1f);

        // Бронзовые тяги: от циферблата к ветвям, от названия ветви к её узлам.
        var clock = UpgradeTree.Clock;
        for (var b = 0; b < 3; b++)
        {
            var nodes = UpgradeTree.Nodes.Where(n => n.branch == b).ToArray();
            var head = UpgradeTree.Headers[b];
            var y = nodes[0].at.y;
            var from = Mathf.Min(nodes[0].at.x, b == 1 ? clock.xMax : nodes[0].at.x);
            var to = Mathf.Max(nodes[nodes.Length - 1].at.x, b == 0 ? clock.x : nodes[nodes.Length - 1].at.x);
            Fill(new Rect(from, y - 1.5f, to - from, 3), Alpha(Gilded, 0.75f));
            foreach (var n in nodes) Fill(new Rect(n.at.x - 1, head.yMax, 2, y - head.yMax), Alpha(Bronze, 0.9f));
            Fill(head, Alpha(BranchGlass[b], 0.96f));
            Outline(head, Bronze, 2f);
            Typeset(head, UpgradeTree.Branches[b], 46, Ivory, 1f);
        }
        Fill(new Rect(clock.center.x - 1.5f, clock.yMax - 8, 3, UpgradeTree.Headers[2].y - clock.yMax + 8), Alpha(Gilded, 0.75f));
        Picture(UpgradeArt("clock"), clock, 1f);

        for (var i = 0; i < UpgradeTree.Nodes.Length; i++) DrawUpgradeNode(i);
        DrawUpgradePanel();
        Typeset(new Rect(60, 862, 520, 50), "У вас: " + UpgradeTree.Fragments(S.Inventory.Count("fragment")), 34, Ivory, 1f, false, TextAnchor.MiddleLeft);
        GUI.matrix = old;
    }

    void DrawUpgradeNode(int i)
    {
        var node = UpgradeTree.Nodes[i];
        var level = UpgradeTree.Level(S.Progression, node);
        var next = UpgradeTree.Next(S.Progression, node);
        var can = next != null && S.Progression.CanBuy(next.id, S.Inventory);
        var r = UpgradeTree.Radius;
        var rect = new Rect(node.at.x - r, node.at.y - r, r * 2, r * 2);
        var chosen = upgradeChoice == i;
        if (chosen || next == null)
            Tinted(MenuArt("glow"), Grown(rect, chosen ? 44 : 22), new Color(1, 0.82f, 0.5f, chosen ? 0.55f + 0.1f * Mathf.Sin(Time.unscaledTime * 2.4f) : 0.22f));
        Picture(HudArt("frame_circle_bronze"), rect, 1f, chosen ? 1.35f : 1f);
        Picture(HudIcon(node.icon), Grown(rect, -r * 0.42f), level > 0 || can || chosen ? 1f : 0.45f);
        if (level == 0 && !can) Picture(HudIcon("icon_locked"), new Rect(rect.xMax - 40, rect.yMax - 42, 36, 36), 1f);
        var under = next == null ? "куплено" : node.ids.Length > 1 ? level + " из " + node.ids.Length : "";
        Typeset(new Rect(node.at.x - 80, rect.yMax + 2, 160, 30), under, 24, next == null ? Gilded : Ivory, 0.9f);
        if (Hit(rect, true))
        {
            M.Sounds.Press();
            upgradeChoice = i;
        }
    }

    void DrawUpgradePanel()
    {
        var node = UpgradeTree.Nodes[upgradeChoice];
        var level = UpgradeTree.Level(S.Progression, node);
        var next = UpgradeTree.Next(S.Progression, node);
        var panel = UpgradeTree.Panel;
        Fill(panel, new Color(0.03f, 0.028f, 0.024f, 0.95f));
        Outline(panel, Bronze, 2f);
        Typeset(new Rect(panel.x, panel.y + 14, panel.width, 56), node.name, 40, Ivory, 1f);
        Picture(ExpiredArt("line"), new Rect(panel.x + 30, panel.y + 72, panel.width - 60, 18), 1f);
        Typeset(new Rect(panel.x + 34, panel.y + 94, panel.width - 68, 78), node.text, 25, Ivory, 0.85f, false, TextAnchor.MiddleCenter, true);
        if (next != null)
        {
            Picture(HudIcon("icon_time_fragment"), new Rect(panel.center.x - 135, panel.y + 184, 46, 46), 1f);
            Typeset(new Rect(panel.center.x - 80, panel.y + 184, 260, 46), UpgradeTree.Fragments(next.cost), 36, Ivory, 1f, false, TextAnchor.MiddleLeft);
        }
        var can = next != null && S.Progression.CanBuy(next.id, S.Inventory);
        PlateButton(UpgradeTree.Buy, next == null ? "Куплено" : level > 0 ? "Следующий уровень" : "Улучшить", level > 0 && next != null ? 27 : 36, can, can);
        PlateButton(UpgradeTree.Back, "Назад", 36, UpgradeTree.Back.Contains(Event.current.mousePosition), true);
        if (Hit(UpgradeTree.Buy, can)) BuyUpgrade();
        if (Hit(UpgradeTree.Back, true)) { M.Sounds.Press(); Close(); }
    }
}
