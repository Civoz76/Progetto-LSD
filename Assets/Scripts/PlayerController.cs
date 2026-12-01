using UnityEngine;
using UnityEngine.InputSystem;

namespace ProjectLSD
{
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Input — edit bindings in the Input Actions asset")]
        public InputActionAsset inputActions;
        public SessionController session;
        public SensoryField senses;
        public Camera viewCamera;
        public Transform aimMarker;
        public Bolt[] bolts;
        public PlayerScentTrail scentTrail;
        [Header("Relative mouse aim")]
        [Min(.1f)] public float aimSensitivity = 1f;
        [Min(.5f)] public float aimReach = 2f;
        Vector2 aimOffset = Vector2.right;
        bool aiming, skipFirstDelta;
        public static bool UsingGamepad { get; private set; }
        bool wheelStickReady;
        InputAction aimStick;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetInputDevice() { UsingGamepad = false; }
        [Header("Sense selection")]
        [Min(.01f)] public float senseWheelHoldSeconds = .2f;
        public SenseWheel senseWheel;
        public bool SenseWheelOpen { get; private set; }
        bool switchPending;
        float switchPressedAt;
        float timeScaleBeforeWheel;
        [Header("Movement and collision")]
        public float speed = 3.2f;
        public float radius = .28f;
        public LayerMask walls = 256;
        [Header("Light")]
        public float batterySeconds = 22;
        public float rechargeSeconds = 32;
        [Range(0, 100), Tooltip("Minimum battery percentage required to interrupt recharging and turn the flashlight on.")]
        public float minimumRechargePercent = 20;
        [Min(0), Tooltip("Switching off within this many lit seconds counts as a flash.")]
        public float flashWindowSeconds = .5f;
        [Range(0, 1), Tooltip("Minimum total battery cost of a short flash, including its normal drain.")]
        public float flashMinimumCost = .2f;
        public float lightRange = 7;
        [Range(10, 80)] public float lightHalfAngle = 32;
        [Header("Throw")]
        public float throwSpeed = 12;
        [Min(.05f)] public float throwChargeSeconds = .5f;
        [Min(.1f)] public float shortThrowRange = 3f;
        [Min(.1f)] public float fullThrowRange = 12f;
        [SerializeField] RectTransform throwChargeTrack, throwChargeFill;
        [SerializeField, Min(0)] float throwChargeHeight = .65f;
        bool chargingThrow;
        float chargeStarted;
        public float throwCooldown = .7f;
        [Header("Bolt inventory")]
        [Min(0), Tooltip("Starting supply, capped by the number of authored Bolt pool objects.")]
        public int startingBolts = 3;
        [Min(.1f), Tooltip("Automatic collection distance for stationary bolts. Walls and holes block collection.")]
        public float boltPickupRadius = .65f;
        public int BoltsRemaining { get; private set; }
        public int Sense { get; private set; }
        public float Battery { get; private set; } = 1;
        public bool Recharging { get; private set; }
        public bool LightOn => lamp && !Recharging && (Sense == 0 || SessionController.LayeredSenses) && Battery > 0 && session.Playing;
        public Vector2 Aim { get; private set; } = Vector2.right;
        public Renderer vialMarker;
        [Header("Vial scent lifetime")]
        [Min(.1f)] public float vialScentSeconds = 15;
        float vialExpiresAt;
        public float VialSecondsRemaining => VialPlaced ? Mathf.Max(0, vialExpiresAt - Time.time) : 0;
        public float VialRemainingFraction => Mathf.Clamp01(VialSecondsRemaining / Mathf.Max(.1f, vialScentSeconds));
        public void LimitVialLifetime(float seconds)
        {
            if (VialPlaced) vialExpiresAt = Mathf.Min(vialExpiresAt, Time.time + Mathf.Max(0, seconds));
        }
        public bool HasVial { get; private set; } = true;
        public bool VialPlaced => !HasVial && vialMarker && vialMarker.enabled;
        InputAction overlayCycle, overlayFlashlight;
        public void PrepareSenses() { Sense = SessionController.LayeredSenses ? 2 : 0; }
        bool lamp;
        float nextThrow;
        float litSeconds, batteryAtIgnition;
        Vector2 input;
        InputActionMap gameplay;
        InputAction move, aimDelta, throwBolt, cycleSense, lightSense, soundSense, scentSense, flashlight;
        void Awake()
        {
            BoltsRemaining = Mathf.Clamp(startingBolts, 0, bolts.Length);
            gameplay = inputActions.FindActionMap("Gameplay", true);
            overlayCycle = gameplay.FindAction("OverlayCycle", true);
            overlayFlashlight = gameplay.FindAction("OverlayFlashlight", true);
            if (vialMarker) vialMarker.enabled = false;
            move = gameplay.FindAction("Move", true);
            aimDelta = gameplay.FindAction("AimDelta", true);
            aimStick = gameplay.FindAction("AimStick", true);
            throwBolt = gameplay.FindAction("Throw", true);
            cycleSense = gameplay.FindAction("CycleSense", true);
            lightSense = gameplay.FindAction("LightSense", true);
            soundSense = gameplay.FindAction("SoundSense", true);
            scentSense = gameplay.FindAction("ScentSense", true);
            flashlight = gameplay.FindAction("Flashlight", true);
        }
        void OnEnable()
        {
            foreach (var map in inputActions.actionMaps) map.actionTriggered += TrackDevice;
            InputSystem.onDeviceChange += DeviceChanged;
            gameplay.Enable();
        }
        void OnDisable()
        {
            foreach (var map in inputActions.actionMaps) map.actionTriggered -= TrackDevice;
            InputSystem.onDeviceChange -= DeviceChanged;
            gameplay.Disable(); input = Vector2.zero; SetMouseAim(false);
        }
        void TrackDevice(InputAction.CallbackContext context)
        {
            if (!context.performed || context.action.name == "Point" || context.control.EvaluateMagnitude() < .2f) return;
            bool gamepad = context.control.device is Gamepad;
            if (!gamepad && !(context.control.device is Mouse) && !(context.control.device is Keyboard)) return;
            if (UsingGamepad == gamepad) return;
            UsingGamepad = gamepad;
            if (aiming)
            {
                Cursor.lockState = gamepad ? CursorLockMode.None : CursorLockMode.Locked;
                skipFirstDelta = true;
            }
        }
        internal static void TrackMenuDevice(InputAction.CallbackContext context)
        {
            if (!context.performed || context.action.name == "Point" || context.control.EvaluateMagnitude() < .2f) return;
            if (context.control.device is Gamepad) UsingGamepad = true;
            else if (context.control.device is Mouse || context.control.device is Keyboard) UsingGamepad = false;
        }
        void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (!UsingGamepad || !(device is Gamepad)) return;
            if (change != InputDeviceChange.Disconnected && change != InputDeviceChange.Removed) return;
            CancelThrow();
            session.PauseForInterruption("Controller disconnected. Reconnect it or use keyboard and mouse.");
        }
        public void SetMouseAim(bool active)
        {
            if (!active) CancelSenseSelection();
            if (aimMarker) aimMarker.gameObject.SetActive(active);
            if (aiming == active) return;
            if (!active) CancelThrow();
            aiming = active;
            skipFirstDelta = active;
            Cursor.lockState = active && !UsingGamepad ? CursorLockMode.Locked : CursorLockMode.None;
        }
        Vector2 movementFacing;
        internal bool IsWalking => input.sqrMagnitude > .0001f && movementFacing.sqrMagnitude > .000001f;

        void UpdateFacing()
        {
            Vector2 facing = IsWalking ? movementFacing : Aim;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(facing.y, facing.x) * Mathf.Rad2Deg - 90);
        }
        void UpdateAim()
        {
            Vector2 delta = aimDelta.ReadValue<Vector2>();
            if (skipFirstDelta) { delta = Vector2.zero; skipFirstDelta = false; }
            float unitsPerPixel = 2 * viewCamera.orthographicSize / Mathf.Max(1, viewCamera.pixelHeight);
            if (UsingGamepad)
            {
                Vector2 stick = aimStick.ReadValue<Vector2>();
                if (stick.sqrMagnitude > .01f) aimOffset = stick.normalized * aimReach;
            }
            else aimOffset = Vector2.ClampMagnitude(aimOffset + delta * (unitsPerPixel * aimSensitivity), aimReach);
            if (aimOffset.sqrMagnitude > .01f) Aim = aimOffset.normalized;
            UpdateFacing();
            float reach = Mathf.Max(.35f, aimOffset.magnitude);
            aimMarker.position = transform.position + (Vector3)(Aim * reach) + Vector3.back * .03f;
        }
        void Update()
        {
            if (VialPlaced && Time.time >= vialExpiresAt) vialMarker.enabled = false;
            if (SenseWheelOpen)
            {
                if (!session.Playing) { CancelSenseSelection(); return; }
                if (UsingGamepad)
                {
                    Vector2 stick = aimStick.ReadValue<Vector2>();
                    if (stick.sqrMagnitude < .01f) wheelStickReady = true;
                    if (wheelStickReady) senseWheel.Point(stick * 80);
                }
                else senseWheel.Move(aimDelta.ReadValue<Vector2>());
                if (!cycleSense.IsPressed())
                {
                    int selected = senseWheel.Selected;
                    CancelSenseSelection();
                    if (selected != Sense) SwitchLightOff();
                    Sense = selected;
                    skipFirstDelta = true;
                }
                return;
            }
            if (!session.AcceptGameplayInput) { input = Vector2.zero; switchPending = false; return; }
            TickLight(Time.deltaTime);
            int previousSense = Sense;
            bool layered = SessionController.LayeredSenses;
            if (layered && overlayCycle.WasPressedThisFrame()) Sense = Sense == 1 ? 2 : 1;
            if (!layered)
            {
                if (cycleSense.WasPressedThisFrame())
                {
                    switchPending = true;
                    switchPressedAt = Time.unscaledTime;
                }
                if (switchPending && !cycleSense.IsPressed())
                {
                    switchPending = false;
                    Sense = (Sense + 2) % 3;
                }
                else if (switchPending && senseWheel && Time.unscaledTime - switchPressedAt >= senseWheelHoldSeconds)
                {
                    switchPending = false;
                    CancelThrow();
                    input = Vector2.zero;
                    SenseWheelOpen = true;
                    timeScaleBeforeWheel = Time.timeScale;
                    Time.timeScale = 0;
                    wheelStickReady = aimStick.ReadValue<Vector2>().sqrMagnitude < .01f;
                    senseWheel.Open(Sense);
                    return;
                }
            }
            if (!layered && lightSense.WasPressedThisFrame()) Sense = 0;
            if (soundSense.WasPressedThisFrame()) Sense = 1;
            if (scentSense.WasPressedThisFrame()) Sense = 2;
            bool senseChanged = Sense != previousSense;
            // A browser may defer pointer lock until a click after the scene loads.
            if (aiming && !UsingGamepad && Cursor.lockState != CursorLockMode.Locked && throwBolt.WasPressedThisFrame())
                Cursor.lockState = CursorLockMode.Locked;
            if (!layered && (senseChanged || Sense != 0)) SwitchLightOff();
            if ((layered ? overlayFlashlight.WasPressedThisFrame() : !senseChanged && Sense == 0 && flashlight.WasPressedThisFrame()))
            {
                if (lamp) SwitchLightOff();
                else
                {
                    if (session.atmosphereAudio) session.atmosphereAudio.PlayFlashlightClick();
                    if (Battery > 0 && (!Recharging || Battery >= minimumRechargePercent / 100f))
                    {
                        Recharging = false;
                        lamp = true;
                        litSeconds = 0;
                        batteryAtIgnition = Battery;
                    }
                }
            }
            if (Sense == 2 && !senseChanged && HasVial && vialMarker && throwBolt.WasPressedThisFrame())
            {
                HasVial = false;
                vialExpiresAt = Time.time + Mathf.Max(.1f, vialScentSeconds);
                Vector3 drop = transform.position;
                vialMarker.transform.position = new Vector3(drop.x, drop.y, -.34f);
                vialMarker.enabled = true;
                if (session.atmosphereAudio) session.atmosphereAudio.PlayVialBreak();
            }
            input = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1);
            UpdateAim();
            if (senseChanged || Sense != 1 || BoltsRemaining <= 0) { CancelThrow(); return; }
            if (throwBolt.WasPressedThisFrame() && Time.time >= nextThrow)
            {
                chargingThrow = true;
                chargeStarted = Time.time;
            }
            if (!chargingThrow) return;
            float charge = Mathf.Clamp01((Time.time - chargeStarted) / Mathf.Max(.05f, throwChargeSeconds));
            if (!throwBolt.WasReleasedThisFrame())
            {
                if (throwChargeTrack && throwChargeFill)
                {
                    throwChargeFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                        throwChargeTrack.rect.width * charge);
                    if (!throwChargeTrack.gameObject.activeSelf) throwChargeTrack.gameObject.SetActive(true);
                }
                return;
            }
            CancelThrow();
            foreach (Bolt bolt in bolts)
            {
                if (bolt.Active) continue;
                float range = Mathf.Lerp(shortThrowRange, Mathf.Max(shortThrowRange, fullThrowRange), charge);
                bolt.Launch(transform.position, Aim * throwSpeed, range);
                BoltsRemaining--;
                nextThrow = Time.time + throwCooldown;
                break;
            }
        }
        public void CancelSenseSelection()
        {
            switchPending = false;
            if (!SenseWheelOpen) return;
            SenseWheelOpen = false;
            senseWheel.gameObject.SetActive(false);
            Time.timeScale = timeScaleBeforeWheel;
            skipFirstDelta = true;
        }
        void CancelThrow()
        {
            if (!chargingThrow) return;
            chargingThrow = false;
            if (throwChargeTrack) throwChargeTrack.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!chargingThrow || !throwChargeTrack || !viewCamera) return;
            Transform cameraView = viewCamera.transform;
            throwChargeTrack.SetPositionAndRotation(
                transform.position + cameraView.up * throwChargeHeight - cameraView.forward * .12f,
                cameraView.rotation);
        }
        void TickLight(float dt)
        {
            if (Recharging)
            {
                Battery = Mathf.Min(1, Battery + dt / Mathf.Max(.01f, rechargeSeconds));
                if (Battery >= 1) Recharging = false;
            }
            else if (lamp)
            {
                litSeconds += dt;
                Battery = Mathf.Max(0, Battery - dt / Mathf.Max(.01f, batterySeconds));
                if (Battery <= .000001f) SwitchLightOff();
            }
        }
        void SwitchLightOff()
        {
            if (!lamp) return;
            lamp = false;
            if (session.atmosphereAudio) session.atmosphereAudio.PlayFlashlightClick();
            if (litSeconds <= flashWindowSeconds)
                Battery = Mathf.Max(0, Mathf.Min(Battery, batteryAtIgnition - flashMinimumCost));
            if (Battery <= .000001f) { Battery = 0; Recharging = true; }
        }
        internal void ReceiveCaughtBolt()
        {
            BoltsRemaining++;
            if (session.atmosphereAudio) session.atmosphereAudio.PlayBoltPickup();
        }
        void FixedUpdate()
        {
            if (!session.Playing) return;
            Vector2 before = transform.position;
            Vector2 moved = Motion.Move(before, input * speed * Time.fixedDeltaTime, radius, walls);
            movementFacing = moved - before;
            UpdateFacing();
            if (FloorHole.Crosses(before, moved, out var hole, out var entry))
            {
                transform.position = new Vector3(entry.x, entry.y, transform.position.z);
                session.FallIntoHole(hole);
                return;
            }
            transform.position = new Vector3(moved.x, moved.y, transform.position.z);
            if (session.CrossesStairEntrance(before, moved, out _))
            {
                session.Finish(true);
                return;
            }
            if (scentTrail) scentTrail.RecordMovement(before, moved);
            foreach (Bolt bolt in bolts)
                if (bolt.TryCollect(moved, boltPickupRadius, walls.value | FloorHole.Mask)
                    || bolt.TryCatchPlayerMovement(before, moved, radius)) ReceiveCaughtBolt();
        }
    }
    public static class Motion
    {
        const float Skin = .015f;
        static readonly Collider2D[] overlaps = new Collider2D[32];
        static readonly RaycastHit2D[] hits = new RaycastHit2D[32];

        public static Vector2 Move(Vector2 from, Vector2 delta, float radius, LayerMask walls)
        {
            var filter = new ContactFilter2D();
            filter.SetLayerMask(walls);
            filter.useTriggers = false;

            // Recover shallow overlaps before casting. A cast starting overlapped returns an
            // artificial normal opposite its direction, which used to block even moving away.
            for (int pass = 0; pass < 8; pass++)
            {
                int count = Physics2D.OverlapCircle(from, radius + Skin, filter, overlaps);
                bool corrected = false;
                for (int n = 0; n < count; n++)
                {
                    Vector2 separation = from - overlaps[n].ClosestPoint(from);
                    float gap = separation.magnitude;
                    // A centre inside solid geometry is an invalid spawn, not a corner graze.
                    if (gap < .00001f || gap >= radius + Skin) continue;
                    from += separation / gap * (radius + Skin - gap);
                    corrected = true;
                }
                if (!corrected) break;
            }

            // Sweep the full movement and project only the inward component onto the surface.
            // Multiple contacts let us slide around a corner without entering either wall.
            for (int i = 0; i < 4 && delta.sqrMagnitude > .000001f; i++)
            {
                float distance = delta.magnitude;
                Vector2 direction = delta / distance;
                int count = Physics2D.CircleCast(from, radius, direction, filter, hits, distance + Skin);
                RaycastHit2D hit = default;
                float nearest = float.PositiveInfinity;
                for (int n = 0; n < count; n++)
                {
                    var candidate = hits[n];
                    Vector2 normal = candidate.normal;
                    if (candidate.distance <= .00001f)
                    {
                        Vector2 separation = from - candidate.collider.ClosestPoint(from);
                        if (separation.sqrMagnitude > .00000001f) normal = separation.normalized;
                    }
                    // Tangential and separating contacts must not trap the actor.
                    if (Vector2.Dot(direction, normal) >= -.00001f) continue;
                    if (candidate.distance >= nearest) continue;
                    candidate.normal = normal;
                    hit = candidate; nearest = candidate.distance;
                }
                if (!hit.collider) return from + delta;
                float travel = Mathf.Clamp(hit.distance - Skin, 0, distance);
                from += direction * travel;
                delta = direction * (distance - travel);
                delta -= hit.normal * Mathf.Min(0, Vector2.Dot(delta, hit.normal));
            }
            return from;
        }
    }
}
