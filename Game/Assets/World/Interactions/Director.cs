// Что происходит при взаимодействии. Данные объектов лежат в сценах.
public static class Director
{
    public const float RestoreCost = 15f;

    public static void Run(Interactable it)
    {
        var main = Main.I;
        var state = main.State;
        var ui = main.UI;
        foreach (var flag in it.requires)
            if (!state.Has(flag))
            {
                ui.Show(it.title, it.lockedText);
                return;
            }

        if (it.kind == Interactable.Kind.Door) Sounds.Play(Sfx.Door);
        else if (it.kind == Interactable.Kind.Inspect) Sounds.Play(Sfx.Paper);

        switch (it.kind)
        {
            case Interactable.Kind.Inspect:
                if (it.item != "") state.Give(it.item);
                ui.Show(it.title, it.text);
                state.SetFlag(it.flag);
                break;
            case Interactable.Kind.Door:
                state.SetFlag(it.flag);
                if (main.InArena) main.ToMenu(); // выход с арены не трогает сохранение
                else main.Travel(it.target);
                break;
            case Interactable.Kind.Echo:
                if (!state.ViewEcho(it.echoId, it.item, it.flag, out _))
                {
                    ui.Notify("Не хватает временной энергии. Найдите якорь или принесите жертву (G).");
                    return;
                }
                ui.EchoFlash();
                ui.Show(it.title, it.text);
                break;
            case Interactable.Kind.Anchor:
                var t = main.PlayerObject.transform;
                main.Player.SpawnAt(t.position, t.rotation, true);
                main.Player.Resupply();
                state.SetFlag(it.flag);
                ui.Notify("Временной якорь: здоровье, энергия и патроны восстановлены.");
                main.Save();
                break;
            case Interactable.Kind.Restore:
                var target = it.GetComponent<TemporalObject>();
                if (!target.CanRestore()) ui.Notify("Прошлое уже восстановлено.");
                else if (!main.Player.HasAbility("unlock_restore")) ui.Show(it.title, it.lockedText);
                else if (state.Restore(target, RestoreCost, it.flag)) ui.Show(it.title, it.text);
                else ui.Notify("Не хватает временной энергии.");
                break;
            case Interactable.Kind.Board:
                ui.Open("board");
                break;
            case Interactable.Kind.Upgrades:
                state.SetFlag("upgrades_seen");
                ui.Open("upgrades");
                break;
            case Interactable.Kind.ClockLock:
                if (state.Has(it.flag)) ui.Notify("Замок уже открыт.");
                else ui.Open("clock");
                break;
            case Interactable.Kind.Memory:
                state.Give(it.item);
                ui.MemoryChoice(it.item);
                state.SetFlag(it.flag);
                break;
            case Interactable.Kind.Witness:
                ui.WitnessChoice(it);
                break;
            case Interactable.Kind.Final:
                ui.EndingChoice();
                break;
        }
    }
}
