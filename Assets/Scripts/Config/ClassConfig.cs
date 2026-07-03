// ClassConfig — add a class by adding an entry. All buffs stack per kill
// within a life (hard-capped at maxStacks) and reset to 0 on death.
using System.Collections.Generic;
using UnityEngine;

public class ClassDef
{
    public string id;
    public string displayName;
    public float baseHealth;
    public float baseWalkSpeed;          // m/s
    public float baseDamageMult;
    public int maxStacks = 10;           // hard cap: beyond this, kills add nothing
    public float perKillMaxHealth;       // Tank
    public float healOnKill;             // Tank
    public float perKillDamageMultAdd;   // Glass Cannon
    public float perKillWalkSpeedAdd;    // Speed Demon
    public float perKillReloadMultAdd;   // Speed Demon (negative = faster)
    public float reloadMultFloor = 0.3f; // reload time never drops below this fraction
}

public static class ClassConfig
{
    public static readonly string[] Ids = new string[] { "Tank", "GlassCannon", "SpeedDemon" };

    public static readonly Dictionary<string, ClassDef> Classes = new Dictionary<string, ClassDef>
    {
        { "Tank", new ClassDef {
            id = "Tank", displayName = "Tank",
            baseHealth = 150f, baseWalkSpeed = 4.5f, baseDamageMult = 0.85f,
            perKillMaxHealth = 10f, healOnKill = 25f } },
        { "GlassCannon", new ClassDef {
            id = "GlassCannon", displayName = "Glass Cannon",
            baseHealth = 80f, baseWalkSpeed = 5.2f, baseDamageMult = 1.0f,
            perKillDamageMultAdd = 0.08f } },
        { "SpeedDemon", new ClassDef {
            id = "SpeedDemon", displayName = "Speed Demon",
            baseHealth = 100f, baseWalkSpeed = 6.0f, baseDamageMult = 0.95f,
            perKillWalkSpeedAdd = 0.35f, perKillReloadMultAdd = -0.06f, reloadMultFloor = 0.4f } },
    };

    public static ClassDef Get(string id)
    {
        ClassDef d;
        return Classes.TryGetValue(id, out d) ? d : Classes[GameConfig.DefaultClass];
    }

    // Compact description of a class's buffs at a given stack count, listing only
    // the stats that class actually changes. Drives the HUD buff indicator, so a
    // new class's buffs show up automatically.
    public static string BuffSummary(ClassDef d, int stacks)
    {
        int n = Mathf.Clamp(stacks, 0, d.maxStacks);
        List<string> parts = new List<string>();

        if (d.perKillDamageMultAdd != 0f)
            parts.Add("DMG " + (d.baseDamageMult + d.perKillDamageMultAdd * n).ToString("0.0") + "x");
        if (d.perKillWalkSpeedAdd != 0f)
            parts.Add("MS " + ((d.baseWalkSpeed + d.perKillWalkSpeedAdd * n) / d.baseWalkSpeed).ToString("0.0") + "x");
        if (d.perKillMaxHealth != 0f)
            parts.Add("HP " + Mathf.RoundToInt(d.baseHealth + d.perKillMaxHealth * n));
        if (d.perKillReloadMultAdd != 0f)
            parts.Add("RLD " + Mathf.Max(d.reloadMultFloor, 1f + d.perKillReloadMultAdd * n).ToString("0.0") + "x");

        return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : "no scaling buffs";
    }
}
