using System.Linq;
using UnityEngine;

// Что происходит при взаимодействии. Данные объектов лежат в сценах.
public static class Director
{
    public const float RestoreCost = 15f, RewindSeconds = 3f;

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
        var hero = PlayerController.Current;
        if (hero)
        {
            // Эхо слушают по часам, остального касаются рукой.
            if (it.kind == Interactable.Kind.Echo) hero.Model.WatchFlare(Fx.Future, PlayerModel.Gesture.Look);
            else hero.Model.Use();
        }
        Animate(it, state);

        switch (it.kind)
        {
            case Interactable.Kind.Inspect:
                var taken = it.item != "" && state.Give(it.item);
                state.SetFlag(it.flag);
                if (it.flag == "true_brake_found") ui.Show(it.title, it.text, ("Дальше", () => ui.PlayCutscene("meeting", ui.FirstArthur)));
                else if (it.item == "memory_lullaby" || it.item == "" && (it.title == "Правая защёлка" || it.title == "Настоящий тормоз")) ui.Show(it.title, it.text);
                else if (taken && ui.Brief(it.item)) { } // вещь взята: хватает строки, стол остаётся открытым
                else if (taken && it.item == "doc_letter") ui.ReadLetter(it.title, it.text);
                else
                {
                    ui.Read(it.item != "" ? it.item : it.title, it.title, it.text, taken);
                    if (it.item == "doc_future_newspaper") ui.LeafClosed = ui.NewspaperRead;
                }
                break;
            case Interactable.Kind.Door:
                state.SetFlag(it.flag);
                if (main.InArena) main.ToMenu(); // выход с арены не трогает сохранение
                else main.Travel(it.target, door: it.GetComponent<DoorSwing>());
                break;
            case Interactable.Kind.Echo:
                if (!state.ViewEcho(it.echoId, it.item, it.flag, out _))
                {
                    ui.Notify("Не хватает временной энергии. Найдите якорь или принесите жертву (G).");
                    return;
                }
                Spinner.Wake(it.transform);
                Fx.Ring(it.transform.position + Vector3.up * 0.05f, 2.6f, Fx.Past, 0.9f);
                ui.EchoFlash();
                if (!ui.Brief(it.flag)) ui.Show(it.title, it.text);
                break;
            case Interactable.Kind.Anchor:
                var t = main.PlayerObject.transform;
                main.Player.SpawnAt(t.position, t.rotation, true);
                main.Player.Resupply();
                Spinner.Wake(it.transform);
                Fx.Ring(it.transform.position + Vector3.up * 0.1f, 3f, Fx.Past, 0.8f);
                Fx.Ring(it.transform.position + Vector3.up * 1.2f, 1.5f, Fx.Past, 0.6f);
                Fx.Sparks(it.transform.position + Vector3.up * 1.1f, Fx.Past, 26, 3.5f);
                state.SetFlag(it.flag);
                ui.Notify("Временной якорь: здоровье и энергия восстановлены. Патроны ищите по пути.");
                main.Save();
                break;
            case Interactable.Kind.Restore:
                var target = it.GetComponent<TemporalObject>();
                if (!target.CanRestore()) ui.Notify("Прошлое уже восстановлено.");
                else if (!main.Player.HasAbility("unlock_restore")) ui.Show(it.title, it.lockedText);
                else if (state.Restore(target, RestoreCost, it.flag)) ui.Show(it.title, it.text);
                else ui.Notify("Не хватает временной энергии. Временной якорь рядом восстановит её.");
                break;
            case Interactable.Kind.Desk:
                ui.OpenDesk(it);
                break;
            case Interactable.Kind.Board:
                ui.Open("board");
                break;
            case Interactable.Kind.Upgrades:
                state.SetFlag("upgrades_seen");
                Spinner.Wake(it.transform);
                ui.Open("upgrades");
                break;
            case Interactable.Kind.ClockLock:
                if (state.Has(it.flag)) ui.Notify("Замок уже открыт.");
                else ui.Open("clock");
                break;
            case Interactable.Kind.Memory:
                state.Give(it.item);
                state.SetFlag(it.flag);
                ui.MemoryChoice(it.item);
                break;
            case Interactable.Kind.Witness:
            case Interactable.Kind.Talk:
                Lively.Speaker = it.transform.root;
                ui.Dialog(it.target);
                break;
            case Interactable.Kind.Final:
                ui.EndingChoice();
                break;
            case Interactable.Kind.Puzzle:
                Puzzle(it, main);
                break;
            case Interactable.Kind.Mechanism:
                Mechanism(it, main);
                break;
        }
    }

    // Вещь, которая сейчас пропадёт из мира, летит к герою; рычаги, защёлки и опоры дёргаются.
    static void Animate(Interactable it, GameState state)
    {
        var thing = it.transform.Find("Object");
        var shown = it.GetComponent<FlagSwitch>();
        if ((it.kind == Interactable.Kind.Inspect || it.kind == Interactable.Kind.Memory) && shown && it.flag != "" && !state.Has(it.flag) && shown.hideWhen.Split(',').Contains(it.flag))
            Flight.Copy(thing ? thing : it.transform, Flight.ToHero(it.Point));
        else if (it.kind == Interactable.Kind.Restore || it.kind == Interactable.Kind.Mechanism || it.kind == Interactable.Kind.Puzzle || it.kind == Interactable.Kind.Final)
            Nudge.Rock(thing);
    }

    static void Puzzle(Interactable it, Main main)
    {
        var state = main.State;
        var ui = main.UI;
        var parts = it.target.Split(':');
        switch (parts[0])
        {
            case "sync":
                var puzzle = Timeline.Find(parts[1]);
                if (!state.CanSync(puzzle)) ui.Show(it.title, it.lockedText);
                else ui.OpenSync(puzzle.id);
                break;
            case "question":
                ui.OpenQuestion(parts[1]);
                break;
            case "cipher":
                if (state.Has("first_launch_heard")) ui.Read("doc_first_launch", it.title, ItemDb.Items["doc_first_launch"].description);
                else ui.Open("cipher");
                break;
            case "bells":
                ui.PlayBells(it);
                break;
            case "wing":
                if (!state.Has("asylum_bells_heard")) ui.Show(it.title, "Двери одинаковые. Сначала прислушайтесь к звонкам у маятника.");
                else if (state.ChooseWing(parts[1])) ui.Show(it.title, it.text);
                else
                {
                    // Коридор возвращает к началу. Наблюдения остаются в журнале.
                    main.Player.SpawnAt(main.SpawnPoint.position, main.SpawnPoint.rotation, false);
                    ui.Show("Коридор замкнулся", "Северное крыло уже заперто: вы снова у входа.\n\nЗвонков было три, но маятник качнулся одинаково на втором и третьем. Может, один из них — эхо?");
                }
                break;
            case "trial":
                var gear = LoopMechanism.Find("trial_gear");
                if (state.Has("trial_gear_stopped")) ui.Notify("Шестерня уже сверена с протоколом.");
                else if (gear != null && gear.TryLock(gear.lockable))
                {
                    state.SetFlag("trial_gear_locked");
                    state.SetFlag("trial_gear_stopped");
                    ui.Show(it.title, it.text);
                }
                else ui.Show(it.title, it.lockedText);
                break;
            case "anchor2":
                var boss = Doppelganger.Active;
                var anchor = boss != null && boss.Anchors.Count == 3 ? boss.Anchors[1] : null;
                if (anchor == null || anchor.IsDead) ui.Notify("Этот якорь уже отключён.");
                else if (!anchor.Active) ui.Notify("Якорь ещё спит. Сначала разбейте первый.");
                else if (state.Has("boss_platform_broken")) ui.Notify("Площадка разрушена. Перемотайте её (E у обломков).");
                else if (main.PlayerObject.transform.position.y < 0.9f) ui.Notify("Поднимитесь на площадку к якорю.");
                else anchor.Disable();
                break;
        }
    }

    // Локальное время одного механизма: перемотать или закрепить. Сюжетные флаги это не сбрасывает.
    static void Mechanism(Interactable it, Main main)
    {
        var state = main.State;
        var ui = main.UI;
        var parts = it.target.Split(':');
        var m = LoopMechanism.Find(parts[1]);
        if (m == null) return;
        if (parts[0] == "raise")
        {
            if (m.Locked >= 0 || m.Driving || state.Has(it.flag)) ui.Notify("Уже сделано.");
            else if (m.Drive(m.lockable, 2.2f, true))
            {
                // Окно здесь не открываем: оно закрыло бы саму анимацию.
                state.SetFlag(m.objectId + "_locked");
                state.SetFlag(it.flag);
                ui.Notify(it.text);
            }
        }
        else if (parts[0] == "park")
        {
            if (m.Locked >= 0) ui.Notify("Платформа уже закреплена.");
            else if (m.Driving || m.Parked) ui.Notify("Привод держит платформу. Закрепите её средним фиксатором (E).");
            else if (!main.Player.HasAbility("unlock_restore")) ui.Show(it.title, it.lockedText);
            else if (!state.PayLocalRewind()) ui.Notify("Не хватает временной энергии. Якорь рядом восстановит её.");
            else if (m.Drive(m.lockable, RewindSeconds, false)) ui.Notify("Привод поднимает платформу к фиксатору. Подойдите к фиксатору и нажмите E.");
        }
        else if (parts[0] == "lock")
        {
            if (m.Locked >= 0) ui.Notify("Уже закреплено.");
            else if (m.TryLock(m.lockable))
            {
                state.SetFlag(m.objectId + "_locked");
                state.SetFlag(it.flag);
                ui.Show(it.title, it.text);
            }
            else ui.Show(it.title, it.failText != "" ? it.failText : it.lockedText);
        }
    }
}
