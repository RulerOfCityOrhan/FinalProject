namespace FinalProject.Player
{
    using UnityEngine;
    using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
    using UnityEngine.InputSystem;
    using ETouch = UnityEngine.InputSystem.EnhancedTouch;
#endif

    /// <summary>
    /// Mobil koşu oyunu girdisi (Into the Dead tarzı).
    /// - Ekranın sol yarısını basılı tut: sola kay, sağ yarısını basılı tut: sağa kay.
    /// - Aynı tarafa iki kez hızlıca dokun: o tarafa dash.
    /// - Otomatik koşu açıkken karakter kendiliğinden ileri gider.
    /// Editörde test için: fare tıklaması dokunma gibi davranır; A/D (veya oklar) basılı tutma,
    /// A/D'ye çift basma veya Q/E de dash yapar.
    /// Input Action dosyalarını kullanmaz; cihazları doğrudan okur.
    /// </summary>
    [DefaultExecutionOrder(-100)] // FirstPersonController'dan önce çalışsın ki aynı karenin girdisini okusun
    public class InputManager : MonoBehaviour, IInputManager
    {
        [Header("Runner")]
        [Tooltip("Açıksa karakter sürekli ileri koşar; W/S yok sayılır.")]
        public bool autoRunEnabled = true;

        [Header("Steering (hold left / right side of screen)")]
        [Tooltip("Basılı tutunca yönlendirmenin 0'dan 1'e çıkma hızı (saniyede). Düşük = daha yavaş, yumuşak giriş.")]
        public float steerRiseSpeed = 3f;
        [Tooltip("Bırakınca / yön değiştirince yönlendirmenin sıfıra dönme hızı (saniyede).")]
        public float steerFallSpeed = 6f;

        [Header("Dash (double tap)")]
        [Tooltip("İki dokunuş arasındaki en uzun süre (saniye).")]
        public float doubleTapWindow = 0.3f;
        [Tooltip("Dash isteği bu kadar süre bekletilir (ör. cooldown bitmek üzereyken basıldıysa kaybolmasın).")]
        public float dashBufferTime = 0.15f;

        [Header("Editor / Desktop")]
        [Tooltip("Fare sol tık dokunma gibi davranır (editörde test için).")]
        public bool mouseActsAsTouch = true;
        [Tooltip("Fare ile etrafa bakma (runner'da kapalı kalmalı).")]
        public bool enableMouseLook = false;
        [Tooltip("UI elemanlarının (buton vb.) üstündeki dokunmalar hareket için sayılmaz.")]
        public bool ignoreTouchesOverUI = true;

        private float steer;            // yumuşatılmış yatay girdi, -1..1
        private int pendingDash;        // -1, 0, +1
        private float pendingDashTime;
        private float lastTapTimeLeft = -10f;
        private float lastTapTimeRight = -10f;

        // ---------------- IInputManager ----------------

        public bool autoRun => autoRunEnabled;

        public int dashRequest => pendingDash;

        public void ConsumeDash() => pendingDash = 0;

        public Vector2 moveInput
        {
            get
            {
                if (autoRunEnabled)
                    return new Vector2(steer, 1f); // ileri hep tam, yan girdi ayrı (normalize yok)

                float forward = 0f;
#if ENABLE_INPUT_SYSTEM
                if (Keyboard.current != null)
                {
                    if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) forward += 1;
                    if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) forward -= 1;
                }
#else
                forward = Input.GetAxisRaw("Vertical");
#endif
                return Vector2.ClampMagnitude(new Vector2(steer, forward), 1f);
            }
        }

        public Vector2 lookInput
        {
            get
            {
                if (!enableMouseLook) return Vector2.zero;
#if ENABLE_INPUT_SYSTEM
                if (Mouse.current == null) return Vector2.zero;
                // Multiply by a small delta factor to match the feeling of the old Input.GetAxis
                return Mouse.current.delta.ReadValue() * 0.05f;
#else
                return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif
            }
        }

        public bool jump
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.spaceKey.isPressed;
#else
                return Input.GetKey(KeyCode.Space);
#endif
            }
        }

        // Otomatik koşuda hep "sprint": koşu hızı, sprint FOV'u ve head bob kullanılır.
        public bool sprint
        {
            get
            {
                if (autoRunEnabled) return true;
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
#else
                return Input.GetKey(KeyCode.LeftShift);
#endif
            }
        }

        public bool crouch
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed);
#else
                return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
#endif
            }
        }

        public bool slide
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed);
#else
                return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
#endif
            }
        }

        // ---------------- Unity ----------------

#if ENABLE_INPUT_SYSTEM
        private void OnEnable() => ETouch.EnhancedTouchSupport.Enable();
        private void OnDisable() => ETouch.EnhancedTouchSupport.Disable();
#endif

        private void Update()
        {
            int heldSide = ReadHeldSideAndTaps();

            // Yönlendirmeyi yumuşat: basılı tutunca yavaşça artar, bırakınca daha hızlı söner.
            float target = heldSide;
            bool growing = target != 0f && (steer == 0f || Mathf.Sign(target) == Mathf.Sign(steer));
            float rate = growing ? steerRiseSpeed : steerFallSpeed;
            steer = Mathf.MoveTowards(steer, target, rate * Time.deltaTime);

            // Kullanılmayan dash isteği bir süre sonra düşer.
            if (pendingDash != 0 && Time.unscaledTime - pendingDashTime > dashBufferTime)
                pendingDash = 0;
        }

        // ---------------- Touch / mouse / keyboard ----------------

        /// <summary>
        /// Bu karede basılı tutulan tarafı döndürür (-1 sol, +1 sağ, 0 yok) ve yeni dokunuşları çift tıklama için kaydeder.
        /// Birden fazla parmak varsa en son basılan parmağın tarafı geçerlidir.
        /// </summary>
        private int ReadHeldSideAndTaps()
        {
            int heldSide = 0;

#if ENABLE_INPUT_SYSTEM
            // Dokunmatik
            double latestStart = double.MinValue;
            var touches = ETouch.Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                if (ignoreTouchesOverUI && IsOverUI(t.touchId)) continue;

                int side = SideOf(t.screenPosition.x);

                if (t.phase == UnityEngine.InputSystem.TouchPhase.Began)
                    RegisterTap(side);

                if (t.phase == UnityEngine.InputSystem.TouchPhase.Ended || t.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    continue;

                if (t.startTime > latestStart)
                {
                    latestStart = t.startTime;
                    heldSide = side;
                }
            }

            // Fare (editör testi). Dokunma varken fareyi sayma; "Simulate Touch" açıksa çift sayılmasın.
            if (mouseActsAsTouch && touches.Count == 0 && Mouse.current != null)
            {
                var mouse = Mouse.current;
                bool mouseOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!(ignoreTouchesOverUI && mouseOverUI))
                {
                    int side = SideOf(mouse.position.ReadValue().x);
                    if (mouse.leftButton.wasPressedThisFrame) RegisterTap(side);
                    if (mouse.leftButton.isPressed) heldSide = side;
                }
            }

            // Klavye (editör testi)
            var kb = Keyboard.current;
            if (kb != null)
            {
                bool leftDown = kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame;
                bool rightDown = kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame;
                if (leftDown) RegisterTap(-1);
                if (rightDown) RegisterTap(+1);

                if (kb.qKey.wasPressedThisFrame) RequestDash(-1);
                if (kb.eKey.wasPressedThisFrame) RequestDash(+1);

                if (heldSide == 0)
                {
                    bool left = kb.aKey.isPressed || kb.leftArrowKey.isPressed;
                    bool right = kb.dKey.isPressed || kb.rightArrowKey.isPressed;
                    heldSide = (right ? 1 : 0) - (left ? 1 : 0);
                }
            }
#else
            // Eski Input Manager için basit yedek (bu projede yeni Input System açık).
            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(Input.touchCount - 1);
                int side = SideOf(t.position.x);
                if (t.phase == UnityEngine.TouchPhase.Began) RegisterTap(side);
                heldSide = side;
            }
            if (Input.GetKeyDown(KeyCode.Q)) RequestDash(-1);
            if (Input.GetKeyDown(KeyCode.E)) RequestDash(+1);
            if (heldSide == 0) heldSide = Mathf.RoundToInt(Input.GetAxisRaw("Horizontal"));
#endif
            return heldSide;
        }

        private static int SideOf(float screenX) => screenX < Screen.width * 0.5f ? -1 : 1;

        /// <summary>Aynı tarafa doubleTapWindow içinde ikinci dokunuş gelirse dash ister.</summary>
        private void RegisterTap(int side)
        {
            float now = Time.unscaledTime;
            if (side < 0)
            {
                if (now - lastTapTimeLeft <= doubleTapWindow) { RequestDash(-1); lastTapTimeLeft = -10f; }
                else lastTapTimeLeft = now;
            }
            else
            {
                if (now - lastTapTimeRight <= doubleTapWindow) { RequestDash(+1); lastTapTimeRight = -10f; }
                else lastTapTimeRight = now;
            }
        }

        private void RequestDash(int direction)
        {
            pendingDash = direction;
            pendingDashTime = Time.unscaledTime;
        }

        private static bool IsOverUI(int pointerId)
        {
            var es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject(pointerId);
        }
    }
}
