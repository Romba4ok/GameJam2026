using UnityEngine;

// Барабан, резерв, перезарядка и темп стрельбы. Полёт пули считает Ballistics.
public class Revolver
{
    public int Ammo { get; private set; }
    public int Reserve { get; private set; }
    public bool Reloading => reload > 0;
    public float ReloadShare => Reloading ? 1f - reload / C.reloadTime : 0f;
    float cooldown, reload;
    static GameplayConfig C => GameplayConfig.Current;

    public Revolver() => Reset();

    public void Reset()
    {
        Ammo = C.magazine;
        Reserve = C.reserve;
        cooldown = reload = 0;
    }

    public bool TryShoot()
    {
        if (cooldown > 0 || Reloading || Ammo <= 0) return false;
        Ammo--;
        cooldown = C.fireInterval;
        return true;
    }

    public bool StartReload()
    {
        if (Reloading || Ammo >= C.magazine || Reserve <= 0) return false;
        reload = C.reloadTime;
        return true;
    }

    public void CancelReload() => reload = 0;

    // Якорь не склад: только добирает на один полный барабан, чтобы не остаться совсем ни с чем.
    public void Resupply() => Reserve = Mathf.Max(Reserve, C.magazine - Ammo);

    // Найденные патроны. Возвращает, сколько поместилось.
    public int Take(int rounds)
    {
        var added = Mathf.Clamp(rounds, 0, C.reserveMax - Reserve);
        Reserve += added;
        return added;
    }

    public void Tick(float dt)
    {
        cooldown = Mathf.Max(0, cooldown - dt);
        if (!Reloading) return;
        reload -= dt;
        if (reload > 0) return;
        reload = 0;
        var loaded = Mathf.Min(C.magazine - Ammo, Reserve);
        Ammo += loaded;
        Reserve -= loaded;
    }
}
