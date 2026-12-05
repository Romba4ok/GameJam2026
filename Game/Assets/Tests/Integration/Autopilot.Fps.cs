#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// "-fps": одни и те же точки с поворотом камеры, маршруты, бой и эффекты времени в простой и полной графике.
//   TheThirteenthHour.exe -selftest <папка> -fps [-only office,asylum] [-parts points,route,combat,split] [-before]
// -before считает картинку как в сборке 25 (без подстройки разрешения, без предпрохода глубины, с SSAO в простой):
// «до» и «после» снимаются одной сборкой.
public partial class Autopilot
{
    readonly List<float> times = new List<float>();
    readonly List<Vector4> where = new List<Vector4>(); // место и поворот каждого кадра

    IEnumerator FpsProbe()
    {
        var args = System.Environment.GetCommandLineArgs();
        var at = System.Array.IndexOf(args, "-parts");
        var parts = (at >= 0 && at + 1 < args.Length ? args[at + 1] : "points,route,combat").Split(',');
        var before = args.Contains("-before");
        Atmosphere.Baseline = before;
        if (before) foreach (var data in Resources.FindObjectsOfTypeAll<UniversalRendererData>()) data.depthPrimingMode = DepthPrimingMode.Disabled;
        var kept = Atmosphere.LowQuality;
        yield return Wait(1f);
        M.NewGame();
        yield return Wait(1f);
        M.UI.SkipCutscene();
        CloseDialogs();
        keepAlive = true;
        bool Wanted(string part) => only == "" || only.Split(',').Contains(part);

        IEnumerator Go(string checkpoint, bool foes = false)
        {
            foreach (var (seen, _) in GameUI.Cutscenes) S.SetFlag("cut_" + seen);
            M.UI.DebugGo(checkpoint);
            yield return Ready();
            M.UI.SkipCutscene();
            CloseDialogs();
            if (!foes) foreach (var foe in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) foe.enabled = false;
            foreach (var trap in FindObjectsByType<Trap>(FindObjectsSortMode.None)) trap.damage = 0;
            for (var t = 0f; t < 8f; t += 1f)
            {
                yield return Wait(1f);
                Sustain();
                CloseDialogs();
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }

        void Clear() { times.Clear(); where.Clear(); }

        void Frame()
        {
            times.Add(Time.unscaledDeltaTime);
            where.Add(new Vector4(At.x, At.y, At.z, Mathf.Repeat(P.View.Yaw, 360f)));
        }

        void Report(string kind, string place, string spot)
        {
            if (times.Count == 0) return;
            var sorted = times.OrderBy(t => t).ToArray();
            var worst = times.IndexOf(sorted[sorted.Length - 1]);
            // Самое тяжёлое место: десять кадров подряд с наибольшей суммой.
            var heavy = 0;
            var most = 0f;
            for (var i = 0; i + 10 <= times.Count; i++)
            {
                var sum = 0f;
                for (var k = 0; k < 10; k++) sum += times[i + k];
                if (sum > most) { most = sum; heavy = i + 5; }
            }
            var scale = ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).renderScale;
            Debug.Log($"FPS|{kind}|{place}|{spot}|{(Atmosphere.LowQuality ? "простая" : "полная")}|{times.Count / times.Sum():0.0}|{sorted[(int)(sorted.Length * 0.95f)] * 1000:0}|{sorted[sorted.Length - 1] * 1000:0}" +
                $"|{most / 10 * 1000:0}|({where[heavy].x:0.0} {where[heavy].z:0.0}) {where[heavy].w:0}°|{scale:0.00}|{Screen.width}x{Screen.height}|кадр {worst}/{times.Count}");
        }

        // Профиль и время на то, чтобы разрешение успело подстроиться.
        IEnumerator Profile(bool low)
        {
            Atmosphere.LowQuality = low;
            for (var t = 0f; t < (low || Atmosphere.Baseline ? 1.5f : 7f); t += 0.5f) { yield return Wait(0.5f); Sustain(); CloseDialogs(); }
        }

        IEnumerator Sweep(string place, string spot, Vector3 pos, float seconds = 8f)
        {
            Sustain();
            P.SpawnAt(pos, Quaternion.identity, false);
            foreach (var low in new[] { true, false })
            {
                yield return Profile(low);
                Clear();
                for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
                {
                    P.View.Yaw = t / seconds * 360f;
                    yield return null;
                    Frame();
                    if (keepAlive) Sustain();
                }
                Report("точка", place, spot);
                P.View.Yaw = 0;
                yield return Wait(0.6f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"{place}_{spot}_{(low ? "low" : "full")}.png"));
                yield return Wait(0.4f);
            }
        }

        IEnumerator Walkthrough(string place, params Vector2[] path)
        {
            foreach (var low in new[] { true, false })
            {
                Sustain();
                P.SpawnAt(new Vector3(path[0].x, 0.05f, path[0].y), Quaternion.identity, false);
                yield return Profile(low);
                Clear();
                foreach (var point in path.Skip(1))
                {
                    var until = Time.realtimeSinceStartup + 25f;
                    while (new Vector2(At.x - point.x, At.z - point.y).magnitude > 0.4f && Time.realtimeSinceStartup < until)
                    {
                        Sustain();
                        CloseDialogs();
                        P.WalkTo = new Vector3(point.x, 0, point.y);
                        yield return null;
                        Frame();
                    }
                    if (new Vector2(At.x - point.x, At.z - point.y).magnitude > 0.4f) Debug.Log($"FPS|маршрут не пройден|{place}|{point}|герой {At}");
                }
                P.WalkTo = null;
                Report("маршрут", place, "пешком");
            }
        }

        IEnumerator Phase(string place, string name, float seconds)
        {
            Clear();
            for (var t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                Sustain();
                CloseDialogs();
                var foe = FindObjectsByType<Enemy>(FindObjectsSortMode.None).FirstOrDefault(e => !e.IsDead);
                if (foe) { var to = foe.transform.position - At; to.y = 0; if (to.sqrMagnitude > 0.1f) P.View.Yaw = Quaternion.LookRotation(to).eulerAngles.y; }
                if (name == "выстрелы" && foe) P.Fire(foe.Centre);
                yield return null;
                Frame();
            }
            Report("бой", place, name);
        }

        IEnumerator Combat(string place, string checkpoint, Vector3 pos)
        {
            foreach (var low in new[] { true, false })
            {
                TimeController.Clear();
                yield return Go(checkpoint, true);
                P.SpawnAt(pos, Quaternion.identity, false);
                yield return Profile(low);
                yield return Phase(place, "враг", 6f);
                yield return Phase(place, "выстрелы", 5f);
                TimeController.Stop(30);
                yield return Phase(place, "стоп", 4f);
                TimeController.Clear();
                TimeController.Slow(30);
                yield return Phase(place, "замедление", 4f);
                TimeController.Clear();
            }
        }

        // Сколько ламп достаёт до того, что видно на экране.
        void Overlap(string place, string spot)
        {
            var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional && l.intensity > 0).ToArray();
            var lens = P.View.Lens;
            var sums = new Dictionary<string, float>();
            var points = 0;
            var peak = 0;
            for (var i = 0; i < 32; i++)
            for (var j = 0; j < 18; j++)
            {
                if (!Physics.Raycast(lens.ViewportPointToRay(new Vector3((i + 0.5f) / 32, (j + 0.5f) / 18)), out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) continue;
                points++;
                var here = 0;
                foreach (var l in lamps)
                {
                    if (Vector3.Distance(l.transform.position, hit.point) > l.range) continue;
                    here++;
                    var kind = l.transform.parent && l.transform.parent.name.StartsWith("Fill light") ? "заливка" : l.name == "Glow light" ? "от вещей" : "лампы";
                    sums.TryGetValue(kind, out var n);
                    sums[kind] = n + 1;
                }
                peak = Mathf.Max(peak, here);
            }
            Debug.Log($"FPS|перекрытие|{place}|{spot}|ламп в сцене {lamps.Length}|на точку экрана в среднем {sums.Values.Sum() / Mathf.Max(1, points):0.0}, максимум {peak}|{string.Join(", ", sums.Select(s => $"{s.Key} {s.Value / points:0.0}"))}");
            foreach (var big in lamps.OrderByDescending(l => l.range).Take(40))
                Debug.Log($"FPS|лампа|{place}|{(big.transform.parent ? big.transform.parent.name : "")}/{big.name}|{big.transform.position:F1}|r {big.range:0.0}|i {big.intensity:0.00}|{ColorUtility.ToHtmlStringRGB(big.color)}");
        }

        // Что дороже всего: отключаем по одному в простой графике (и заодно в полной).
        IEnumerator Split(string place, string spot, Vector3 pos, float yaw)
        {
            P.SpawnAt(pos, Quaternion.Euler(0, yaw, 0), false);
            Atmosphere.Baseline = true;
            var atmosphere = FindAnyObjectByType<Atmosphere>();
            var pipe = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var renderers = Resources.FindObjectsOfTypeAll<UniversalRendererData>();
            foreach (var low in new[] { true, false })
            {
                yield return Profile(low);
                if (low) Overlap(place, spot);
                var data = P.View.Lens.GetUniversalAdditionalCameraData();
                IEnumerator Measure(string what, System.Action off, System.Action back)
                {
                    off?.Invoke();
                    yield return Wait(0.8f);
                    Clear();
                    for (var t = 0f; t < 3f || times.Count < 15; t += Time.unscaledDeltaTime) { yield return null; Frame(); }
                    Report("разбор", place, what);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(shots, $"{place}_{spot}_{(low ? "low" : "full")}_{what}.png"));
                    yield return Wait(0.4f);
                    back?.Invoke();
                }
                var lamps = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.type != LightType.Directional).ToArray();
                IEnumerator Lamps(string what, System.Func<Light, bool> pick)
                {
                    var chosen = lamps.Where(pick).ToArray();
                    yield return Measure(what, () => { foreach (var l in chosen) l.enabled = false; }, () => { foreach (var l in chosen) l.enabled = true; });
                }
                bool Fill(Light l) => l.transform.parent && l.transform.parent.name.StartsWith("Fill light");
                yield return Measure("как есть", null, null);
                yield return Lamps("без ламп", l => true);
                yield return Lamps("без заливок", Fill);
                yield return Lamps("без огней вещей", l => l.name == "Glow light");
                var particles = FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None).Where(r => r.enabled).ToArray();
                yield return Measure("без частиц", () => { foreach (var r in particles) r.enabled = false; }, () => { foreach (var r in particles) r.enabled = true; });
                var clear = FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && r.sharedMaterial && r.sharedMaterial.renderQueue >= 2900 && !(r is ParticleSystemRenderer)).ToArray();
                yield return Measure($"без прозрачного ({clear.Length})", () => { foreach (var r in clear) r.enabled = false; }, () => { foreach (var r in clear) r.enabled = true; });
                var primed = renderers.Select(r => r.depthPrimingMode).ToArray();
                yield return Measure("с предпроходом глубины", () => { foreach (var r in renderers) r.depthPrimingMode = DepthPrimingMode.Forced; }, () => { for (var i = 0; i < renderers.Length; i++) renderers[i].depthPrimingMode = primed[i]; });
                var scale = pipe.renderScale;
                yield return Measure("точки почти даром", () => { atmosphere.enabled = false; pipe.renderScale = 0.2f; }, () => { pipe.renderScale = scale; atmosphere.enabled = true; });
                yield return Measure("только скрипты", () => { atmosphere.enabled = false; P.View.Lens.cullingMask = 0; }, () => { P.View.Lens.cullingMask = ~0; atmosphere.enabled = true; });
            }
            Atmosphere.Baseline = before;
        }

        var wantPoints = parts.Contains("points");
        var wantRoute = parts.Contains("route");
        var wantSplit = parts.Contains("split");
        if (Wanted("office"))
        {
            yield return Go("prologue");
            if (wantPoints) { yield return Sweep("кабинет", "вход", new Vector3(-2.2f, 0.05f, 1.2f)); yield return Sweep("кабинет", "дверь", new Vector3(1.8f, 0.05f, 5.6f)); }
            if (wantRoute) yield return Walkthrough("кабинет", new Vector2(-2.2f, 1.2f), new Vector2(-2.2f, 6.2f), new Vector2(3.5f, 6.2f), new Vector2(-2.2f, 6.2f), new Vector2(-2.2f, 1.2f));
            if (wantSplit) yield return Split("кабинет", "вход", new Vector3(-2.2f, 0.05f, 1.2f), 0);
        }
        if (Wanted("asylum"))
        {
            yield return Go("apprentice");
            if (wantPoints) { yield return Sweep("лечебница", "вход", new Vector3(0, 0.05f, 2f)); yield return Sweep("лечебница", "палата", new Vector3(0, 0.05f, 24f)); yield return Sweep("лечебница", "камера", new Vector3(-0.4f, 0.05f, 33f)); }
            if (wantRoute) yield return Walkthrough("лечебница", new Vector2(0, 2), new Vector2(0, 11), new Vector2(0, 20), new Vector2(0, 25), new Vector2(0, 2));
            if (wantSplit) yield return Split("лечебница", "вход", new Vector3(0, 0.05f, 2f), 0);
            if (parts.Contains("combat")) yield return Combat("лечебница", "asylum", new Vector3(0, 0.05f, 22f));
        }
        if (Wanted("cathedral"))
        {
            yield return Go("cathedral");
            if (wantPoints) { yield return Sweep("собор", "вход", new Vector3(0, 0.05f, 3f)); yield return Sweep("собор", "середина", new Vector3(0, 0.05f, 18f)); }
            if (wantRoute) yield return Walkthrough("собор", new Vector2(0, 3), new Vector2(0, 14), new Vector2(3.2f, 15.5f), new Vector2(3.2f, 21), new Vector2(3.2f, 15.5f), new Vector2(0, 3));
            if (wantSplit) yield return Split("собор", "вход", new Vector3(0, 0.05f, 3f), 0);
            if (parts.Contains("combat")) yield return Combat("собор", "boss", new Vector3(0, 0.05f, 8f));
        }
        if (Wanted("london"))
        {
            yield return Go("street");
            if (wantPoints) { yield return Sweep("улица", "начало", new Vector3(0, 0.05f, 2f)); yield return Sweep("улица", "ворота", new Vector3(0, 0.05f, 22f)); }
            if (wantSplit) yield return Split("улица", "начало", new Vector3(0, 0.05f, 2f), 0);
        }
        if (Wanted("workshop"))
        {
            yield return Go("lift");
            if (wantPoints) { yield return Sweep("мастерская", "вход", new Vector3(0, 0.05f, 2f)); yield return Sweep("мастерская", "зал", new Vector3(0, 0.05f, 55.5f)); }
            if (wantSplit) yield return Split("мастерская", "вход", new Vector3(0, 0.05f, 2f), 0);
            if (parts.Contains("combat")) yield return Combat("мастерская", "workshop", new Vector3(0, 0.05f, 29.5f));
        }
        if (Wanted("archive"))
        {
            yield return Go("archive");
            if (wantPoints) { yield return Sweep("архив", "вход", new Vector3(0, 0.05f, 2f)); yield return Sweep("архив", "середина", new Vector3(0, 0.05f, 10f)); }
            if (wantSplit) yield return Split("архив", "вход", new Vector3(0, 0.05f, 2f), 0);
        }
        Atmosphere.LowQuality = kept;
        Atmosphere.Baseline = false;
        Debug.Log($"AUTOTEST DONE: {checks} проверок пройдено");
        deadline = 0;
        SaveSystem.Erase();
        Application.Quit(0);
    }
}
#endif
