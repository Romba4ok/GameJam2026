using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Разметка доски расследования в пикселях 1920x1080 и расстановка карточек.
public static class BoardLayout
{
    public const float Width = 1920, Height = 1080, Edge = 34;
    public static readonly Rect Board = new Rect(155, 135, 1600, 810), Back = new Rect(35, 975, 190, 70), Conclude = new Rect(1490, 975, 395, 75);
    public static Rect Inside => new Rect(Board.x + Edge, Board.y + Edge, Board.width - Edge * 2, Board.height - Edge * 2);

    static Rect On(float x, float y, float w, float h) => new Rect(Board.x + x, Board.y + y, w, h);

    // До четырёх улик вокруг часов — крупная композиция; дальше карточки меньше, чтобы все помещались без прокрутки.
    static readonly Rect[] Few = { On(140, 55, 290, 335), On(150, 420, 300, 330), On(1090, 60, 430, 320), On(1090, 420, 410, 335) };
    static readonly Rect[] Some =
    {
        On(335, 55, 260, 320), On(1005, 55, 260, 320), On(335, 415, 260, 320), On(1005, 415, 260, 320),
        On(55, 55, 260, 320), On(1285, 55, 260, 320), On(55, 415, 260, 320), On(1285, 415, 260, 320),
    };
    static readonly Rect[] Many = (from x in new[] { 441, 969, 242, 1168, 43, 1367 } from y in new[] { 45, 289, 533 } select On(x, y, 190, 232)).ToArray();
    static readonly Rect[] Crowd = (from x in new[] { 441, 969, 242, 1168, 43, 1367 } from y in new[] { 38, 221, 404, 587 } select On(x, y, 190, 176)).ToArray();
    static readonly Rect FewCentre = On(570, 150, 415, 490), SomeCentre = On(630, 170, 340, 450), ManyCentre = On(640, 190, 320, 420);

    public static bool Portrait(string id) => id.StartsWith("testimony_") || id == "emily_drawing";

    // Место по умолчанию зависит только от порядка находок: новые улики не сдвигают прежние, пока не меняется размер карточек.
    public static Dictionary<string, Rect> Arrange(IList<string> cards)
    {
        var others = cards.Count(id => id != "pocket_watch");
        var slots = new List<Rect>(others <= 4 ? Few : others <= 8 ? Some : others <= 18 ? Many : Crowd);
        var centre = others <= 4 ? FewCentre : others <= 8 ? SomeCentre : ManyCentre;
        var result = new Dictionary<string, Rect>();
        if (cards.Contains("pocket_watch")) result["pocket_watch"] = centre;
        else slots.Add(centre);
        var taken = new bool[slots.Count];
        var spare = 0;
        foreach (var id in cards)
        {
            if (result.ContainsKey(id)) continue;
            // В крупной композиции портреты идут налево, бумаги направо, как на листе дела.
            var order = others > 4 ? Enumerable.Range(0, slots.Count) : (Portrait(id) ? new[] { 0, 1, 2, 3, 4 } : new[] { 2, 3, 0, 1, 4 }).Where(i => i < slots.Count);
            var free = order.Where(i => !taken[i]).DefaultIfEmpty(-1).First();
            // shortcut: больше 25 улик в игре нет; если появятся, лишние лягут стопкой — тогда нужен масштаб доски.
            if (free < 0) result[id] = Clamped(slots[spare % slots.Count].center + Vector2.one * 26f * (1 + spare++ / slots.Count), slots[0].size);
            else
            {
                taken[free] = true;
                result[id] = slots[free];
            }
        }
        return result;
    }

    // Карточка целиком остаётся внутри рамки.
    public static Rect Clamped(Vector2 centre, Vector2 size)
    {
        var area = Inside;
        centre.x = Mathf.Clamp(centre.x, area.xMin + size.x / 2, area.xMax - size.x / 2);
        centre.y = Mathf.Clamp(centre.y, area.yMin + size.y / 2, area.yMax - size.y / 2);
        return new Rect(centre - size / 2, size);
    }

    // Положение хранится в долях доски и не зависит от разрешения.
    public static Vector2 Share(Vector2 point) => new Vector2((point.x - Board.x) / Board.width, (point.y - Board.y) / Board.height);
    public static Vector2 Point(Vector2 share) => new Vector2(Board.x + share.x * Board.width, Board.y + share.y * Board.height);

    // Заголовок, доска и обе нижние кнопки помещаются на любом экране; на 16:9 совпадает с разметкой.
    public static Rect Frame(float width, float height)
    {
        var scale = Mathf.Min(Mathf.Max(width / Width, height / Height), width / 1890f, height / Height);
        return new Rect((width - Width * scale) / 2f, (height - Height * scale) / 2f, Width * scale, Height * scale);
    }

    // Нить слегка провисает; wobble — затухающая дрожь только что натянутой.
    public static Vector2[] Thread(Vector2 from, Vector2 to, float wobble = 0f, int pieces = 22)
    {
        var along = to - from;
        var sag = Mathf.Clamp(along.magnitude * 0.07f, 6f, 40f);
        var side = new Vector2(-along.y, along.x).normalized;
        var middle = (from + to) / 2f + new Vector2(0, sag * 2f) + side * wobble * 2f;
        var points = new Vector2[pieces + 1];
        for (var i = 0; i <= pieces; i++)
        {
            var t = i / (float)pieces;
            points[i] = (1 - t) * (1 - t) * from + 2 * (1 - t) * t * middle + t * t * to;
        }
        return points;
    }

    public static float Distance(Vector2 point, Vector2[] line)
    {
        var best = float.MaxValue;
        for (var i = 1; i < line.Length; i++)
        {
            var part = line[i] - line[i - 1];
            var t = Mathf.Clamp01(Vector2.Dot(point - line[i - 1], part) / Mathf.Max(part.sqrMagnitude, 0.001f));
            best = Mathf.Min(best, Vector2.Distance(point, line[i - 1] + part * t));
        }
        return best;
    }
}
