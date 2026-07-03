// WeaponConfig — the weapon REGISTRY. Adding a weapon = adding an entry.
// slot = the number key that equips it. If overheat is true the weapon uses
// heat instead of a magazine (the Arc Blaster).
using System.Collections.Generic;
using UnityEngine;

public class WeaponDef
{
    public string id;
    public string displayName;
    public int slot;
    public float damage;
    public float headshotMult;
    public float fireInterval;   // seconds between shots
    public int magSize;
    public float reloadTime;
    public float maxRange;       // meters
    public float falloffStart;
    public float minDamagePct;
    public float spreadDeg;
    public bool overheat;
    public float heatPerShot;
    public float coolPerSecond;
    public float lockoutTime;
    public Color tracerColor = new Color(1f, 0.78f, 0.47f);
}

public static class WeaponConfig
{
    public static readonly Dictionary<string, WeaponDef> Weapons = new Dictionary<string, WeaponDef>
    {
        { "Sniper", new WeaponDef {
            id = "Sniper", displayName = "Sniper", slot = 1,
            damage = 90f, headshotMult = 2.0f, fireInterval = 1.1f,
            magSize = 4, reloadTime = 2.5f,
            maxRange = 130f, falloffStart = 85f, minDamagePct = 0.7f, spreadDeg = 0f,
            tracerColor = new Color(1f, 0.9f, 0.6f) } },
        { "MachineGun", new WeaponDef {
            id = "MachineGun", displayName = "Machine Gun", slot = 2,
            damage = 12f, headshotMult = 1.4f, fireInterval = 0.1f,
            magSize = 50, reloadTime = 2.8f,
            maxRange = 50f, falloffStart = 20f, minDamagePct = 0.4f, spreadDeg = 2.5f } },
        { "Deagle", new WeaponDef {
            id = "Deagle", displayName = "Deagle", slot = 3,
            damage = 34f, headshotMult = 2.0f, fireInterval = 0.3f,
            magSize = 8, reloadTime = 1.6f,
            maxRange = 40f, falloffStart = 20f, minDamagePct = 0.5f, spreadDeg = 0.6f } },
        { "Energy", new WeaponDef {
            id = "Energy", displayName = "Arc Blaster", slot = 4,
            damage = 20f, headshotMult = 1.5f, fireInterval = 0.17f,
            maxRange = 55f, falloffStart = 27f, minDamagePct = 0.5f, spreadDeg = 1.2f,
            overheat = true, heatPerShot = 0.09f, coolPerSecond = 0.35f, lockoutTime = 1.8f,
            tracerColor = new Color(0.35f, 0.85f, 1f) } },
        { "DMR", new WeaponDef {
            id = "DMR", displayName = "DMR", slot = 5,
            damage = 40f, headshotMult = 1.75f, fireInterval = 0.36f,
            magSize = 12, reloadTime = 2.0f,
            maxRange = 100f, falloffStart = 60f, minDamagePct = 0.6f, spreadDeg = 0.3f } },
    };

    public static WeaponDef Get(string id)
    {
        WeaponDef w;
        return Weapons.TryGetValue(id, out w) ? w : null;
    }

    public static WeaponDef BySlot(int slot)
    {
        foreach (WeaponDef w in Weapons.Values)
            if (w.slot == slot) return w;
        return null;
    }

    public static WeaponDef RandomWeapon()
    {
        int i = Random.Range(0, Weapons.Count);
        foreach (WeaponDef w in Weapons.Values)
            if (i-- == 0) return w;
        return Get(GameConfig.DefaultWeapon);
    }
}
