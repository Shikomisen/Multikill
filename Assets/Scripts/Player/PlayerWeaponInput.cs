// PlayerWeaponInput — keys 1-5 equip by slot, LMB fires (held = auto at the
// weapon's cadence, gated inside Combatant.TryFire), R reloads.
using UnityEngine;

public class PlayerWeaponInput : MonoBehaviour
{
    private Combatant combatant;
    private Camera cam;

    void Awake()
    {
        combatant = GetComponent<Combatant>();
        cam = GetComponentInChildren<Camera>(true);
    }

    void Update()
    {
        RoundManager rm = RoundManager.Instance;
        if (rm == null || rm.State != RoundState.Active) return;
        if (GameMenu.BlocksGameplay) return; // no shooting/weapon swaps while paused
        if (combatant.Health.IsDead) return;

        for (int slot = 1; slot <= 5; slot++)
        {
            if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0 + slot)))
            {
                WeaponDef w = WeaponConfig.BySlot(slot);
                if (w != null) combatant.RequestEquip(w.id);
            }
        }

        if (Input.GetKeyDown(KeyCode.R))
            combatant.RequestReload();

        if (Input.GetMouseButton(0) && Cursor.lockState == CursorLockMode.Locked)
            combatant.TryFire(cam.transform.position, cam.transform.forward);
    }
}
