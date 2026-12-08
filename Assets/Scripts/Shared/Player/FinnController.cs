using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace OooAdventure
{
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class FinnController : MonoBehaviour
    {
        public float moveSpeed = 5, jumpSpeed = 13.5f;
        public int maxHealth = 100;
        public LayerMask groundMask, enemyMask;
        public Animator animator;
        public SpriteRenderer image;
        [InspectorName("Atk Range")] public Transform attackPoint;
        public PlayerSwordHitbox sword;

        [Header("Jake Skills")]
        public Transform shieldAnchor;
        public JakeShieldBehaviour shieldPrefab;
        public float shieldDuration = 3f;
        public float shieldCooldown = 6f;
        public Transform bridgeSpawnAnchor;
        public JakeBridgeBehaviour tempBridgePrefab;
        public float tempBridgeWidth = 3.2f;
        public float tempBridgeDuration = 6f;
        public float tempBridgeCooldown = 4f;

        public int Health { get; private set; }
        public bool IsDead => Health <= 0;
        public bool Grounded { get; private set; }
        public bool FacingRight { get; private set; } = true;
        public Rigidbody2D Body { get; private set; }

        public bool CanUseJakeBridge
        {
            get
            {
                string sceneName = SceneManager.GetActiveScene().name;
                return sceneName.StartsWith("C3_") || sceneName == "Boss03_DarkKnight";
            }
        }
        public bool HasActiveShield => activeShield != null && activeShield.IsActive;
        public float ShieldRemaining => HasActiveShield ? activeShield.Remaining : 0f;
        public float ShieldCooldownRemaining => HasActiveShield ? 0f : Mathf.Max(0f, shieldReadyAt - Time.time);
        public float ShieldFillAmount
        {
            get
            {
                if (HasActiveShield) return activeShield.Duration > 0f ? Mathf.Clamp01(activeShield.Remaining / activeShield.Duration) : 0f;
                float cdSpan = Mathf.Max(0.1f, shieldCooldown - shieldDuration);
                return ShieldCooldownRemaining > 0f ? 1f - Mathf.Clamp01(ShieldCooldownRemaining / cdSpan) : 1f;
            }
        }

        public bool HasActiveTempBridge => activeTempBridge != null;
        public float TempBridgeRemaining => activeTempBridge != null ? activeTempBridge.Remaining : 0f;
        public float BridgeCooldownRemaining => Mathf.Max(0f, bridgeReadyAt - Time.time);
        public float BridgeFillAmount
        {
            get
            {
                if (HasActiveTempBridge && activeTempBridge.Lifetime > 0f)
                    return Mathf.Clamp01(activeTempBridge.Remaining / activeTempBridge.Lifetime);
                return BridgeCooldownRemaining > 0f
                    ? 1f - Mathf.Clamp01(BridgeCooldownRemaining / Mathf.Max(0.1f, tempBridgeCooldown))
                    : 1f;
            }
        }

        float movement, jumpUntil, lastGrounded = float.NegativeInfinity, nextAttack, hurtUntil, invulnerableUntil;
        float shieldReadyAt = float.NegativeInfinity, bridgeReadyAt = float.NegativeInfinity;
        JakeShieldBehaviour activeShield;
        JakeBridgeBehaviour activeTempBridge;
        BoxCollider2D bodyCollider;
        internal BoxCollider2D BodyCollider => bodyCollider;

        void Awake()
        {
            Body = GetComponent<Rigidbody2D>(); bodyCollider = GetComponent<BoxCollider2D>();
            Health = maxHealth;
            sword.Close();
        }

        void Update()
        {
            if (Level01Game.Instance == null || !Level01Game.Instance.IsPlaying || IsDead) return;
            movement = Input.GetAxisRaw("Horizontal");
            var keys = Keyboard.current;
            if (keys != null)
            {
                if (movement == 0) movement = ((keys.dKey.isPressed || keys.rightArrowKey.isPressed) ? 1 : 0)
                    - ((keys.aKey.isPressed || keys.leftArrowKey.isPressed) ? 1 : 0);
                if (keys.spaceKey.wasPressedThisFrame) jumpUntil = Time.time + .12f;
                if (keys.enterKey.wasPressedThisFrame) TryAttack();
            }
            if ((keys != null && keys.qKey.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.Q))
                TryActivateJakeShield();
            if ((keys != null && keys.kKey.wasPressedThisFrame) || Input.GetKeyDown(KeyCode.K))
                TryActivateJakeBridge();

            if (movement != 0 && Time.time > hurtUntil)
            {
                FacingRight = movement > 0;
                image.flipX = !FacingRight;
                attackPoint.localPosition = new Vector3(FacingRight ? .8f : -.8f, .65f, 0);
                if (bridgeSpawnAnchor != null)
                    bridgeSpawnAnchor.localPosition = new Vector3(FacingRight ? .55f : -.55f, 0f, 0);
            }
            image.color = Time.time < invulnerableUntil && Mathf.FloorToInt(Time.time * 16) % 2 == 0
                ? new Color(1, 1, 1, .35f) : Color.white;
            UpdateAnimatorParameters();
        }

        void FixedUpdate()
        {
            var game = Level01Game.Instance;
            if (IsDead || game == null || !game.IsPlaying) return;
            var bounds = bodyCollider.bounds;
            Grounded = Body.linearVelocityY <= .1f && Physics2D.OverlapBox(
                new Vector2(bounds.center.x, bounds.min.y - .035f), new Vector2(bounds.size.x * .72f, .09f), 0, groundMask);
            if (Grounded) lastGrounded = Time.time;
            if (Time.time > hurtUntil)
            {
                float targetSpeed = movement * moveSpeed;
                var feet = new Vector2(bounds.center.x, bounds.min.y - .06f);
                if (Grounded && game.IsOnConveyor(feet))
                    targetSpeed += game.conveyorSpeed;
                bool onIce = Grounded && game.IsSlippery(feet);
                Body.linearVelocityX = onIce
                    ? Mathf.MoveTowards(Body.linearVelocityX, targetSpeed, 10f * Time.fixedDeltaTime)
                    : targetSpeed;
            }
            if (jumpUntil > Time.time && Time.time - lastGrounded < .1f && Time.time > hurtUntil)
            {
                Body.linearVelocityY = jumpSpeed; jumpUntil = 0; lastGrounded = -10; Grounded = false;
            }
            if (transform.position.y < -6) TakeDamage(maxHealth, transform.position, true);
        }

        public void TryAttack()
        {
            if (IsDead || Time.time < nextAttack || Time.time < hurtUntil || !Level01Game.Instance.IsPlaying) return;
            nextAttack = Time.time + .4f;
            sword.BeginSwing(); animator.SetTrigger("Atk");
        }

        public bool TryActivateJakeShield()
        {
            if (IsDead || Level01Game.Instance == null || !Level01Game.Instance.IsPlaying) return false;
            if (HasActiveShield || Time.time < shieldReadyAt || shieldPrefab == null) return false;
            SpawnShield(shieldDuration, Mathf.Max(shieldDuration, shieldCooldown));
            Level01Game.Instance.Notify($"Jake dựng khiên bảo vệ trong {shieldDuration:0} giây!", 2f);
            return true;
        }

        public void ActivateJakeShieldFromShrine(float seconds)
        {
            if (IsDead || shieldPrefab == null) return;
            SpawnShield(seconds, seconds);
        }

        void SpawnShield(float duration, float cooldownTotal)
        {
            if (activeShield != null) Destroy(activeShield.gameObject);
            Transform parent = shieldAnchor != null ? shieldAnchor : transform;
            Vector3 pos = shieldAnchor != null ? shieldAnchor.position : transform.position + Vector3.up * 0.65f;
            activeShield = Instantiate(shieldPrefab, pos, Quaternion.identity, parent);
            activeShield.name = "JakeShield (Instantiated)";
            activeShield.transform.localPosition = shieldAnchor != null ? Vector3.zero : Vector3.up * 0.65f;
            activeShield.Initialize(this, duration);
            shieldReadyAt = Time.time + cooldownTotal;
        }

        public void NotifyShieldEnded(JakeShieldBehaviour ended)
        {
            if (activeShield == ended) activeShield = null;
        }

        public bool TryActivateJakeBridge()
        {
            if (IsDead || !CanUseJakeBridge || Level01Game.Instance == null || !Level01Game.Instance.IsPlaying) return false;
            if (activeTempBridge != null) return activeTempBridge.RequestRetraction();
            if (LevelDevice.ActiveBridgeAnchor != null)
                return LevelDevice.ActiveBridgeAnchor.TryActivateBridge();

            if (Time.time < bridgeReadyAt || tempBridgePrefab == null) return false;

            int dir = FacingRight ? 1 : -1;
            Vector3 pos = bridgeSpawnAnchor != null
                ? bridgeSpawnAnchor.position
                : transform.position + new Vector3(dir * 0.55f, 0f, 0f);
            activeTempBridge = Instantiate(tempBridgePrefab, pos, Quaternion.identity);
            activeTempBridge.name = "Jake Bridge Temp (Instantiated)";
            activeTempBridge.ConfigureSpan(tempBridgeWidth, dir, tempBridgeDuration);
            bridgeReadyAt = Time.time + tempBridgeCooldown;
            Level01Game.Instance.Notify($"Jake duỗi cầu tạm trong {tempBridgeDuration:0} giây!", 2f);
            return true;
        }

        public void TakeDamage(int amount, Vector2 from) => TakeDamage(amount, from, false);

        public void TakeDamage(int amount, Vector2 from, bool bypassShield)
        {
            if (IsDead || Level01Game.Instance == null || !Level01Game.Instance.IsPlaying) return;
            if (!bypassShield && HasActiveShield)
            {
                activeShield.TriggerBlock();
                return;
            }
            if (!bypassShield && Time.time < invulnerableUntil) return;

            Health = Mathf.Max(0, Health - amount);
            sword.Close();
            invulnerableUntil = Time.time + 1f; hurtUntil = Time.time + .22f;
            Level01Game.Instance.RefreshHud();
            if (IsDead)
            {
                if (activeShield != null) Destroy(activeShield.gameObject);
                Body.linearVelocity = Vector2.zero;
                Body.gravityScale = 0;
                Body.bodyType = RigidbodyType2D.Kinematic;
                bodyCollider.enabled = false;
                image.color = Color.white;
                animator.ResetTrigger("Atk"); animator.ResetTrigger("Hurt"); animator.SetTrigger("Die");
                Level01Game.Instance.PlayerDied();
            }
            else
            {
                Body.linearVelocity = new Vector2(transform.position.x >= from.x ? 4 : -4, 4);
                animator.ResetTrigger("Atk"); animator.SetTrigger("Hurt");
            }
        }

        public void Heal(int amount)
        { if (!IsDead) { Health = Mathf.Min(maxHealth, Health + amount); Level01Game.Instance.RefreshHud(); } }

        void UpdateAnimatorParameters()
        {
            animator.SetBool("Run", Mathf.Abs(Body.linearVelocityX) > .1f);
            animator.SetBool("Grounded", Grounded);
            animator.SetFloat("VerticalSpeed", Body.linearVelocityY);
        }

        public void JakeShield(float seconds) => ActivateJakeShieldFromShrine(seconds);
    }
}
