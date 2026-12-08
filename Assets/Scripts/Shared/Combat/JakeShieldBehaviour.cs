using UnityEngine;

namespace OooAdventure
{
    [RequireComponent(typeof(CircleCollider2D), typeof(Rigidbody2D), typeof(Animator))]
    public class JakeShieldBehaviour : MonoBehaviour
    {
        public float defaultDuration = 3f;
        public Animator animator;
        public SpriteRenderer visualRenderer;
        public AudioSource audioSource;
        public AudioClip summonClip;
        public AudioClip blockClip;

        public float Duration { get; private set; }
        public float Remaining => expired ? 0f : Mathf.Max(0f, expiresAt - Time.time);
        public bool IsActive => !expired && Time.time < expiresAt;

        FinnController owner;
        float expiresAt;
        bool initialized;
        bool expiringTriggered;
        bool expired;

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
        }

        void Start()
        {
            if (!initialized) Initialize(GetComponentInParent<FinnController>(), defaultDuration);
        }

        public void Initialize(FinnController shieldOwner, float shieldDuration)
        {
            owner = shieldOwner;
            Duration = Mathf.Max(0.25f, shieldDuration);
            expiresAt = Time.time + Duration;
            initialized = true;
            expired = false;
            expiringTriggered = false;
            if (animator != null) animator.SetBool("Expiring", false);
            Destroy(gameObject, Duration);
        }

        void Update()
        {
            if (expired) return;
            if (!expiringTriggered && Remaining <= 0.65f)
            {
                expiringTriggered = true;
                if (animator != null) animator.SetBool("Expiring", true);
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (!IsActive || Level01Game.Instance == null || !Level01Game.Instance.IsPlaying) return;
            var projectile = other.GetComponent<EnemyProjectile>();
            if (projectile != null && !projectile.IsImpacted)
            {
                projectile.BlockByShield();
                TriggerBlock();
            }
        }

        public void TriggerBlock()
        {
            if (!IsActive) return;
            if (animator != null) animator.SetTrigger("Block");
            else OnShieldBlockEvent();
        }

        // Animation Event hooks (ready for AudioClips in Slide 7 workflow).
        public void OnShieldSummonEvent()
        {
            if (audioSource != null && summonClip != null) audioSource.PlayOneShot(summonClip);
        }

        public void OnShieldBlockEvent()
        {
            if (audioSource != null && blockClip != null) audioSource.PlayOneShot(blockClip);
        }

        void OnDestroy()
        {
            expired = true;
            if (owner != null) owner.NotifyShieldEnded(this);
        }
    }
}
