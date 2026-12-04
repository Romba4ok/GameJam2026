using System;
using System.Linq;
using UnityEngine;
using static TestRunner;

// Экран «Улучшения»: на нём есть каждое настоящее улучшение и узлы не налезают друг на друга.
public static class UpgradeTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("upgrade-ui", UpgradeSuite) };

    static void UpgradeSuite()
    {
        var shown = UpgradeTree.Nodes.SelectMany(n => n.ids).ToArray();
        Check(shown.Length == Progression.All.Length && Progression.All.All(u => shown.Count(id => id == u.id) == 1),
            "на экране улучшений каждое улучшение ровно один раз");
        Check(UpgradeTree.Nodes.All(n => n.ids.Select((id, i) => Progression.Find(id).requires == (i == 0 ? null : n.ids[i - 1])).All(x => x)),
            "уровни узла идут в порядке требований");
        Check(UpgradeTree.Nodes.All(n => n.ids.All(id => Progression.Find(id).branch == UpgradeTree.Branches[n.branch])), "узел стоит в своей ветви");
        Rect Area(UpgradeNode n) => new Rect(n.at.x - UpgradeTree.Radius, n.at.y - UpgradeTree.Radius, UpgradeTree.Radius * 2, UpgradeTree.Radius * 2);
        Check(UpgradeTree.Nodes.All(a => UpgradeTree.Nodes.All(b => a == b || !Area(a).Overlaps(Area(b)))
                && !Area(a).Overlaps(UpgradeTree.Clock) && !Area(a).Overlaps(UpgradeTree.Panel)
                && Area(a).xMin >= 0 && Area(a).xMax <= MenuLayout.Width), "узлы не налезают друг на друга, на циферблат и панель");
        Check(UpgradeTree.Fragments(1) == "1 фрагмент" && UpgradeTree.Fragments(3) == "3 фрагмента" && UpgradeTree.Fragments(5) == "5 фрагментов"
            && UpgradeTree.Fragments(11) == "11 фрагментов" && UpgradeTree.Fragments(21) == "21 фрагмент", "слово «фрагмент» склоняется");
        Check(Resources.Load<Texture2D>("Upgrades/background") && Resources.Load<Texture2D>("Upgrades/clock"), "картинки экрана улучшений на месте");
    }
}
