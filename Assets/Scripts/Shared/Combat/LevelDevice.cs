using UnityEngine;
using UnityEngine.InputSystem;

namespace OooAdventure
{
    public class LevelDevice : MonoBehaviour
    {
        public enum Kind { Switch, Bridge, Spring, Shield }
        public Kind kind;
        public GameObject target;
        public Sprite activeSprite;
        [Header("Slide-Style Prefab & Feedback")]
        public Transform spawnPoint;
        public JakeBridgeBehaviour bridgePrefab;
        public float bridgeWidth = 6f;
        public int bridgeDirection = 1;
        public float shieldBoostDuration = 4f;
        public Animator animator;
        public AudioSource audioSource;
        public AudioClip activateClip;

        public static LevelDevice ActiveBridgeAnchor { get; private set; }
        public bool IsActivated => activated;

        bool activated;
        bool playerInside;
        bool hasTriggerCollider;
        float readyAt;
        JakeBridgeBehaviour activeBridge;
        Sprite anchorIdleSprite;

        Vector3 BridgeOrigin => spawnPoint != null ? spawnPoint.position : transform.position;
        Vector3 FarBank => BridgeOrigin + Vector3.right * (BridgeDirection * bridgeWidth);
        int BridgeDirection => bridgeDirection < 0 ? -1 : 1;

        string Hint => kind switch
        {
            Kind.Switch => "[E] Bật công tắc",
            Kind.Bridge => "[K] Gọi Jake làm cầu",
            Kind.Spring => "[E] Nhờ Jake bật cao",
            _ => "[E] Nạp & gọi khiên Jake"
        };

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            var col = GetComponent<Collider2D>();
            hasTriggerCollider = col != null && col.isTrigger;
            if (kind == Kind.Bridge && GetComponentInChildren<SpriteRenderer>() is SpriteRenderer marker)
                anchorIdleSprite = marker.sprite;
        }

        void OnDisable()
        {
            playerInside = false;
            if (ActiveBridgeAnchor == this) ActiveBridgeAnchor = null;
        }

        void OnDestroy()
        {
            if (ActiveBridgeAnchor == this) ActiveBridgeAnchor = null;
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsPlayerBody(other)) return;
            playerInside = true;
            if (kind == Kind.Bridge) ActiveBridgeAnchor = this;
        }

        void OnTriggerStay2D(Collider2D other)
        {
            if (!IsPlayerBody(other)) return;
            playerInside = true;
            if (kind == Kind.Bridge) ActiveBridgeAnchor = this;
        }

        void OnTriggerExit2D(Collider2D other)
        {
            if (!IsPlayerBody(other)) return;
            playerInside = false;
            if (ActiveBridgeAnchor == this) ActiveBridgeAnchor = null;
        }

        static bool IsPlayerBody(Collider2D other)
        {
            return other.CompareTag("Player") && other.GetComponent<FinnController>() != null;
        }

        void Update()
        {
            var game = Level01Game.Instance;
            if (!game || !game.IsPlaying || game.player == null || game.player.IsDead)
            {
                if (ActiveBridgeAnchor == this) ActiveBridgeAnchor = null;
                return;
            }

            var player = game.player;
            bool inRange = hasTriggerCollider
                ? playerInside
                : Vector2.Distance(player.transform.position, transform.position) <= 2.1f;

            if (kind == Kind.Bridge)
            {
                UpdateBridgeAnchor(player, inRange);
                return;
            }

            if (!inRange || activated || Time.time < readyAt) return;
            game.Prompt(Hint);

            bool interactPressed = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                || Input.GetKeyDown(KeyCode.E);
            if (!interactPressed) return;

            switch (kind)
            {
                case Kind.Switch:
                    if (target != null) target.SetActive(false);
                    activated = true;
                    ApplyActivatedVisuals();
                    game.PlaySwitchSound();
                    break;
                case Kind.Spring:
                    player.Body.linearVelocityY = 18;
                    readyAt = Time.time + .7f;
                    if (animator != null) animator.SetTrigger("Pulse");
                    OnDeviceActivateEvent();
                    break;
                case Kind.Shield:
                    player.ActivateJakeShieldFromShrine(shieldBoostDuration);
                    game.Notify($"Trụ khiên nạp đầy • Jake che chắn trong {shieldBoostDuration:0} giây!", 2.5f);
                    readyAt = Time.time + 5f;
                    if (animator != null) animator.SetTrigger("Pulse");
                    OnDeviceActivateEvent();
                    break;
            }
        }

        bool NearFarBank(FinnController player)
        {
            Vector2 offset = player.transform.position - FarBank;
            float alongBank = offset.x * BridgeDirection;
            return bridgePrefab && alongBank >= .20f && alongBank <= 2.1f && Mathf.Abs(offset.y) <= 1.35f;
        }

        void UpdateBridgeAnchor(FinnController player, bool nearAnchor)
        {
            if (activated && bridgePrefab && !activeBridge)
            {
                activated = false;
                if (anchorIdleSprite && GetComponentInChildren<SpriteRenderer>() is SpriteRenderer marker)
                    marker.sprite = anchorIdleSprite;
                if (animator)
                {
                    animator.SetBool("Activated", false);
                    animator.Play("Idle", 0);
                }
            }

            bool nearFarBank = NearFarBank(player);
            bool overDeck = activeBridge && activeBridge.IsPlayerOverDeck(player);
            if (nearAnchor || nearFarBank || overDeck)
            {
                ActiveBridgeAnchor = this;
                if (!activated)
                    Level01Game.Instance.Prompt(nearFarBank ? "[K] Gọi Jake bắc cầu quay lại" : Hint);
                else if (activeBridge && activeBridge.CanRequestRetraction)
                    Level01Game.Instance.Prompt("[K] Thu cầu Jake");
            }
            else if (ActiveBridgeAnchor == this) ActiveBridgeAnchor = null;
        }

        public bool TryActivateBridge()
        {
            var game = Level01Game.Instance;
            if (kind != Kind.Bridge || game == null || !game.IsPlaying) return false;
            if (activated) return activeBridge && activeBridge.RequestRetraction();

            activated = true;

            if (bridgePrefab != null)
            {
                bool returning = NearFarBank(game.player);
                activeBridge = Instantiate(bridgePrefab, returning ? FarBank : BridgeOrigin, Quaternion.identity);
                activeBridge.name = "Jake Bridge (Instantiated)";
                activeBridge.ConfigureSpan(bridgeWidth, returning ? -BridgeDirection : BridgeDirection);
            }
            else if (target != null)
            {
                target.SetActive(true);
            }

            ApplyActivatedVisuals();
            game.Notify("Jake đã bắc cầu qua khe!", 2.2f);
            return true;
        }

        void ApplyActivatedVisuals()
        {
            if (activeSprite != null)
            {
                var sr = GetComponentInChildren<SpriteRenderer>();
                if (sr != null) sr.sprite = activeSprite;
            }
            if (animator != null) animator.SetBool("Activated", true);
            else OnDeviceActivateEvent();
        }

        // Animation Event hook (ready for 3D AudioClip in Slide 7 workflow).
        public void OnDeviceActivateEvent()
        {
            if (audioSource != null && activateClip != null) audioSource.PlayOneShot(activateClip);
        }
    }
}
