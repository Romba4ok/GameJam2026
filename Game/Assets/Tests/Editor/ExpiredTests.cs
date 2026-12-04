using System;
using System.Linq;
using UnityEngine;
using static TestRunner;

public static class ExpiredTests
{
    public static (string, Action)[] Suites => new (string, Action)[] { ("time-expired", Suite) };

    static void Suite()
    {
        var art = new[] { "face", "ring", "numerals", "broken", "cracks", "hand_minute", "hand_hour", "pin", "line", "button" }
            .Concat(Enumerable.Range(0, ExpiredLayout.Fragments.Length).Select(i => "fragment" + i)).ToList();
        var lost = art.Where(n => !Resources.Load<Texture2D>("TimeExpired/" + n)).ToList();
        Check(lost.Count == 0, "все картинки «Время истекло» на месте: " + string.Join(", ", lost));
        var face = Resources.Load<Texture2D>("TimeExpired/broken");
        Check(face && face.width == (int)ExpiredLayout.Clock.width && face.height == (int)ExpiredLayout.Clock.height, "слои часов в размере разметки: циферблат остаётся круглым");

        Check(ExpiredLayout.Cycle(1) == "Временной цикл: 01" && ExpiredLayout.Cycle(7).EndsWith("07") && ExpiredLayout.Cycle(12).EndsWith(" 12")
            && ExpiredLayout.Cycle(100).EndsWith(" 100") && ExpiredLayout.Lost(0) == "Потеряно фрагментов: 0", "номер цикла минимум из двух цифр, нулевая потеря показывается");

        Check(ExpiredLayout.State(0, -1) == ExpiredState.Entering && ExpiredLayout.State(ExpiredLayout.Ready, -1) == ExpiredState.Waiting
            && ExpiredLayout.State(600, -1) == ExpiredState.Waiting && ExpiredLayout.State(600, 0) == ExpiredState.Rewinding
            && ExpiredLayout.State(600, ExpiredLayout.Rewind) == ExpiredState.Loading, "этапы: вступление, ожидание игрока, перемотка, загрузка");
        Check(!ExpiredLayout.CanSkip(1, 1.5f) && !ExpiredLayout.CanSkip(2, 0.3f) && ExpiredLayout.CanSkip(2, 1f) && !ExpiredLayout.CanSkip(2, ExpiredLayout.Ready),
            "пропуск только на повторах и после безопасной паузы");

        foreach (var (w, h) in new[] { (1280, 720), (1366, 768), (1920, 1080), (2560, 1440), (3840, 2160), (1280, 1024), (2560, 1080) })
        {
            var frame = ExpiredLayout.Frame(w, h);
            var scale = frame.width / MenuLayout.Width;
            var screen = new Rect(-0.5f, -0.5f, w + 1, h + 1);
            bool Visible(Rect r) => screen.Contains(frame.position + r.min * scale) && screen.Contains(frame.position + r.max * scale);
            Check(Mathf.Abs(scale - frame.height / MenuLayout.Height) < 0.001f && Visible(ExpiredLayout.Clock) && Visible(ExpiredLayout.ButtonArt)
                && Visible(new Rect(ExpiredLayout.CentreX - 420, ExpiredLayout.TitleY - 70, 840, 140)), $"{w}x{h}: заголовок, часы и кнопка в кадре без искажений");
        }
        Check(ExpiredLayout.Fragments.All(f => f.rest.yMin > ExpiredLayout.Line.yMax && f.rest.yMax < ExpiredLayout.CycleY - 20
            && ExpiredLayout.Clock.Contains(f.rest.center)), "осколки застыли вокруг часов и не лезут на надписи");

        var state = new GameState();
        Check(state.Inherit() == 0 && state.Cycles == 1 && state.Inherit() == -1 && state.ToData().cycles == 1,
            "без фрагментов терять нечего; один цикл завершается один раз и попадает в сохранение");
    }
}
