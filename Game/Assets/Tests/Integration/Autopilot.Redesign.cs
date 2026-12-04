#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// "-base": одни и те же ракурсы локаций в полной и простой графике, время кадра и покадровые записи движения.
// Запускается на сборке до переделки и после неё: снимки с одним именем можно сравнивать напрямую.
//   TheThirteenthHour.exe -selftest <папка> -base [-only workshop,records]
public partial class Autopilot
{
    readonly List<string> frameLog = new List<string>();

    IEnumerator BaseProbe()
    {
        var kept = Atmosphere.LowQuality;
        yield return Wait(1f);
        M.NewGame();
        yield return Wait(1f);
        M.UI.SkipCutscene();
        yield return Wait(0.5f);
        CloseDialogs();
        keepAlive = true;
        bool Wanted(string part) => only == "" || only.Split(',').Contains(part);

        IEnumerator Go(string place)
        {
            foreach (var (seen, _) in GameUI.Cutscenes) S.SetFlag("cut_" + seen);
            M.UI.DebugGo(place);
            yield return Ready();
            M.UI.SkipCutscene();
            CloseDialogs();
            foreach (var foe in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) foe.enabled = false;
            for (var t = 0f; t < 9f; t += 1.5f) // всплывающие находки уходят
            {
                yield return Wait(1.5f);
                Sustain();
                CloseDialogs();
            }
        }

        IEnumerator Save(string name, string state)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(shots, name + ".png"));
            var lens = P.View.Lens.transform;
            frameLog.Add($"{name}; {M.LoadedLocation}; камера {lens.position:F2}, углы {lens.eulerAngles:F1}; герой {At:F2}; " +
                $"{Screen.width}x{Screen.height}; графика {(Atmosphere.LowQuality ? "простая" : "полная")}; время: {state}; флаги {S.Flags.Count}");
            yield return Wait(0.4f);
        }

        // Игровая камера из точки pos с поворотом yaw: в обоих профилях графики.
        IEnumerator Frame(string name, Vector3 pos, float yaw, string state = "обычный ход", float settle = 1.4f)
        {
            Sustain();
            P.SpawnAt(pos, Quaternion.Euler(0, yaw, 0), false);
            yield return Wait(settle);
            foreach (var low in new[] { false, true })
            {
                Atmosphere.LowQuality = low;
                yield return Wait(0.5f);
                Sustain();
                CloseDialogs();
                yield return Save($"{name}_{(low ? "low" : "full")}", state);
            }
            Atmosphere.LowQuality = false;
        }

        // Свободная камера: обзор комнаты.
        IEnumerator Free(string name, Vector3 from, Vector3 to)
        {
            P.View.enabled = false;
            P.View.Lens.fieldOfView = 62;
            P.View.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from));
            yield return Wait(1f);
            foreach (var low in new[] { false, true })
            {
                Atmosphere.LowQuality = low;
                yield return Wait(0.5f);
                yield return Save($"{name}_{(low ? "low" : "full")}", "обычный ход");
            }
            Atmosphere.LowQuality = false;
            P.View.enabled = true;
        }

        IEnumerator Cost(string label, Vector3 pos, float yaw)
        {
            P.SpawnAt(pos, Quaternion.Euler(0, yaw, 0), false);
            foreach (var low in new[] { false, true })
            {
                Atmosphere.LowQuality = low;
                yield return Wait(1f);
                Sustain();
                yield return Measure($"{label}_{(low ? "low" : "full")}");
            }
            Atmosphere.LowQuality = false;
        }

        // Мастерская без запертых решёток и урона от лезвий: ракурсы не зависят от фазы ловушек.
        void Open()
        {
            foreach (var flag in new[] { "faceless_defeated", "blades_passed", "armored_defeated" }) S.SetFlag(flag);
            foreach (var trap in FindObjectsByType<Trap>(FindObjectsSortMode.None)) trap.damage = 0;
        }

        // ---------- локации ----------
        if (Wanted("workshop"))
        {
            yield return Go("workshop");
            Open();
            yield return Wait(2f);
            var wheel = LoopMechanism.Find("gear_wheel");
            IEnumerator Pose(float pose)
            {
                for (var t = Time.realtimeSinceStartup + 25f; Mathf.Abs(wheel.Pose - pose) > 0.07f;)
                {
                    if (Time.realtimeSinceStartup > t) { Fail("шестерня не приходит в положение " + pose); yield break; }
                    Sustain();
                    yield return null;
                }
            }
            var view = new Vector3(0, 0.05f, 20.9f);
            P.SpawnAt(view, Quaternion.identity, false);
            yield return Wait(1.2f);
            foreach (var (state, pose, ability) in new[] { ("run", 0.6f, ""), ("slow", 1.6f, "slow"), ("stop_open", 2f, "stop"), ("stop_wrong", 0.55f, "stop") })
            {
                TimeController.Clear();
                if (ability == "slow") TimeController.Slow(120);
                foreach (var low in new[] { false, true })
                {
                    Atmosphere.LowQuality = low;
                    if (ability != "stop" || !low) // остановленное колесо остаётся в той же фазе для обоих профилей
                    {
                        yield return Wait(0.6f);
                        yield return Pose(pose);
                        if (ability == "stop") TimeController.Stop(120);
                    }
                    if (ability == "stop") yield return Wait(0.9f);
                    Sustain();
                    CloseDialogs();
                    yield return Save($"gear_{state}_{(low ? "low" : "full")}", $"{state}, положение колеса {wheel.Pose:0.00}");
                }
            }
            TimeController.Clear();
            Atmosphere.LowQuality = false;
            yield return Frame("workshop_gear_far", new Vector3(0, 0.05f, 27.5f), 180);
            yield return Free("workshop_gear_side", new Vector3(4.6f, 2.6f, 19.2f), new Vector3(0, 2.2f, 23.8f));
            yield return Frame("workshop_entry", new Vector3(0, 0.05f, 2f), 0);
            yield return Frame("workshop_blades", new Vector3(0, 0.05f, 14.8f), 0);
            yield return Frame("workshop_clockwork", new Vector3(0, 0.05f, 29.5f), 0);
            yield return Frame("workshop_lift", new Vector3(-0.8f, 0.05f, 43.6f), -24);
            yield return Frame("workshop_hall", new Vector3(0, 0.05f, 55.5f), 0);
            yield return Free("workshop_view0", new Vector3(0, 2.9f, 0.8f), new Vector3(0, 1.4f, 12));
            yield return Free("workshop_view1", new Vector3(2, 2.6f, 45), new Vector3(-4, 1f, 50));
            yield return Cost("workshop_gear", view, 0);
            yield return Cost("workshop_entry", new Vector3(0, 0.05f, 2f), 0);
        }
        if (Wanted("office"))
        {
            yield return Go("prologue");
            yield return Frame("office_spawn", new Vector3(-2.2f, 0.05f, 1.2f), 0);
            yield return Frame("office_door", new Vector3(0.6f, 0.05f, 5.4f), 100);
            yield return Free("office_view0", new Vector3(0, 2.5f, 0.4f), new Vector3(0, 1.2f, 5));
            yield return Free("office_view1", new Vector3(-3.8f, 2.8f, 6.8f), new Vector3(1.6f, 1f, 1.5f));
            yield return Free("office_view2", new Vector3(2.2f, 2.2f, 1), new Vector3(-3.5f, 1.5f, 7.5f));
            yield return Free("office_exit", new Vector3(1.6f, 2f, 2.4f), new Vector3(5f, 1.8f, 3.4f));
            yield return Free("office_missing", new Vector3(-1.6f, 2f, 3.4f), new Vector3(-4.9f, 2.2f, 4.1f));
            S.SetFlag("second_knock_answered");
            yield return Free("office_palm", new Vector3(3.1f, 1.7f, 2.5f), new Vector3(4.95f, 1.5f, 1.75f));
            yield return Cost("office", new Vector3(-2.2f, 0.05f, 1.2f), 0);
        }
        if (Wanted("london"))
        {
            yield return Go("street");
            yield return Frame("london_spawn", new Vector3(0, 0.05f, 2f), 0);
            yield return Frame("london_gate", new Vector3(0, 0.05f, 22f), 0);
            yield return Free("london_view0", new Vector3(0, 3.2f, -3.5f), new Vector3(0, 2.4f, 20));
            yield return Free("london_view1", new Vector3(4.5f, 2.2f, 5), new Vector3(-5, 1f, 12));
            yield return Free("london_view2", new Vector3(-3, 2f, 18), new Vector3(4, 2.6f, 36));
            yield return Free("london_lamp", new Vector3(-2.2f, 2f, 5.4f), new Vector3(-5.6f, 1.6f, 9.2f));
            yield return Free("london_arch", new Vector3(0, 2.2f, 21.2f), new Vector3(0, 3f, 27f));
            yield return Free("london_north", new Vector3(0, 2.4f, 28.5f), new Vector3(0, 4.5f, 45f));
            yield return Free("london_south", new Vector3(0, 2.5f, 7f), new Vector3(0, 3f, -8f));
            yield return Cost("london", new Vector3(0, 0.05f, 2f), 0);
        }
        if (Wanted("asylum"))
        {
            yield return Go("asylum");
            yield return Frame("asylum_spawn", new Vector3(0, 0.05f, 2f), 0);
            yield return Frame("asylum_bridge", new Vector3(0, 0.05f, 9.6f), 0);
            yield return Frame("asylum_cell", new Vector3(-0.4f, 0.05f, 33f), -35);
            yield return Free("asylum_view0", new Vector3(0, 2.8f, 0.8f), new Vector3(0, 1f, 14));
            yield return Free("asylum_view1", new Vector3(-3, 2.5f, 20), new Vector3(4.5f, 0.8f, 27));
            yield return Free("asylum_view2", new Vector3(2, 2.4f, 33.5f), new Vector3(-3.5f, 1.2f, 40));
            yield return Cost("asylum", new Vector3(0, 0.05f, 2f), 0);
        }
        if (Wanted("archive"))
        {
            yield return Go("archive");
            yield return Frame("archive_spawn", new Vector3(0, 0.05f, 2f), 0);
            yield return Frame("archive_safe", new Vector3(0, 0.05f, 12f), 0);
            yield return Free("archive_view0", new Vector3(0, 2.9f, 0.8f), new Vector3(0, 1.2f, 14));
            yield return Free("archive_view1", new Vector3(3, 2.6f, 17.5f), new Vector3(-3, 1f, 8));
            yield return Cost("archive", new Vector3(0, 0.05f, 2f), 0);
        }
        if (Wanted("cathedral"))
        {
            yield return Go("cathedral");
            yield return Frame("cathedral_spawn", new Vector3(0, 0.05f, 2f), 0);
            yield return Frame("cathedral_gear", new Vector3(0, 0.05f, 18f), 0);
            yield return Free("cathedral_view0", new Vector3(0, 4.5f, 1.2f), new Vector3(0, 3.5f, 31));
            yield return Free("cathedral_view1", new Vector3(-9, 3.5f, 20), new Vector3(4, 2f, 31));
            yield return Cost("cathedral", new Vector3(0, 0.05f, 2f), 0);
        }

        // Крупные планы механизмов этапа 3: щель ядра в первый кадр окна, привод с фиксатором, колокола.
        if (Wanted("mechanisms"))
        {
            yield return Go("workshop");
            var guard = FindFirstObjectByType<Clockwork>();
            if (guard == null) Fail("в мастерской нет Часового");
            else
            {
                Vector3 feet = guard.transform.position, from = feet + guard.transform.forward * 2.3f + Vector3.up * 1.5f, to = feet + Vector3.up * 1.2f;
                for (var i = 0; i < 400 && guard.CoreOpen; i++) guard.Tick(0.02f, null);
                yield return Free("core_closed", from, to);
                for (var i = 0; i < 400 && !guard.CoreOpen; i++) guard.Tick(0.02f, null);
                Check(guard.CoreOpen && guard.Gap >= 0.45f, "первый кадр окна: ядро открыто на " + guard.Gap.ToString("0.00"));
                yield return Free("core_first", from, to);
                guard.Tick(0.4f, null);
                yield return Free("core_open", from, to);
            }
            Vector3 eye = new(0.3f, 1.9f, 47.2f), mid = new(-2.6f, 0.9f, 48.7f);
            var lift = LoopMechanism.Find("lift");
            lift.ForceLock(1);
            yield return Wait(2f);
            yield return Free("drive_before", eye, mid); // платформа на середине, защёлка ещё отведена
            S.SetFlag("workshop_platform_fixed");
            yield return Free("drive_fixed", eye, mid);
            yield return Free("blades_close", new Vector3(2.6f, 2.2f, 15.2f), new Vector3(0, 0.5f, 18.2f));

            yield return Go("asylum");
            var pendulum = FindFirstObjectByType<Pendulum>();
            P.View.enabled = false;
            P.View.Lens.fieldOfView = 55;
            P.View.transform.SetPositionAndRotation(new Vector3(0, 2.4f, 5.2f), Quaternion.LookRotation(new Vector3(0, 0.6f, 3.4f)));
            foreach (var (name, side, echo) in new[] { ("bell_left", -1, false), ("bell_right", 1, false), ("bell_echo", 1, true) })
            {
                yield return Wait(2.2f);
                pendulum.Swing(side, echo);
                yield return Wait(0.3f);
                yield return Save(name, echo ? "эхо: колокол неподвижен" : "настоящий удар");
            }
            P.View.enabled = true;

            // Ученик до и после спасения, печь и мост до перемотки, посреди неё и после.
            Vector3 bedEye = new(-3.2f, 2.1f, 37.2f), bed = new(-5.1f, 0.9f, 38f);
            yield return Free("pupil_loop", bedEye, bed);
            S.SetFlag("apprentice_saved");
            S.SetFlag("cell_door_held");
            yield return Wait(1f);
            yield return Free("pupil_saved", bedEye, bed);
            yield return Free("chair", new Vector3(0.4f, 1.3f, 36.6f), new Vector3(-1.3f, 0.5f, 35.4f));
            Vector3 stoveEye = new(-3.5f, 1.9f, 34.2f), stove = new(-5.2f, 0.8f, 35.2f);
            yield return Free("stove_ash", stoveEye, stove);
            S.SetFlag("stove_restored");
            FindObjectsByType<TemporalObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(o => o.objectId == "asylum_stove").Apply(true);
            yield return Wait(0.3f);
            yield return Free("stove_open", stoveEye, stove);
            var span = FindObjectsByType<TemporalObject>(FindObjectsSortMode.None).First(o => o.objectId == "asylum_bridge");
            P.View.enabled = false;
            P.View.Lens.fieldOfView = 60;
            P.View.transform.SetPositionAndRotation(new Vector3(2.9f, 2.7f, 12.1f), Quaternion.LookRotation(new Vector3(-3.2f, -2.8f, 3.6f)));
            yield return Wait(0.5f);
            yield return Save("bridge_broken", "мост разрушен");
            Check(span.RestorePast(), "мост перематывается");
            yield return Wait(0.45f);
            yield return Save("bridge_growing", "перемотка: 0,45 с");
            yield return Wait(1.2f);
            Check(span.restored.GetComponentsInChildren<Renderer>().All(r => r.enabled), "после перемотки виден весь мост");
            yield return Save("bridge_whole", "мост цел");
            P.View.enabled = true;
        }

        // Этап 4: документы и сейф архива, заслонки и рычаги собора.
        if (Wanted("vault"))
        {
            yield return Go("archive");
            foreach (var (name, x, z) in new[] { ("news_dead", -3.5f, 5.5f), ("news_fire", 3.5f, 7f), ("news_dawn", -3.5f, 8.5f) })
                yield return Free(name, new Vector3(x * 0.72f, 1.75f, z - 0.35f), new Vector3(x, 0.9f, z));
            yield return Free("safe_close", new Vector3(2.35f, 1.65f, 14.5f), new Vector3(3.4f, 1.36f, 15f));
            yield return Free("emily_table", new Vector3(-2.55f, 1.9f, 12.2f), new Vector3(-3.45f, 0.95f, 12.9f));
            yield return Free("guide", new Vector3(0, 2.4f, 1.6f), new Vector3(0, 1f, 12f));

            yield return Go("cathedral");
            Vector3 leftEye = new(-1f, 2f, 25.4f), left = new(-3.4f, 0.9f, 29.4f);
            yield return Free("trial_closed", leftEye, left);
            S.SetFlag("trial_gear_stopped");
            yield return Wait(2f);
            yield return Free("trial_open", leftEye, left);
            yield return Free("lever_forged", new Vector3(5f, 2f, 25f), new Vector3(6.5f, 1.35f, 26f));
            yield return Free("covers", new Vector3(0, 3.2f, 11f), new Vector3(0, 0.8f, 22f));
            // Бой по-настоящему: якорь I закрыт и открыт, замах Первого Артура, заслонка III с Элеонорой.
            S.SetFlag("true_brake_found");
            yield return Wait(1f);
            CloseDialogs();
            var boss = FindFirstObjectByType<Doppelganger>();
            if (boss == null) { Fail("Первый Артур не появился"); }
            else
            {
                boss.enabled = false;
                boss.Tick(0.02f, null); // ставит три якоря
                var first = boss.Anchors[0];
                Vector3 shieldEye = first.transform.position + new Vector3(3.4f, 2f, -1.4f), core = first.transform.position + Vector3.up * 1.2f;
                IEnumerator Shot(string name, bool open)
                {
                    P.View.enabled = false;
                    P.View.Lens.fieldOfView = 55;
                    P.View.transform.SetPositionAndRotation(shieldEye, Quaternion.LookRotation(core - shieldEye));
                    for (var t = Time.realtimeSinceStartup + 10f; first.ShieldOpen == open && Time.realtimeSinceStartup < t;) yield return null;
                    for (var t = Time.realtimeSinceStartup + 10f; first.ShieldOpen != open && Time.realtimeSinceStartup < t;) yield return null;
                    yield return new WaitForSecondsRealtime(0.15f);
                    yield return Save(name, open ? "якорь I: окно" : "якорь I: защита");
                    P.View.enabled = true;
                }
                yield return Shot("anchor1_closed", false);
                yield return Shot("anchor1_open", true);
                Vector3 face = boss.transform.position + boss.transform.forward * 4f + new Vector3(1.4f, 1.7f, 0), chest = boss.transform.position + Vector3.up * 1.3f;
                yield return Free("boss_rest", face, chest);
                for (var i = 0; i < 600 && boss.Ready < 0.9f; i++) boss.Tick(0.02f, P);
                Check(boss.Ready >= 0.9f, "ствол Первого Артура разгорается перед выстрелом");
                face = boss.transform.position + boss.transform.forward * 4f + new Vector3(1.4f, 1.7f, 0);
                yield return Free("boss_ready", face, boss.transform.position + Vector3.up * 1.3f);
                Vector3 eye = new(2f, 2.4f, 20.6f), at = new(4f, 1.2f, 25.6f);
                yield return Free("third_wait", eye, at);
                boss.Anchors[0].Disable();
                var second = boss.Anchors[1];
                second.PlatformMode = true;
                Check(second.Disable(), "якорь II отключён");
                var third = boss.Anchors[2];
                for (var i = 0; i < 60; i++) { boss.Tick(0.02f, null); yield return null; }
                yield return Wait(1.5f);
                var woman = FindFirstObjectByType<AnchorShutter>();
                Check((woman.holder.position - woman.post).magnitude < 0.2f, "Элеонора у рычага третьего якоря");
                yield return Free("third_ready", eye, at);
                for (var i = 0; i < 900 && !third.ShieldOpen; i++) { boss.Tick(0.02f, null); yield return null; }
                yield return Save("third_first_follow", "якорь III: первый кадр окна");
                yield return Wait(0.8f);
                yield return Free("third_open", eye, at);
                Check(third.ShieldOpen && woman.slab.localPosition.y > 2f, "заслонка поднята, пока якорь III открыт");
            }
        }

        if (Wanted("records")) yield return Records(Go, Open);

        Atmosphere.LowQuality = kept;
        PlayerPrefs.Save();
        File.WriteAllLines(Path.Combine(shots, $"frames_{(only == "" ? "all" : only.Replace(',', '_'))}.txt"), frameLog);
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }

    // Покадровая запись с фиксированным шагом времени: кадр каждые 1/fps секунды игры на любом компьютере.
    IEnumerator Record(string name, float seconds, int fps, Func<(Vector3 from, Vector3 at)?> eye, Action<float> script)
    {
        var folder = Path.Combine(shots, "rec_" + name);
        Directory.CreateDirectory(folder);
        var feet = new[] { Fx.Find(P.transform, "LeftFoot"), Fx.Find(P.transform, "RightFoot") };
        var track = new List<(Vector3 left, Vector3 right, Vector3 root)>();
        Time.captureFramerate = fps;
        for (var i = 0; i < Mathf.RoundToInt(seconds * fps); i++)
        {
            Sustain();
            script(i / (float)fps);
            yield return null;
            var camera = eye();
            P.View.enabled = camera == null;
            if (camera != null) P.View.Lens.transform.SetPositionAndRotation(camera.Value.from, Quaternion.LookRotation(camera.Value.at - camera.Value.from));
            yield return new WaitForEndOfFrame();
            track.Add((feet[0].position, feet[1].position, At));
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, $"{i:000}.jpg"), frame.EncodeToJPG(88));
            Destroy(frame);
        }
        Time.captureFramerate = 0;
        P.Push = null;
        P.View.enabled = true;
        // Опора: стопа у пола движется медленнее 15% хода героя. Считается по позициям щиколоток, без знания о самой анимации.
        var floor = track.Min(t => Mathf.Min(t.left.y - t.root.y, t.right.y - t.root.y));
        int moving = 0, standing = 0;
        for (var i = 1; i < track.Count; i++)
        {
            var step = track[i].root - track[i - 1].root;
            step.y = 0;
            if (step.magnitude < 0.002f) continue;
            moving++;
            foreach (var (now, before) in new[] { (track[i].left, track[i - 1].left), (track[i].right, track[i - 1].right) })
            {
                var drift = now - before;
                drift.y = 0;
                if (now.y - track[i].root.y - floor > 0.12f || drift.magnitude > step.magnitude * 0.15f) continue;
                standing++;
                break;
            }
        }
        if (moving > 5) Debug.Log($"AUTOTEST SLIP {name} ({fps} к/с): опорная стопа стоит на месте {standing / (float)moving:P0} времени хода ({standing} из {moving} кадров)");
    }

    IEnumerator Records(Func<string, IEnumerator> go, Action open)
    {
        // С новой игры: ракурсы выше могли пройти шестерню, а записи нужна непройденная.
        M.NewGame();
        yield return Wait(1f);
        M.UI.SkipCutscene();
        CloseDialogs();
        // Первый зал мастерской: пустой, ровный пол, никто не ходит перед камерой.
        yield return go("workshop");
        open();
        foreach (var foe in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) Destroy(foe.gameObject);
        yield return Wait(2f);
        (Vector3, Vector3)? Side() => (At + new Vector3(-3.1f, 1.3f, 0), At + Vector3.up * 0.85f);
        (Vector3, Vector3)? Front() => (At + new Vector3(0, 1.3f, 3.1f), At + Vector3.up * 0.85f);
        IEnumerator Walking(string name, Vector3 spot, Vector3 way, Func<(Vector3, Vector3)?> eye, int fps = 30, float yaw = 0)
        {
            P.SpawnAt(spot, Quaternion.Euler(0, yaw, 0), true);
            yield return Wait(1.2f);
            yield return Record(name, 2.6f, fps, eye, t => P.Push = t > 0.3f && t < 1.9f ? way : (Vector3?)null);
        }
        yield return Walking("walk_side", new Vector3(0, 0.05f, 2f), Vector3.forward, Side);
        yield return Walking("walk_side60", new Vector3(0, 0.05f, 2f), Vector3.forward, Side, 60);
        yield return Walking("walk_game", new Vector3(0, 0.05f, 2f), Vector3.forward, () => null);
        yield return Walking("walk_back", new Vector3(0, 0.05f, 11f), Vector3.back, Side);
        yield return Walking("walk_strafe", new Vector3(-2.5f, 0.05f, 7f), Vector3.right, Front);
        yield return Walking("walk_diagonal", new Vector3(-2.5f, 0.05f, 3f), new Vector3(0.7f, 0, 0.7f), Front);
        yield return Walking("walk_wall", new Vector3(4.6f, 0.05f, 9f), Vector3.forward, () => (At + new Vector3(-1f, 1.3f, -2.9f), At + Vector3.up * 0.85f), 30, 90);

        var wheel = LoopMechanism.Find("gear_wheel");
        P.SpawnAt(new Vector3(0, 0.05f, 21.3f), Quaternion.identity, true);
        yield return Wait(1f);
        for (var t = Time.realtimeSinceStartup + 25f; !(wheel.Pose > 1.35f && wheel.Pose < 1.5f) && Time.realtimeSinceStartup < t;) yield return null;
        var stopped = false;
        yield return Record("gear_pass", 4.2f, 30, () => null, t =>
        {
            if (!stopped && wheel.Pose >= 1.97f) stopped = P.TryStopTime();
            P.Push = stopped && t > 1.3f ? Vector3.forward : (Vector3?)null;
        });
        Check(stopped && At.z > 24.6f, "запись прохода: колесо остановлено у просвета и герой прошёл");
        TimeController.Clear();
        P.SpawnAt(new Vector3(0, 0.05f, 6f), Quaternion.identity, true);
        yield return Wait(1f);
        yield return Record("cane", 1f, 30, Side, t => { if (t > 0.09f && t < 0.12f) P.Strike(); });
    }
}
#endif
