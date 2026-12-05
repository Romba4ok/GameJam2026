using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static TestRunner;

public static class StoryTests
{
    public static (string, Action)[] Suites => new (string, Action)[]
    {
        ("story.leaves", LeafSuite), ("world.faces", FaceSuite),
        ("inventory", InventorySuite), ("progression", ProgressionSuite), ("quests", QuestSuite), ("prologue", PrologueSuite),
        ("investigation", InvestigationSuite), ("asylum", AsylumSuite), ("archive", ArchiveSuite), ("dialogs", DialogSuite),
        ("inheritance", InheritanceSuite), ("endings", EndingSuite), ("cycles", CycleSuite), ("achievements", AchievementSuite),
        ("checkpoints", CheckpointSuite), ("save", SaveSuite), ("world", WorldSuite),
    };

    // Накладывающиеся грани: меньшая выдвигается наружу, крупная и неподвижная остаются.
    static void FaceSuite()
    {
        Mesh Plate(float size) => new Mesh
        {
            vertices = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, size), new Vector3(size, 0, size), new Vector3(size, 0, 0) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
        };
        var space = new GameObject("faces").transform;
        Defight.Part Add(float size, bool movable) => new Defight.Part { node = space, mesh = Plate(size), movable = movable };
        var floor = Add(2f, false);
        var rug = Add(1f, true);
        var fringe = Add(0.5f, true);
        var apart = Add(1f, true);
        var far = apart.mesh.vertices;
        for (var i = 0; i < far.Length; i++) far[i] += Vector3.right * 5f;
        apart.mesh.vertices = far;
        var moved = Defight.Solve(space, new System.Collections.Generic.List<Defight.Part> { floor, rug, fringe, apart });
        Check(!moved.ContainsKey(floor) && !moved.ContainsKey(apart), "пол и отдельная плита остались на месте");
        Check(moved.ContainsKey(rug) && moved.ContainsKey(fringe) && moved[rug][0].y > 0.001f && moved[fringe][0].y > moved[rug][0].y + 0.001f,
            "ковёр встал над полом, а кайма над ковром");
        UnityEngine.Object.DestroyImmediate(space.gameObject);
    }

    static GameState New() => new GameState { Player = new FakePlayer() };
    static FakePlayer Of(GameState s) => (FakePlayer)s.Player;

    static void InventorySuite()
    {
        var s = New();
        var inv = s.Inventory;
        Check(inv.Add("fragment", 3) && inv.Add("fragment", 2) && inv.Count("fragment") == 5, "добавление и количество");
        Check(inv.Remove("fragment", 5) && inv.Count("fragment") == 0, "списание");
        Check(!inv.Remove("fragment") && !inv.Add("fragment", -1) && !inv.Remove("fragment", -1), "нет отрицательного количества");
        s.CollectMemory("fragment", 2, "r1");
        s.CollectMemory("fragment", 2, "r1");
        Check(inv.Count("fragment") == 2, "повторный reward_id игнорируется");
        Check(inv.Add("doc_letter") && !inv.Add("doc_letter") && inv.Count("doc_letter") == 1, "сюжетный предмет не дублируется");
        inv.Add("memory_lullaby");
        Check(inv.ActionsFor("memory_lullaby").Count == 0, "колыбельная решается только у ученика");
        Check(inv.ActionsFor("memory_lullaby", true).SequenceEqual(new[] { "absorb", "sacrifice", "keep" }), "у ученика три варианта");
        inv.Add("memory_emily");
        Check(inv.ActionsFor("memory_emily").SequenceEqual(new[] { "absorb", "keep" }) && !inv.ActionsFor("memory_emily").Contains("restore"), "воспоминание Эмили: поглотить или сохранить");
        Check(s.UseMemory("memory_emily", "keep") && inv.Count("memory_emily") == 1 && s.Has("emily_memory_preserved"), "сохранение не расходует");
        Check(s.UseMemory("memory_emily", "absorb") && inv.Count("memory_emily") == 0 && Of(s).HasUpgrade("capacity_1"), "поглощение даёт настоящее улучшение");
        Check(!s.UseMemory("memory_emily", "keep") && !inv.Add("memory_emily"), "поглощённое не вернуть");
    }

    static void ProgressionSuite()
    {
        var s = New();
        Check(!s.Buy("stop_duration_1"), "без ресурсов не купить");
        s.Inventory.Add("fragment", 20);
        Check(!s.Buy("stop_duration_2"), "второй уровень требует первый");
        Of(s).reject = true;
        Check(!s.Buy("stop_duration_1") && s.Inventory.Count("fragment") == 20, "отказ персонажа: без списания");
        Of(s).reject = false;
        Check(s.Buy("stop_duration_1") && s.Inventory.Count("fragment") == 17 && Of(s).HasUpgrade("stop_duration_1"), "покупка применяется и списывает один раз");
        Check(!s.Buy("stop_duration_1") && s.Inventory.Count("fragment") == 17, "повторной покупки нет");
        var loaded = New();
        loaded.FromData(s.ToData());
        Check(Of(loaded).HasUpgrade("stop_duration_1"), "улучшение восстановлено после загрузки");
        s.SetFlag("watch_taken");
        Check(Of(s).HasAbility("unlock_stop"), "часы дают остановку времени");
        s.SetFlag("workshop_entered");
        s.SetFlag("faceless_defeated");
        s.SetFlag("drive_manual_read");
        Check(Of(s).HasAbility("unlock_slow") && Of(s).HasAbility("unlock_rewind") && Of(s).HasAbility("unlock_restore"), "замедление, перемотка и локальная перемотка выдаются сюжетом");
    }

    static void QuestSuite()
    {
        var s = New();
        Check(s.Quests.Current().id == "q_prologue", "первая глава: пролог");
        s.SetFlag("revolver_taken");
        Check(Quests.Stage(s.Quests.Current(), s.Flags) == 0 && s.Quests.Completed.Count == 0, "действие вне очереди не закрывает главу");
        foreach (var stage in Quests.All[0].stages) s.SetFlag(stage[0]);
        Check(s.Quests.Completed.Contains("q_prologue") && s.Quests.Current().id == "q_murder", "порядок глав");
        var before = s.Inventory.Count("fragment");
        s.SetFlag("letter_read");
        Check(s.Inventory.Count("fragment") == before, "награда один раз");
        foreach (var q in Quests.All)
            foreach (var stage in q.stages) s.SetFlag(stage[0]);
        Check(s.Quests.Completed.Count == Quests.All.Length, "все главы проходимы");
        Check(new[] { "unlock_stop", "unlock_slow", "unlock_rewind", "unlock_restore" }.All(Of(s).HasAbility), "все способности получены по сюжету");
        Check(Quests.All.Select(q => q.id).SequenceEqual(new[] { "q_prologue", "q_murder", "q_gate", "q_workshop", "q_asylum", "q_archive", "q_thirteen" }), "семь глав нового сценария");
    }

    static void PrologueSuite()
    {
        var order = Quests.All[0].stages.Select(x => x[0]).ToList();
        Check(order.IndexOf("watch_taken") > order.IndexOf("second_knock_answered") && order.IndexOf("watch_taken") < order.IndexOf("corridor_echo_seen"), "часы берут раньше, чем касаются отпечатка");
        var s = New();
        var cues = new List<string>();
        s.Cue += c => cues.Add(c);
        s.SetFlag("letter_read");
        Check(cues.SequenceEqual(new[] { "knock" }), "письмо прочитано: первый стук");
        Check(s.EnterDialog("door_knock1") == "door_knock1", "первый стук: дверь");
        s.ChooseOption(Dialogs.Options(Dialogs.Nodes["door_knock1"], s)[0]);
        Check(s.Has("eleanor_met"), "Элеонора впущена");
        Check(s.EnterDialog("eleanor_office") == "eleanor_arrive" && s.Has("eleanor_greeted"), "Элеонора приносит завтрашнюю газету");
        s.SetFlag("future_newspaper_examined");
        Check(s.Unlocked.Contains("future_newspaper_examined"), "достижение за газету");
        Check(s.EnterDialog("eleanor_office") == "eleanor_photo" && s.Has("photo_changed") && cues.Count(c => c == "knock") == 2, "снимок меняется, второй стук");
        Check(s.EnterDialog("eleanor_office") == "eleanor_idle", "повторный разговор не повторяет сцену");
        var answer = Dialogs.Options(Dialogs.Nodes["door_knock2"], s).First(o => o.next == "door_answer");
        s.ChooseOption(answer);
        s.EnterDialog(answer.next);
        Check(s.Has("second_knock_answered") && s.Has("voice_heard") && cues.Contains("voice"), "спросить время: голос из тринадцатого часа");
        var hurry = New();
        hurry.EnterDialog("door_empty");
        Check(hurry.Has("second_knock_answered") && !hurry.Has("voice_heard"), "открыть сразу: пустой коридор, путь не закрыт");
    }

    static void InvestigationSuite()
    {
        var s = New();
        Of(s).energy = 4;
        Check(!s.ViewEcho("lamp", "echo_lamp", "lamp_echo_seen", out _) && Of(s).energy == 4, "мало энергии: нет эха и списания");
        Of(s).energy = 100;
        Check(s.ViewEcho("lamp", "echo_lamp", "lamp_echo_seen", out var first) && first && Of(s).energy == 92, "эхо стоит 8 и даёт улику");
        Check(s.ViewEcho("lamp", "echo_lamp", "lamp_echo_seen", out var again) && !again && Of(s).energy == 92, "повтор без списания и награды");
        Check(!s.CanSync(Timeline.Street) && !s.TrySync("street", Timeline.Street.Solution), "одного эха мало для синхронизации");
        s.ViewEcho("arch", "echo_arch", "arch_echo_seen", out _);
        Check(s.CanSync(Timeline.Street), "два эха: можно совмещать");
        Check(!s.TrySync("street", 0) && !s.TrySync("street", Timeline.Street.Solution + 1) && !s.Has("street_echo_synchronized"), "неверный сдвиг ничего не открывает");
        Check(Math.Abs(Timeline.Street.Solution - 3f) < 0.01f, "решение: удары колокола совпадают при сдвиге 3 с");
        Check(s.TrySync("street", Timeline.Street.Solution) && s.Has("street_echo_synchronized") && s.Inventory.Count("doc_chronology") == 1, "дорожки совмещены по колоколу");
        Check(s.TrySync("street", Timeline.Street.Solution) && s.Inventory.Count("doc_chronology") == 1, "повтор без второй награды");
        var merged = Timeline.Street.Merge(Timeline.Street.Solution);
        Check(merged.Count == Timeline.Street.a.events.Length + Timeline.Street.b.events.Length && merged.Select(e => e.t).SequenceEqual(merged.Select(e => e.t).OrderBy(t => t)), "общая хронология упорядочена");
        Check(!s.Answer(Timeline.Alibi, (Timeline.Alibi.correct + 1) % Timeline.Alibi.answers.Length) && !s.Has("alibi_reconstructed"), "неверный вывод отклонён без штрафа");
        Check(s.Answer(Timeline.Alibi, Timeline.Alibi.correct) && s.Has("alibi_reconstructed"), "алиби восстановлено: оба свидетеля правы");

        var bridge = new FakeObject();
        Check(!s.Restore(bridge, 10, "bridge_restored") && Of(s).energy == 84, "без способности не списывается");
        s.SetFlag("drive_manual_read");
        bridge.fail = true;
        Check(!s.Restore(bridge, 10, "bridge_restored") && Of(s).energy == 84, "неудача возвращает энергию");
        bridge.fail = false;
        Check(s.Restore(bridge, 10, "bridge_restored") && Of(s).energy == 74, "восстановление");
        Check(!s.Restore(bridge, 10, "bridge_restored") && Of(s).energy == 74, "восстановленное не списывает");
        s.Break("bridge");
        Check(s.Has("bridge_broken") && !s.Restored.Contains("bridge"), "разрушение снимает восстановление");
        Check(s.PayLocalRewind() && Of(s).energy == 64, "локальная перемотка стоит 10");
    }

    static void AsylumSuite()
    {
        var s = New();
        Check(!s.ChooseWing("south"), "без звонков выбор не засчитывается");
        s.SetFlag("asylum_bells_heard");
        Check(!s.ChooseWing("north") && s.Has("asylum_wrong_wing") && !s.Has("asylum_bell_puzzle_solved"), "ложный звонок ведёт в запертое крыло");
        Check(s.ChooseWing("south") && s.Has("asylum_bell_puzzle_solved") && s.Has("asylum_bells_heard"), "южное крыло, наблюдения сохранены");

        s.Inventory.Add("memory_lullaby");
        Check(!s.ResolveApprentice("sacrifice") && s.Inventory.Count("memory_lullaby") == 1, "без подпёртой двери жертва не принимается");
        s.SetFlag("cell_door_held");
        Check(s.ResolveApprentice("keep") && !s.Has("apprentice_saved") && s.Inventory.Count("memory_lullaby") == 1, "отложенное решение не тратит воспоминание");
        Check(s.ResolveApprentice("sacrifice") && s.Has("apprentice_saved") && s.Has("rare_memory_sacrificed") && s.Inventory.Count("memory_lullaby") == 0, "ученик спасён жертвой");
        Check(!s.ResolveApprentice("absorb") && !Of(s).HasUpgrade("stop_duration_1"), "пожертвованное нельзя поглотить");

        var a = New();
        a.Inventory.Add("memory_lullaby");
        a.SetFlag("cell_door_held");
        Check(a.ResolveApprentice("absorb") && Of(a).HasUpgrade("stop_duration_1") && a.Has("apprentice_lost") && !a.Has("apprentice_saved"), "поглощение даёт улучшение, ученик потерян");
        Check(!a.ResolveApprentice("sacrifice"), "поглощённое нельзя пожертвовать");

        var tray = New();
        tray.ViewEcho("cell_mattress", "", "cell_echo_mattress_seen", out _);
        tray.ViewEcho("cell_glass", "", "cell_echo_glass_seen", out _);
        Check(tray.TrySync("tray", Timeline.Tray.Solution) && tray.Has("apprentice_echo_synchronized") && tray.Has("archive_cipher_complete") && tray.Inventory.Count("doc_apprentice_sheet") == 1, "эхо ученика по подносу дают четвёртый символ");
        Check(!tray.Answer(Timeline.Order, (Timeline.Order.correct + 1) % Timeline.Order.answers.Length) && tray.Answer(Timeline.Order, Timeline.Order.correct) && tray.Has("altered_order_reconstructed") && tray.Inventory.Count("doc_altered_order") == 1, "подменённый приказ раскрыт");
        tray.SetFlag("stove_restored");
        Check(tray.Has("archive_key_found") && tray.Inventory.Count("key_archive") == 1, "альтернативный ключ архива из печи");
    }

    static void ArchiveSuite()
    {
        var s = New();
        Check(Cipher.Check(Cipher.Code) && !Cipher.Check(Cipher.Code.Reverse().ToArray()) && !Cipher.Check(new[] { "Колокол" }), "код протокола: обратный порядок");
        Check(!s.EnterCipher(Cipher.Code) && !s.Has("first_launch_heard"), "без четвёртого символа сейф не открыть");
        s.SetFlag("archive_cipher_complete");
        Check(!s.EnterCipher(new[] { "Ключ", "Луна", "Песочные часы", "Колокол" }), "прямой порядок не подходит");
        Check(s.EnterCipher(Cipher.Code) && s.Has("first_launch_heard") && s.Inventory.Count("doc_first_launch") == 1, "запись первого запуска");
        Check(s.EnterCipher(Cipher.Code) && s.Inventory.Count("doc_first_launch") == 1, "повтор без дубля");
        Check(!s.Answer(Timeline.Newspapers, (Timeline.Newspapers.correct + 1) % 3) && s.Answer(Timeline.Newspapers, Timeline.Newspapers.correct) && s.Has("emergency_protocol_understood") && s.Has("newspaper_timelines_compared"), "три газеты: остановить и вернуть — разные действия");
        Check(Endings.SacrificeKnown(s.Flags), "понят протокол «Последней жертвы»");
    }

    static void DialogSuite()
    {
        foreach (var node in Dialogs.Nodes)
        {
            foreach (var r in node.Value.route) Check(Dialogs.Nodes.ContainsKey(r.node), $"ветка {node.Key} → {r.node} существует");
            foreach (var o in node.Value.options)
                if (o.next != "") Check(Dialogs.Nodes.ContainsKey(o.next), $"вариант {node.Key} → {o.next} существует");
            if (node.Value.item != "") Check(ItemDb.Items.ContainsKey(node.Value.item), $"предмет разговора {node.Key}");
            if (node.Value.route.Length > 0) Check(node.Value.route.Last().need == "", $"у {node.Key} есть ветка по умолчанию");
        }
        var s = New();
        Check(s.EnterDialog("hale") == "hale_first" && s.Inventory.Count("testimony_hale") == 1 && s.EnterDialog("hale") == "hale_again", "Хейл: показания один раз");
        Check(s.EnterDialog("eleanor_london") == "eleanor_l1" && s.Has("eleanor_testimony_collected"), "Элеонора даёт свою версию");
        s.SetFlag("right_lever_identified");
        var warn = Dialogs.Options(Dialogs.Nodes["eleanor_cathedral"], s).First(o => o.next == "eleanor_warned_node");
        s.ChooseOption(warn);
        s.EnterDialog(warn.next);
        Check(s.Has("eleanor_warned") && !Dialogs.Options(Dialogs.Nodes["eleanor_cathedral"], s).Contains(warn), "Элеонора предупреждена один раз");
        var a = New();
        a.SetFlag("cell_door_held");
        Check(a.EnterDialog("apprentice") == "apprentice_choice" && Dialogs.Options(Dialogs.Nodes["apprentice_choice"], a).Count == 1, "без колыбельной ученик ждёт, путь не закрыт");
        a.Inventory.Add("memory_lullaby");
        var save = Dialogs.Options(Dialogs.Nodes["apprentice_choice"], a).First(o => o.action == "rescue_sacrifice");
        a.ChooseOption(save);
        Check(a.Has("apprentice_saved") && a.EnterDialog("apprentice") == "apprentice_free", "спасённый ученик благодарит");
        a.SetFlag("altered_order_reconstructed");
        a.EnterDialog("apprentice_key");
        Check(a.Inventory.Count("key_archive") == 1 && a.Has("archive_key_found"), "ученик отдаёт ключ архива");
    }

    static void InheritanceSuite()
    {
        var s = New();
        s.Inventory.Add("fragment", 11);
        s.Inventory.Add("doc_letter");
        s.Claim("monster_1");
        s.SetFlag("apprentice_resolved");
        Check(s.Inherit() == 3 && s.Inventory.Count("fragment") == 8, "смерть: потеря 30% вниз");
        Check(s.Inherit() == -1 && s.Cycles == 0, "смерть обрабатывается один раз и не начинает новую ночь");
        Of(s).controls = false;
        s.Respawn(Vector3.zero, Quaternion.identity);
        Check(Of(s).restored == 1 && Of(s).controls && !s.Dead, "возрождение и управление");
        Check(s.Inventory.Count("doc_letter") == 1 && s.Has("apprentice_resolved") && !s.Claim("monster_1"), "прогресс сохранён, награда не повторяется");
        s.Progression.Upgrades.Add("inheritance_1");
        s.Inventory.Add("fragment", 12);
        Check(s.Inherit() == 2 && s.Inventory.Count("fragment") == 18, "потеря 10% с наследованием");
        Check(Inheritance.Messages.Length == 3 && Inheritance.Messages.All(m => m.effect != ""), "три записки с эффектами");
    }

    static GameState Finale(params string[] flags)
    {
        var s = New();
        foreach (var f in flags) s.SetFlag(f);
        return s;
    }

    static void EndingSuite()
    {
        var s = Finale("emergency_protocol_understood", "archive_cipher_complete");
        Check(s.AvailableEndings().Count == 0 && !s.ChooseEnding("midnight"), "до якорей концовок нет");
        s.AnchorDestroyed(1);
        s.AnchorDestroyed(2);
        Check(!s.Has("boss_defeated"), "два якоря: машина ещё держится");
        s.AnchorDestroyed(3);
        Check(s.Has("boss_defeated") && s.AvailableEndings().SequenceEqual(new[] { "dawn", "last_sacrifice", "midnight" }), "три якоря: три концовки");
        var poor = Finale("anchor_1_destroyed", "anchor_2_destroyed", "anchor_3_destroyed");
        Check(poor.AvailableEndings().SequenceEqual(new[] { "dawn", "midnight" }), "без протокола жертва недоступна, тупика нет");
        Check(!poor.ChooseEnding("last_sacrifice") && poor.ChooseEnding("dawn") && !poor.ChooseEnding("midnight"), "выбор один раз");
        Check(poor.Has("ending_dawn") && poor.Unlocked.Contains("ending_dawn"), "достижение концовки");
        var warned = Endings.Epilogue("dawn", new HashSet<string> { "eleanor_warned", "apprentice_saved" }, new Inventory());
        var blind = Endings.Epilogue("dawn", new HashSet<string>(), new Inventory());
        Check(warned != blind && warned.Contains("ученик") && warned.Contains("распознала"), "эпилог зависит от решений");
        var inv = new Inventory();
        inv.Add("emily_drawing");
        Check(Endings.Epilogue("dawn", new HashSet<string>(), inv).Contains("рисунок"), "рисунок Эмили в эпилоге");
    }

    static GameState Midnight(string message)
    {
        var s = Finale("anchor_1_destroyed", "anchor_2_destroyed", "anchor_3_destroyed", "street_echo_synchronized", "apprentice_saved");
        s.Inventory.Add("fragment", 9);
        s.Inventory.Add("doc_letter");
        s.SetFlag("watch_taken");
        s.Progression.Upgrades.Add("stop_duration_1");
        Of(s).ApplyUpgrade("stop_duration_1");
        if (message != null) Check(s.LeaveMessage(message) && !s.LeaveMessage("msg_unknown"), "записка " + message);
        Check(s.ChooseEnding("midnight"), "выбрана полночь");
        return s;
    }

    static void CycleSuite()
    {
        var dawn = Finale("boss_defeated");
        dawn.ChooseEnding("dawn");
        Check(!dawn.BeginNextCycle(), "новая ночь только после «Снова полночь»");

        var s = Midnight(null);
        Check(s.BeginNextCycle(), "новая ночь начинается");
        Check(s.Cycles == 1 && s.Location == "Office" && s.Has("looped") && s.Ending == "", "счётчик циклов, кабинет");
        Check(!s.Has("street_echo_synchronized") && !s.Has("apprentice_saved") && s.Inventory.Count("doc_letter") == 0, "ночь, решения и предметы начинаются заново");
        Check(s.Inventory.Count("fragment") == 9 && Of(s).HasAbility("unlock_stop") && Of(s).HasUpgrade("stop_duration_1") && s.Unlocked.Contains("ending_midnight"), "сохранены фрагменты, способности, улучшения, достижения");
        Check(s.Quests.Current().id == "q_prologue", "главы начинаются с пролога");

        var bell = Midnight("msg_bell");
        bell.BeginNextCycle();
        Check(bell.Inherited == "msg_bell" && bell.Has("inherit_bell") && bell.Has("street_echo_synchronized") && bell.Inventory.Count("doc_chronology") == 1, "«Слушай колокол»: хронология восстановлена");
        var eleanor = Midnight("msg_eleanor");
        eleanor.BeginNextCycle();
        eleanor.SetFlag("photo_changed");
        var show = Dialogs.Options(Dialogs.Nodes["eleanor_idle"], eleanor).FirstOrDefault(o => o.next == "eleanor_knows");
        Check(show != null, "«Элеонора знает»: можно показать первое письмо");
        eleanor.ChooseOption(show);
        eleanor.EnterDialog(show.next);
        Check(eleanor.Has("eleanor_warned") && !eleanor.Has("street_echo_synchronized"), "Элеонора предупреждена с начала ночи");
        var drawing = Midnight("msg_drawing");
        drawing.BeginNextCycle();
        Check(drawing.Has("inherit_drawing") && !drawing.Has("inherit_bell"), "«Рисунок»: рисунок ждёт в кабинете");
        var twice = Midnight("msg_bell");
        twice.BeginNextCycle();
        twice.FromData(twice.ToData());
        Check(twice.Inventory.Count("doc_chronology") == 1 && twice.Inherited == "msg_bell", "эффект записки не повторяется при загрузке");
    }

    static void AchievementSuite()
    {
        Check(Achievements.All.Length >= 14 && Achievements.All.Select(a => a.flag).Distinct().Count() == Achievements.All.Length, "достижения без повторов");
        var s = New();
        var notes = new List<string>();
        s.Notice += n => notes.Add(n);
        s.SetFlag("alibi_reconstructed");
        s.SetFlag("alibi_reconstructed");
        Check(s.Unlocked.Contains("alibi_reconstructed") && notes.Count(n => n.StartsWith("Достижение")) == 1, "достижение открывается один раз");
        var loaded = New();
        loaded.FromData(s.ToData());
        Check(loaded.Unlocked.Contains("alibi_reconstructed"), "достижения сохраняются");
    }

    static void CheckpointSuite()
    {
        foreach (var cp in Checkpoints.All)
        {
            var s = New();
            var location = Checkpoints.Prepare(s, cp.id);
            Check(SaveSystem.IsLocation(location), $"точка {cp.id}: локация {location}");
            Check(cp.flags.All(s.Has), $"точка {cp.id}: состояние подготовлено");
        }
        var b = New();
        Checkpoints.Prepare(b, "boss");
        Check(b.Has("true_brake_found") && !b.Has("boss_defeated") && b.Inventory.Count("doc_first_launch") == 1, "точка боя: перед якорями");
        Check(Checkpoints.Prepare(New(), "nope") == null, "неизвестная точка отклоняется");
    }

    static void SaveSuite()
    {
        var path = Path.Combine(Application.temporaryCachePath, "test_save.json");
        SaveSystem.Erase(path);
        Check(SaveSystem.Read(path) == null, "нет сохранения");
        var s = New();
        s.Inventory.Add("fragment", 7);
        s.Claim("monster_1");
        s.SetFlag("apprentice_saved");
        s.Location = "Asylum";
        s.Restored.Add("asylum_bridge");
        s.Message = "msg_bell";
        Check(SaveSystem.Write(s.ToData(), path) && SaveSystem.Write(s.ToData(), path), "запись и перезапись");
        var loaded = New();
        loaded.FromData(SaveSystem.Read(path));
        loaded.FromData(SaveSystem.Read(path));
        Check(loaded.Inventory.Count("fragment") == 7 && loaded.Location == "Asylum" && loaded.Message == "msg_bell", "повторная загрузка");
        Check(loaded.Has("apprentice_saved") && loaded.Restored.Contains("asylum_bridge") && !loaded.Claim("monster_1"), "решения, объекты, награды");
        foreach (var broken in new[] { "{мусор", "[]", "", "{\"version\":99}" })
        {
            File.WriteAllText(path, broken);
            Check(SaveSystem.Read(path) == null, "повреждённое сохранение: " + broken);
        }
        File.WriteAllText(path, "{\"version\":1,\"location\":\"London\"}");
        Check(SaveSystem.Read(path) == null, "сохранение старого сюжета не загружается в новый");
        File.WriteAllText(path, "{\"version\":2,\"location\":\"Nowhere\",\"itemIds\":[\"fake\",\"fragment\",\"doc_letter\"],\"itemCounts\":[3,2,5],\"message\":\"msg_fake\"}");
        loaded.FromData(SaveSystem.Read(path));
        Check(loaded.Location == "Office" && loaded.Inventory.Count("fragment") == 2 && loaded.Inventory.Count("doc_letter") == 1 && loaded.Message == "", "чужие данные отбрасываются");
        Check(SaveSystem.FileName != "save.json", "новый сюжет пишет в отдельный слот");
        loaded.Reset();
        Check(loaded.Flags.Count == 0 && loaded.Cycles == 0 && !Of(loaded).HasUpgrade("stop_duration_1"), "новая игра сбрасывает прогресс");
        SaveSystem.Erase(path);
    }

    // Каждый документ рисуется бумагой, а названные игроком — своим видом.
    static void LeafSuite()
    {
        Check(ItemDb.Items.Where(p => p.Value.type == "document").All(p => Leaves.Of(p.Key, p.Value.name, p.Value.description).kind != LeafKind.Thing), "документы — это листы, а не вещи");
        var order = Leaves.Of("doc_order_arthur", "Заказ", ItemDb.Items["doc_order_arthur"].description);
        Check(order.kind == LeafKind.Order && order.sign == "А. Блэквуд" && order.body.Contains("Подпись заказчика"), "заказ на механизм — бланк с подписью");
        var photo = Leaves.Of("Фотография", "Фотография", "");
        Check(photo.kind == LeafKind.Photo && photo.body.Contains("Девочка лет семи. Имя на обороте стёрто, но пальцы сами ищут это место"), "фотография с подписью");
        Check(Leaves.Of("История болезни", "История болезни", "").kind == LeafKind.Case && Leaves.Of("doc_letter", "Письмо", "").kind == LeafKind.Letter, "история болезни и письмо");
        Check(Leaves.Of("testimony_hale", "Показания", "").kind == LeafKind.Dossier, "показания свидетеля — досье");
        var tomorrow = Leaves.Of("doc_future_newspaper", "Газета", ItemDb.Items["doc_future_newspaper"].description);
        Check(tomorrow.kind == LeafKind.Tomorrow && tomorrow.fresh.StartsWith("Элеонора Уорд"), "завтрашняя газета: свой лист с некрологом");
        var news = Leaves.Of("doc_news_evening", "Газета: вечер", "Дата та же. «Пожар у собора». Рядом снимок.");
        Check(news.kind == LeafKind.News && news.fresh.StartsWith("Пожар"), "газета с заголовком из цитаты");
        var whole = Leaves.Of("doc_letter", "Письмо", "");
        var glance = Leaves.Glance(whole);
        Check(glance.body.Contains("Впусти Элеонору") && glance.body.Length < whole.body.Length && glance.more == whole, "письмо: сначала ключевая строка, целиком по действию");
        Check(Leaves.Of("revolver", "Револьвер", "x").kind == LeafKind.Thing, "вещь показывается картинкой");
    }

    static void WorldSuite()
    {
        // Флаги, которые ставит код, а не объект сцены.
        var sources = new HashSet<string> { "faceless_defeated", "armored_defeated", "boss_defeated", "cathedral_entered", "asylum_reached",
            "london_reached", "workshop_entered", "archive_entered", "ending_chosen", "upgrades_seen", "looped", "voice_heard", "eleanor_warned",
            "anchor_1_destroyed", "anchor_2_destroyed", "anchor_3_destroyed", "archive_cipher_complete", "archive_unlocked", "first_launch_heard",
            "asylum_bells_heard", "asylum_bell_puzzle_solved", "asylum_wrong_wing", "trial_gear_stopped", "trial_gear_locked", "emily_memory_resolved",
            "emily_memory_preserved", "emily_memory_consumed", "rare_memory_sacrificed", "apprentice_saved", "apprentice_lost", "apprentice_resolved",
            "newspaper_timelines_compared", "final_message_selected", "boss_platform_broken", "archive_key_found" };
        sources.UnionWith(Inheritance.Messages.Select(m => "inherit_" + m.id.Substring(4)));
        sources.UnionWith(Timeline.Puzzles.Select(p => p.flag));
        sources.UnionWith(Timeline.Questions.Select(q => q.flag));
        sources.UnionWith(Endings.All.Keys.Select(e => "ending_" + e));
        foreach (var node in Dialogs.Nodes.Values)
        {
            sources.Add(node.flag);
            sources.UnionWith(node.options.Select(o => o.flag));
        }
        var needed = new HashSet<string>();
        foreach (var location in SaveSystem.Locations)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/World/Locations/{location}.unity", OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            T[] All<T>() where T : Component => roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();
            var items = All<Interactable>();
            Check(roots.Count(r => r.name == "SpawnPoint") == 1, location + ": один SpawnPoint");
            Check(items.Length > 0 && items.All(i => i.Body != null && i.prompt != ""), location + ": интерактивные объекты с коллайдером и подсказкой");
            Check(items.All(i => i.item == "" || ItemDb.Items.ContainsKey(i.item)), location + ": предметы существуют");
            Check(items.Where(i => i.kind == Interactable.Kind.Door).All(i => SaveSystem.IsLocation(i.target)), location + ": двери ведут в существующие локации");
            Check(items.Where(i => i.kind == Interactable.Kind.Door && i.arrive == "").GroupBy(i => i.target).All(g => g.Count() == 1), location + ": дверь назад однозначна");
            Check(All<Main>().Length == 0 && All<GameUI>().Length == 0 && All<PlayerController>().Length == 0, location + ": без копий персонажа и интерфейса");
            Check(All<MonoBehaviour>().All(m => m != null), location + ": нет потерянных скриптов");
            if (All<EnemySpawn>().Length > 0)
                Check(All<NavMeshSurface>().Any(n => n.navMeshData != null), location + ": навигационная сетка");
            foreach (var i in items)
            {
                if (i.flag != "") sources.Add(i.flag);
                if (i.kind == Interactable.Kind.Echo) sources.Add("seen_" + i.echoId);
                needed.UnionWith(i.requires);
            }
            foreach (var m in All<LoopMechanism>()) sources.Add(m.objectId + "_locked");
            foreach (var g in All<MechanismGate>()) if (g.passFlag != "") sources.Add(g.passFlag);
            foreach (var l in All<FlagLine>()) sources.Add(l.flag);
            foreach (var f in All<FlagSwitch>()) needed.UnionWith((f.showWhen + "," + f.hideWhen).Split(',').Where(x => x != ""));
        }
        needed.UnionWith(Quests.All.SelectMany(q => q.stages).Select(stage => stage[0]));
        needed.UnionWith(Achievements.All.Select(a => a.flag));
        needed.UnionWith(Checkpoints.All.SelectMany(c => c.flags));
        var orphan = needed.Where(f => !sources.Contains(f)).ToArray();
        Check(orphan.Length == 0, "каждый нужный флаг где-то ставится " + string.Join(", ", orphan));
        Check(EditorBuildSettings.scenes.Length == SaveSystem.Locations.Length + 1 + Main.Arenas.Length, "все сцены в списке сборки");
        Check(EditorBuildSettings.scenes[0].path.EndsWith("/Main.unity"), "игра начинается со сцены Main");
        foreach (var arena in Main.Arenas)
        {
            var roots = EditorSceneManager.OpenScene($"Assets/Tests/Gameplay/Arenas/{arena}.unity", OpenSceneMode.Single).GetRootGameObjects();
            Check(roots.Count(r => r.name == "SpawnPoint") == 1 && roots.Any(r => r.GetComponent<ArenaBoot>()), arena + ": точка появления и самозапуск");
            Check(roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)).All(m => m != null), arena + ": нет потерянных скриптов");
        }
    }

    class FakePlayer : IPlayer
    {
        public float energy = 100;
        public bool reject, controls = true;
        public int restored;
        readonly HashSet<string> abilities = new HashSet<string> { "unlock_echo" };
        readonly HashSet<string> upgrades = new HashSet<string>();
        public bool ApplyUpgrade(string id) => !reject && upgrades.Add(id);
        public bool HasUpgrade(string id) => upgrades.Contains(id);
        public void UnlockAbility(string id) => abilities.Add(id);
        public bool HasAbility(string id) => abilities.Contains(id);
        public bool TrySpendTime(float amount) { if (amount > energy) return false; energy -= amount; return true; }
        public void RestoreTime(float amount) => energy += amount;
        public PlayerStats GetStats() => new PlayerStats { energy = energy };
        public void SetControlsEnabled(bool enabled) => controls = enabled;
        public void SpawnAt(Vector3 position, Quaternion rotation, bool restore) { if (restore) { restored++; energy = 100; } }
        public void ResetRun() { abilities.Clear(); abilities.Add("unlock_echo"); upgrades.Clear(); energy = 100; }
        public void Resupply() { }
    }

    class FakeObject : ITemporalObject
    {
        public bool fail;
        bool done;
        public string ObjectId => "bridge";
        public string State => done ? "restored" : "broken";
        public bool CanRestore() => !done;
        public bool RestorePast() => !fail && (done = true);
    }
}
