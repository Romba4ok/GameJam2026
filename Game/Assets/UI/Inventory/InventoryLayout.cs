using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Разметка инвентаря в пикселях референса image/inventory.png (1672x941), категории и страницы.
public static class InventoryLayout
{
    public static int PerPage = 12; // самопроверка уменьшает, чтобы увидеть перелистывание на настоящих предметах

    public static readonly (string type, string label, Rect tab)[] Categories =
    {
        ("memory", "Воспоминания", new Rect(182, 107, 273, 48)),
        ("document", "Документы", new Rect(471, 107, 257, 48)),
        ("key", "Ключи", new Rect(743, 107, 203, 48)),
        ("evidence", "Улики", new Rect(961, 107, 189, 48)),
        ("magic", "Магические предметы", new Rect(1165, 107, 359, 48)),
    };

    public static readonly Rect Book = new Rect(125, 150, 1450, 750), Back = new Rect(712, 863, 247, 52), Sheet = new Rect(486, 90, 700, 760);
    // Пустое место правой страницы: картинка предмета, линии, название и описание.
    public const float PageCentre = 1181, PreviewTop = 207, PreviewHeight = 383, PreviewWidth = 420, TextTop = 706, TextBottom = 804, TextWidth = 470;

    static readonly float[] Columns = { 260, 404.5f, 549, 693.5f };

    // Ячейка 0..11: первый ряд выше остальных, как на макете.
    public static Rect Slot(int index)
    {
        var row = index / 4;
        var y = row == 0 ? 283f : row == 1 ? 465f : 614f;
        return new Rect(Columns[index % 4], y, 135.5f, row == 0 ? 172f : 139.5f);
    }

    // Книга с вкладками целиком помещается и на узких экранах; на 16:9 совпадает с макетом.
    public static Rect Frame(float width, float height)
    {
        var scale = Mathf.Min(Mathf.Max(width / MenuLayout.Width, height / MenuLayout.Height), width / 1420f, height / MenuLayout.Height);
        return new Rect((width - MenuLayout.Width * scale) / 2f, (height - MenuLayout.Height * scale) / 2f, MenuLayout.Width * scale, MenuLayout.Height * scale);
    }

    // Порядок как в справочнике предметов: не меняется после расхода и загрузки.
    public static List<string> Items(Inventory inventory, string type) =>
        ItemDb.Items.Where(p => p.Value.type == type && inventory.Count(p.Key) > 0).Select(p => p.Key).ToList();

    public static int Pages(int count) => Mathf.Max(1, (count + PerPage - 1) / PerPage);

    // Выбранным остаётся прежний предмет, а если его в категории нет, берётся первый.
    public static string Keep(List<string> items, string picked) => items.Contains(picked) ? picked : items.Count > 0 ? items[0] : "";
}
