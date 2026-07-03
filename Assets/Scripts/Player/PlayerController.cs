// PlayerController — first-person movement + mouse look. Move speed reads
// live from the Combatant so Speed Demon stacks apply instantly.
using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public static PlayerController Instance { get; private set; }

    public Camera Cam { get; private set; }

    private CharacterController cc;
    private Combatant combatant;
    private float pitch;
    private float yVel;

    void Awake()
    {
        Instance = this;
        cc = GetComponent<CharacterController>();
        combatant = GetComponent<Combatant>();
        Cam = GetComponentInChildren<Camera>(true);
    }

    void Update()
    {
        RoundManager rm = RoundManager.Instance;
        if (rm == null) return;

        bool alive = !combatant.Health.IsDead;
        bool activeRound = rm.State == RoundState.Active;
        bool locked = activeRound && alive && !ClassSelectUI.PanelOpen;

        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;

        if (rm.State == RoundState.Replay || !alive || !cc.enabled) return;

        if (locked)
        {
            float mx = Input.GetAxis("Mouse X") * 2.2f;
            float my = Input.GetAxis("Mouse Y") * 2.2f;
            transform.Rotate(0f, mx, 0f);
            pitch = Mathf.Clamp(pitch - my, -85f, 85f);
            Cam.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        Vector3 move = transform.right * Input.GetAxisRaw("Horizontal")
                     + transform.forward * Input.GetAxisRaw("Vertical");
        move = Vector3.ClampMagnitude(move, 1f) * combatant.MoveSpeed;

        if (cc.isGrounded)
        {
            yVel = -1f;
            if (locked && Input.GetKeyDown(KeyCode.Space)) yVel = 5f;
        }
        else
        {
            yVel -= 15f * Time.deltaTime;
        }
        move.y = yVel;
        cc.Move(move * Time.deltaTime);
    }
}
