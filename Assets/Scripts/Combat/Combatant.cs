// Combatant — shared identity + weapon state for player and bots alike.
// TryFire mirrors the Roblox CombatService gates exactly: fire rate, ammo,
// reload, and the Arc Blaster's lazily-cooled heat.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Combatant : MonoBehaviour
{
    public static readonly List<Combatant> All = new List<Combatant>();
    private static int nextId = 1;

    public int Id { get; private set; }
    public string DisplayName = "?";
    public bool IsPlayer = false;

    public string ClassId = GameConfig.DefaultClass;
    public string PendingClassId = null;   // applied on next spawn
    public int Stacks = 0;
    public int Streak = 0;
    public int BestStreak = 0;             // highest streak reached this round (for the scoreboard)

    public WeaponDef Weapon { get; private set; }
    public int Ammo { get; private set; }
    public Health Health { get; private set; }

    private float lastFire = -999f;
    private float reloadingUntil;
    private int reloadToken;
    private float heat;
    private float heatAt;
    private float overheatedUntil;

    void Awake()
    {
        Id = nextId++;
        Health = GetComponent<Health>();
        Equip(GameConfig.DefaultWeapon);
    }

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public ClassDef ClassDef { get { return ClassConfig.Get(ClassId); } }

    public float DamageMult
    {
        get { ClassDef c = ClassDef; return c.baseDamageMult + c.perKillDamageMultAdd * Stacks; }
    }

    // Multiplier on reload TIME (lower = faster), floored per class
    public float ReloadMult
    {
        get { ClassDef c = ClassDef; return Mathf.Max(c.reloadMultFloor, 1f + c.perKillReloadMultAdd * Stacks); }
    }

    public float MoveSpeed
    {
        get { ClassDef c = ClassDef; return c.baseWalkSpeed + c.perKillWalkSpeedAdd * Stacks; }
    }

    public bool IsReloading { get { return Time.time < reloadingUntil; } }
    public bool IsOverheated { get { return Time.time < overheatedUntil; } }

    public float CurrentHeat
    {
        get { CoolHeat(); return heat; }
    }

    // Lazily cool the energy weapon based on elapsed time (no per-frame cost)
    private void CoolHeat()
    {
        if (Weapon == null || !Weapon.overheat) return;
        float now = Time.time;
        heat = Mathf.Max(0f, heat - Weapon.coolPerSecond * (now - heatAt));
        heatAt = now;
    }

    public void Equip(string weaponId)
    {
        WeaponDef def = WeaponConfig.Get(weaponId);
        if (def == null) return;
        Weapon = def;
        Ammo = def.magSize;
        reloadingUntil = 0f;
        reloadToken++;
        heat = 0f;
        heatAt = Time.time;
        overheatedUntil = 0f;
    }

    public void TryReload()
    {
        if (Weapon == null || Weapon.overheat) return;
        if (IsReloading || Ammo >= Weapon.magSize || Health.IsDead) return;

        // Speed Demon's buff lives here: reload time scales by the class multiplier
        float duration = Weapon.reloadTime * ReloadMult;
        reloadingUntil = Time.time + duration;
        reloadToken++;
        StartCoroutine(ReloadRoutine(reloadToken, duration, Weapon));
    }

    private IEnumerator ReloadRoutine(int token, float duration, WeaponDef def)
    {
        yield return new WaitForSeconds(duration);
        if (token == reloadToken && Weapon == def && !Health.IsDead)
        {
            Ammo = def.magSize;
            reloadingUntil = 0f;
        }
    }

    // All the gates, then hand resolution to the CombatDirector
    public bool TryFire(Vector3 origin, Vector3 dir)
    {
        if (Weapon == null || Health.IsDead) return false;
        float now = Time.time;
        if (now - lastFire < Weapon.fireInterval) return false;
        if (IsReloading) return false;

        if (Weapon.overheat)
        {
            CoolHeat();
            if (now < overheatedUntil) return false;
            heat += Weapon.heatPerShot;
            if (heat >= 1f)
            {
                heat = 1f;
                overheatedUntil = now + Weapon.lockoutTime;
            }
        }
        else
        {
            if (Ammo <= 0)
            {
                TryReload(); // auto-reload on dry fire
                return false;
            }
            Ammo--;
        }
        lastFire = now;
        CombatDirector.FireHitscan(this, origin, dir, Weapon);
        return true;
    }

    public void ResetLifeState()
    {
        Streak = 0;
        Stacks = 0;
    }

    // Fresh life: pending class swap applies, base stats set, mag refilled
    public void ApplySpawnStats()
    {
        if (!string.IsNullOrEmpty(PendingClassId))
        {
            ClassId = PendingClassId;
            PendingClassId = null;
        }
        Health.SetMax(ClassDef.baseHealth, true);
        Equip(Weapon != null ? Weapon.id : GameConfig.DefaultWeapon);
    }
}
