// Анимации Пожирателя времени на костях скелета TE_Rig: Idle (дыхание, воронка крутится, моргание), Walk (тяжёлый шаг
// с коленями и стопами), Attack (замах, пасть смыкается, удар лапами).
// Это не код игры: файл лежит вне Game/. Запуск: скопировать в Game/Assets/<временная папка>/Editor/ и выполнить
//   Unity -batchmode -quit -projectPath Game -executeMethod TimeEaterAnimations.Run
// Кости делает te_rig в tools/blender/characters.py; после их изменения клипы надо пересоздать.
// Результат: Art/Characters/Enemies/Animations/TimeEater_{Idle,Walk,Attack}.anim и TimeEater.controller
// (параметры Speed: больше 0.1 — ходьба; Attack: триггер удара).
//
// Позы задаются поворотами в осях монстра (X вправо, Y вверх, Z вперёд, градусы) — для любой кости одинаково:
// у висящей вниз ноги или руки +X уводит её назад, −X вперёд; у стоящей кости (позвоночник) +X наклоняет вперёд.
// Поворот кости добавляется к повороту родителя, как в обычной цепочке костей.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class TimeEaterAnimations
{
    const string Model = "Assets/Art/Characters/Enemies/TimeEater.fbx";
    const string Dir = "Assets/Art/Characters/Enemies/Animations";
    const int Fps = 30;
    const int KeyFps = 15;  // ключей в секунду: между ними плавная кривая, файлы клипов вдвое меньше
    public static readonly string[] Bones =
    {
        "Hips", "Spine", "Chest", "Head", "Mouth", "Swirl", "Eyelid_0", "Eyelid_1", "Eyelid_2", "Eyelid_3",
        "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R",
        "UpperArm_L", "Forearm_L", "Hand_L", "UpperArm_R", "Forearm_R", "Hand_R",
    };

    public class Rest { public string path; public Vector3 pos, scale; public Quaternion rot, world, parentWorld; }

    class Pose
    {
        public readonly Dictionary<string, Vector3> rot = new Dictionary<string, Vector3>(), move = new Dictionary<string, Vector3>(),
            scale = new Dictionary<string, Vector3>();
        public void R(string bone, float x, float y = 0, float z = 0) => rot[bone] = (rot.TryGetValue(bone, out var v) ? v : Vector3.zero) + new Vector3(x, y, z);
        public void M(string bone, float x, float y, float z) => move[bone] = new Vector3(x, y, z);
        public void S(string bone, Vector3 s) => scale[bone] = s;
    }

    public static Dictionary<string, Rest> RestPose(GameObject model)
    {
        var rest = new Dictionary<string, Rest>();
        foreach (var t in model.GetComponentsInChildren<Transform>(true))
            if (Array.IndexOf(Bones, t.name) >= 0 && !t.GetComponent<Renderer>())
                rest[t.name] = new Rest
                {
                    path = AnimationUtility.CalculateTransformPath(t, model.transform),
                    pos = t.localPosition, scale = t.localScale, rot = t.localRotation,
                    world = t.rotation, parentWorld = t.parent.rotation,
                };
        foreach (var b in Bones)
            if (!rest.ContainsKey(b)) throw new Exception("В TimeEater.fbx нет кости " + b);
        return rest;
    }

    static float Pos(float x) => Mathf.Max(0, x);
    static float Stomp(float p) => Mathf.Pow(Mathf.Abs(Mathf.Cos(p)), 8);  // 1 в момент шага, иначе почти 0
    static float Wrap(float a) => Mathf.Repeat(a + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;
    static float Bump(float p, float at, float width) => Mathf.Exp(-Wrap(p - at) * Wrap(p - at) / width);

    // Плавный переход по опорным точкам (время, значение): между точками сглаженная ступенька.
    static float Seq(float t, params float[] tv)
    {
        if (t <= tv[0]) return tv[1];
        for (var k = 2; k < tv.Length; k += 2)
            if (t <= tv[k])
            {
                var u = Mathf.SmoothStep(0, 1, (t - tv[k - 2]) / (tv[k] - tv[k - 2]));
                return Mathf.Lerp(tv[k - 1], tv[k + 1], u);
            }
        return tv[tv.Length - 1];
    }

    static float Side(string bone) => bone.EndsWith("_L") || bone == "L" ? -1 : 1;  // сторона по X: левая −1, правая +1

    // Нога: бедро, голень, стопа. own — свой угол бедра, knee — сгиб колена, toe — носок вниз(+)/вверх(−); стопа держится ровно.
    static void Leg(Pose q, string side, float hipPitch, float own, float knee, float toe, float outward)
    {
        var thigh = -hipPitch + own;
        q.R("Thigh_" + side, thigh, 0, Side(side) * outward);
        q.R("Shin_" + side, knee);
        q.R("Foot_" + side, -(hipPitch + thigh + knee) + toe);
    }

    static AnimationClip Make(string name, float length, bool loop, Dictionary<string, Rest> rest, Func<float, Pose> pose)
    {
        var clip = new AnimationClip { name = name, frameRate = Fps };
        var frames = Mathf.RoundToInt(length * KeyFps);
        var curves = new Dictionary<string, AnimationCurve[]>();
        foreach (var b in Bones)
        {
            curves[b] = new AnimationCurve[10];
            for (var i = 0; i < 10; i++) curves[b][i] = new AnimationCurve();
        }
        var last = new Dictionary<string, Quaternion>();
        for (var f = 0; f <= frames; f++)
        {
            var t = f / (float)KeyFps;
            var q = pose(loop && f == frames ? 0 : t);  // у цикла последний кадр равен первому
            foreach (var b in Bones)
            {
                var r = rest[b];
                var delta = q.rot.TryGetValue(b, out var e) ? Quaternion.Euler(e) : Quaternion.identity;
                var local = Quaternion.Inverse(r.parentWorld) * delta * r.world;
                if (last.TryGetValue(b, out var prev) && Quaternion.Dot(prev, local) < 0) local = new Quaternion(-local.x, -local.y, -local.z, -local.w);
                last[b] = local;
                var pos = r.pos + (q.move.TryGetValue(b, out var m) ? Quaternion.Inverse(r.parentWorld) * m : Vector3.zero);
                var sc = Vector3.Scale(r.scale, q.scale.TryGetValue(b, out var s) ? s : Vector3.one);
                var c = curves[b];
                c[0].AddKey(t, pos.x); c[1].AddKey(t, pos.y); c[2].AddKey(t, pos.z);
                c[3].AddKey(t, local.x); c[4].AddKey(t, local.y); c[5].AddKey(t, local.z); c[6].AddKey(t, local.w);
                c[7].AddKey(t, sc.x); c[8].AddKey(t, sc.y); c[9].AddKey(t, sc.z);
            }
        }
        string[] props = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z", "m_LocalRotation.x", "m_LocalRotation.y",
            "m_LocalRotation.z", "m_LocalRotation.w", "m_LocalScale.x", "m_LocalScale.y", "m_LocalScale.z" };
        foreach (var b in Bones)
            for (var i = 0; i < 10; i++)
            {
                var curve = curves[b][i];
                var flat = true;
                for (var k = 1; k < curve.length && flat; k++) flat = Mathf.Abs(curve[k].value - curve[0].value) < 1e-5f;
                if (flat) curve = new AnimationCurve(new Keyframe(0, curve[0].value), new Keyframe(length, curve[0].value));  // не двигается: два ключа
                for (var k = 0; k < curve.length; k++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, k, AnimationUtility.TangentMode.Auto);
                    AnimationUtility.SetKeyRightTangentMode(curve, k, AnimationUtility.TangentMode.Auto);
                }
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(rest[b].path, typeof(Transform), props[i]), curve);
            }
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        return Save(clip);
    }

    static Vector3 MouthScale(float k) => new Vector3(k, 1, k);  // кость пасти смотрит вперёд: сжимаем поперёк

    public static void Run()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        var rest = RestPose(model);
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Art/Characters/Enemies", "Animations");
        var lids = new[] { "Eyelid_0", "Eyelid_1", "Eyelid_2", "Eyelid_3" };
        const float LidClosed = 105f;

        // Idle, 2 с: дыхание позвоночником, руки чуть качаются, пасть сжимается на выдохе, воронка — треть оборота, моргание.
        var idle = Make("TimeEater_Idle", 2f, true, rest, t =>
        {
            var p = 2 * Mathf.PI * t / 2f;
            var q = new Pose();
            q.R("Spine", 1.2f * Mathf.Sin(p));
            q.R("Chest", -0.8f * Mathf.Sin(p - 0.5f), 0, 0.8f * Mathf.Sin(p - 1f));
            q.R("Head", 0.6f * Mathf.Sin(p - 1.2f), 0, -1f * Mathf.Sin(p - 1.4f));
            foreach (var s in new[] { "L", "R" })
            {
                var o = Side(s);
                q.R("UpperArm_" + s, 2.5f * Mathf.Sin(p - 0.8f), 0, o * (3 + 1.5f * Mathf.Sin(p)));
                q.R("Forearm_" + s, -6 - 2 * Mathf.Sin(p - 1.2f));
                q.R("Hand_" + s, -4 + 3 * Mathf.Sin(p - 1.6f));
            }
            q.S("Mouth", MouthScale(1 - 0.06f * (0.5f - 0.5f * Mathf.Cos(p))));
            q.R("Swirl", 0, 0, -120 * t / 2f);
            var blink = t > 1.3f && t < 1.56f ? Mathf.Pow(Mathf.Sin(Mathf.PI * (t - 1.3f) / 0.26f), 0.6f) : 0;
            foreach (var l in lids) q.R(l, LidClosed * blink);
            return q;
        });

        // Walk, 1.1 с. Фаза p: при p = 0 левая нога впереди и ступает на пятку, правая сзади отталкивается носком.
        // Опорная нога распрямлена, таз опускается ровно настолько, чтобы ступня стояла на полу. Переносимая нога сгибает
        // колено и поднимает стопу. Таз переваливается на опорную ногу, грудь и плечи поворачиваются навстречу тазу,
        // голова гасит качку. Руки качаются навстречу ногам с запаздыванием, предплечья и кисти догоняют.
        const float Stride = 22f, HipLean = 4f;
        var walk = Make("TimeEater_Walk", 1.1f, true, rest, t =>
        {
            var p = 2 * Mathf.PI * t / 1.1f;
            var q = new Pose();
            var drop = -0.62f * (1 - Mathf.Cos(Stride * Mathf.Cos(p) * Mathf.Deg2Rad));
            q.M("Hips", -0.035f * Mathf.Sin(p), drop - 0.012f * Stomp(p), 0);
            q.R("Hips", HipLean, 5 * Mathf.Cos(p), 4 * Mathf.Sin(p));
            q.R("Spine", 2 + 2.5f * Stomp(p - 0.3f), -3 * Mathf.Cos(p - 0.2f), -2.5f * Mathf.Sin(p - 0.4f));
            q.R("Chest", 1.5f + 2f * Stomp(p - 0.5f), -4 * Mathf.Cos(p - 0.3f), -1.5f * Mathf.Sin(p - 0.7f));
            q.R("Head", -2.5f * Stomp(p - 0.7f), 2 * Mathf.Cos(p - 0.4f), -1.5f * Mathf.Sin(p - 1f));
            foreach (var (s, ph) in new[] { ("L", p), ("R", p + Mathf.PI) })
            {
                var swing = Pos(-Mathf.Sin(ph));  // 0…1 пока нога в воздухе
                var own = -Stride * Mathf.Cos(ph) - 8 * swing;
                var knee = 55 * Mathf.Pow(Pos(-Mathf.Sin(ph + 0.35f)), 1.3f) + 6 * Stomp(ph);
                var toe = 20 * Bump(ph, 2.75f, 0.12f) - 12 * Bump(ph, 0.05f, 0.08f);
                Leg(q, s, HipLean, own, knee, toe, 3 * swing);
                var o = Side(s);
                q.R("UpperArm_" + s, 20 * Mathf.Cos(ph - 0.5f), 0, o * (7 + 2 * Mathf.Sin(2 * p)));
                q.R("Forearm_" + s, -8 - 16 * Pos(-Mathf.Cos(ph - 0.9f)));
                q.R("Hand_" + s, -5 - 8 * Mathf.Sin(ph - 1.3f));
            }
            q.S("Mouth", MouthScale(1 - 0.05f * Stomp(p - 0.4f)));
            q.R("Swirl", 0, 0, -120 * t / 1.1f);
            return q;
        });

        // Attack, 1.2 с: присел и откинулся с замахом рук назад и в стороны, рывок вперёд — удар обеими лапами,
        // пасть резко смыкается (сжимается), глаза щурятся; возврат в покой. Воронка крутится быстро.
        var attack = Make("TimeEater_Attack", 1.2f, false, rest, t =>
        {
            var q = new Pose();
            var hip = Seq(t, 0, 0, 0.35f, -8, 0.58f, 14, 0.8f, 10, 1.2f, 0);
            q.M("Hips", 0, Seq(t, 0, 0, 0.35f, -0.04f, 0.58f, -0.01f, 0.8f, -0.02f, 1.2f, 0),
                Seq(t, 0, 0, 0.35f, -0.03f, 0.58f, 0.07f, 0.8f, 0.05f, 1.2f, 0));
            q.R("Hips", hip);
            q.R("Spine", Seq(t, 0, 0, 0.35f, -6, 0.58f, 10, 0.8f, 6, 1.2f, 0));
            q.R("Chest", Seq(t, 0, 0, 0.35f, -6, 0.58f, 8, 0.8f, 4, 1.2f, 0));
            q.R("Head", Seq(t, 0, 0, 0.35f, 5, 0.58f, -8, 0.8f, -4, 1.2f, 0));
            foreach (var s in new[] { "L", "R" })
            {
                var o = Side(s);
                q.R("UpperArm_" + s, Seq(t, 0, 0, 0.35f, 45, 0.58f, -85, 0.8f, -60, 1.2f, 0), 0,
                    o * Seq(t, 0, 0, 0.35f, 35, 0.58f, -8, 0.8f, -4, 1.2f, 0));
                q.R("Forearm_" + s, Seq(t, 0, 0, 0.35f, -50, 0.58f, -5, 0.8f, -15, 1.2f, 0));
                q.R("Hand_" + s, Seq(t, 0, 0, 0.35f, -30, 0.58f, 25, 0.8f, 10, 1.2f, 0));
            }
            var crouch = Seq(t, 0, 0, 0.35f, 22, 0.58f, 8, 0.8f, 12, 1.2f, 0);
            Leg(q, "L", hip, Seq(t, 0, 0, 0.35f, -8, 0.58f, -14, 0.8f, -12, 1.2f, 0), crouch, 0, 0);
            Leg(q, "R", hip, Seq(t, 0, 0, 0.35f, 6, 0.58f, 12, 0.8f, 10, 1.2f, 0), crouch, 0, 0);
            q.S("Mouth", MouthScale(Seq(t, 0, 1, 0.4f, 1.02f, 0.58f, 0.55f, 0.8f, 0.6f, 1.2f, 1)));
            q.R("Swirl", 0, 0, -480 * t / 1.2f);
            foreach (var l in lids) q.R(l, Seq(t, 0, 0, 0.45f, 0, 0.58f, 72, 0.85f, 65, 1.2f, 0));  // прищур
            return q;
        });

        var path = Dir + "/TimeEater.controller";
        AssetDatabase.DeleteAsset(path);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;
        var sIdle = sm.AddState("Idle");
        sIdle.motion = idle;
        var sWalk = sm.AddState("Walk");
        sWalk.motion = walk;
        var sAttack = sm.AddState("Attack");
        sAttack.motion = attack;
        sm.defaultState = sIdle;
        var tr = sIdle.AddTransition(sWalk);
        tr.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        tr.hasExitTime = false; tr.duration = 0.15f;
        tr = sWalk.AddTransition(sIdle);
        tr.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        tr.hasExitTime = false; tr.duration = 0.2f;
        tr = sm.AddAnyStateTransition(sAttack);
        tr.AddCondition(AnimatorConditionMode.If, 0, "Attack");
        tr.hasExitTime = false; tr.duration = 0.08f; tr.canTransitionToSelf = false;
        tr = sAttack.AddTransition(sIdle);
        tr.hasExitTime = true; tr.exitTime = 0.95f; tr.duration = 0.15f;
        AssetDatabase.SaveAssets();
        Debug.Log("TimeEaterAnimations: clips 3, controller " + path);
    }

    static AnimationClip Save(AnimationClip clip)
    {
        var path = $"{Dir}/{clip.name}.anim";
        var old = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (old)
        {
            EditorUtility.CopySerialized(clip, old);
            return old;
        }
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }
}
