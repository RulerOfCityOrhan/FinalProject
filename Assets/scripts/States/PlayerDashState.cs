namespace FinalProject.Player
{
    using UnityEngine;

    /// <summary>
    /// Yana kaçınma (dash). PlayerSlidingState temel alındı:
    /// - çömelme (boy kısaltma, kamera indirme) kaldırıldı,
    /// - kayma yönü ileri yerine sağa/sola çevrildi,
    /// - ileri koşu dash boyunca aynı hızla devam ediyor,
    /// - hız profili hızlı başlayıp yavaşlıyor; toplam yan mesafe dashDistance kadar.
    /// </summary>
    public class PlayerDashState : PlayerBaseState
    {
        private float dashTimer;
        private int direction;        // -1 sol, +1 sağ
        private float forwardSpeed;   // dash'e girerkenki ileri hız, aynen korunur
        private float peakSideSpeed;  // dash başındaki yan hız

        public PlayerDashState(FirstPersonController currentContext, PlayerStateFactory playerStateFactory)
            : base(currentContext, playerStateFactory) { }

        public override void EnterState()
        {
            direction = ctx.input.dashRequest >= 0 ? 1 : -1;
            ctx.input.ConsumeDash();

            float duration = Mathf.Max(ctx.dashDuration, 0.01f);
            dashTimer = duration;
            ctx.dashCooldownTimer = ctx.dashCooldown + duration;

            forwardSpeed = Mathf.Max(0f, Vector3.Dot(ctx.currentVelocity, ctx.transform.forward));

            // Yan hız = peak * sqrt(kalan oran). Bu eğrinin ortalaması peak'in 2/3'ü,
            // yani toplam mesafe = peak * süre * 2/3 → peak = mesafe / (süre * 2/3).
            peakSideSpeed = ctx.dashDistance / (duration * (2f / 3f));
        }

        public override void UpdateState()
        {
            dashTimer -= Time.deltaTime;
            float progress = Mathf.Clamp01(dashTimer / Mathf.Max(ctx.dashDuration, 0.01f)); // 1 → 0

            // Görsel: FOV patlaması, dash yönüne yatma, head bob yok, kamera ayakta yüksekliğinde.
            ctx.targetFov = ctx.sprintFov + ctx.dashFovBoost * progress;
            ctx.currentBobIntensity = 0;
            ctx.targetTilt = -direction * ctx.dashTiltAmount * progress;
            ctx.targetCameraY = ctx.standingCameraHeight;

            if (HandleDashMovement(progress)) return; // duvara çarptı, state değişti

            CheckSwitchStates();
        }

        public override void ExitState()
        {
            // Dash bitince yalnızca ileri hız kalsın; yoksa Grounded yandaki hızı birkaç kare daha taşır.
            ctx.currentVelocity = ctx.transform.forward * forwardSpeed;
        }

        public override void CheckSwitchStates()
        {
            if (dashTimer > 0f) return;

            if (ctx.isGrounded) SwitchState(factory.Grounded());
            else SwitchState(factory.Fall());
        }

        /// <returns>Duvara çarpıp state değiştirdiyse true.</returns>
        private bool HandleDashMovement(float progress)
        {
            float sideSpeed = peakSideSpeed * Mathf.Sqrt(progress);

            Vector3 forwardMove = ctx.transform.forward * forwardSpeed;
            Vector3 sideMove = ctx.transform.right * (direction * sideSpeed);
            Vector3 finalMove = forwardMove + sideMove;

            ctx.characterController.Move(finalMove * Time.deltaTime);

            // Duvara çarpma: sadece yan hıza bakılır (ileri hız toplamı yanıltmasın).
            Vector3 actualVelocity = ctx.characterController.velocity;
            float actualSideSpeed = Vector3.Dot(actualVelocity, ctx.transform.right) * direction;

            if (sideSpeed > 3f && actualSideSpeed < sideSpeed * 0.2f)
            {
                ctx.TriggerCameraShake(0.15f, 0.4f, new Vector3(direction, 0f, 0f));
                dashTimer = 0f;
                if (ctx.isGrounded) SwitchState(factory.Grounded());
                else SwitchState(factory.Fall());
                return true;
            }

            // Yer çekimi: yerdeyse zemine yapış, kenardan taştıysa düşmeye başla.
            if (ctx.isGrounded) ctx.moveDirection.y = -5f;
            else ctx.moveDirection.y -= ctx.gravity * Time.deltaTime;
            ctx.characterController.Move(new Vector3(0, ctx.moveDirection.y, 0) * Time.deltaTime);

            return false;
        }
    }
}
