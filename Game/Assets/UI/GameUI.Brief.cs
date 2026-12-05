using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Короткая подача: реплика внизу экрана вместо окна, игра не останавливается. Сказанное вскользь остаётся в журнале.
public partial class GameUI
{
    // Находки, которым хватает строки (по предмету), и эхо, которое показывает сама сцена (по флагу).
    static readonly Dictionary<string, (string who, string line)> Briefs = new Dictionary<string, (string, string)>
    {
        ["pocket_watch"] = ("", "Часы идут назад. Теперь они остановят время (Q) и покажут след прошлого."),
        ["revolver"] = ("", "Шесть камор. Одна пахнет свежим порохом."),
        ["corridor_echo_seen"] = ("Эхо Элеоноры", "«Здесь уже тринадцать…» Она добежала до двери перед самым сбросом."),
    };

    static readonly (string flag, string line)[] Heard =
    {
        ("photo_changed", "Снимок в завтрашней газете изменился: рядом с вами проступил констебль Хейл."),
        ("voice_heard", "Голос за дверью: «Здесь уже тринадцать. Скажи ей, чтобы держалась подальше от правого рычага»."),
        ("corridor_echo_seen", "Эхо отпечатка: Элеонора прошлой ночи добежала до двери перед самым сбросом и прижала ладонь к стеклу."),
    };

    string remarkBy = "";
    float remarkUntil;
    public string RemarkText { get; private set; } = "";
    public bool Remarking => RemarkText != "" && Time.unscaledTime < remarkUntil;

    public void Remark(string who, string line)
    {
        remarkBy = who;
        RemarkText = line;
        remarkUntil = Time.unscaledTime + 3f + line.Length / 14f; // успеть прочесть
    }

    public bool Brief(string key)
    {
        if (!Briefs.TryGetValue(key, out var found)) return false;
        Remark(found.who, found.line);
        return true;
    }

    IEnumerable<string> Overheard() => Heard.Where(h => S.Has(h.flag)).Select(h => h.line);

    void DrawRemark()
    {
        if (!Remarking || Panel != "" && Panel != "desk") return;
        var height = remarkBy != "" ? 92f : 66f;
        var box = new Rect(width / 2 - 420, Panel == "desk" ? 640 : 590 - height, 840, height);
        Fill(box, new Color(0.02f, 0.02f, 0.03f, 0.84f));
        if (remarkBy != "") Typeset(new Rect(box.x, box.y + 6, box.width, 28), remarkBy, 20, Gold, 1f);
        Typeset(new Rect(box.x + 16, box.y + (remarkBy != "" ? 32 : 5), box.width - 32, 58), RemarkText, 23, Ivory, 1f, false, TextAnchor.MiddleCenter, true);
    }

    // Новая газета прочитана: на снимке уже констебль, Элеонора говорит, к кому идти, и снова стучат.
    public void NewspaperRead()
    {
        if (S.Has("photo_changed")) return;
        S.EnterDialog("eleanor_photo");
        Remark("Элеонора", "«Это констебль Хейл. Ночью он дежурит у разбитого фонаря. Начни с него».");
    }
}
