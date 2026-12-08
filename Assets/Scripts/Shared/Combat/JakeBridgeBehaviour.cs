using UnityEngine;

namespace OooAdventure
{
    [RequireComponent(typeof(BoxCollider2D), typeof(Rigidbody2D), typeof(Animator))]
    public class JakeBridgeBehaviour : MonoBehaviour
    {
        public BoxCollider2D surfaceCollider;
        public Transform visualRoot;
        public SpriteRenderer bridgeRenderer;
        public SpriteRenderer endCharacter;
        public Animator animator;
        public AudioSource audioSource;
        public AudioClip buildClip;
        public float spanWidth = 3f;
        public int direction = 1;
        public float lifetime;

        public float Lifetime { get; private set; }
        public float Remaining => Lifetime > 0f ? Mathf.Max(0f, expiresAt - Time.time) : 0f;
        public bool IsTemporary => Lifetime > 0f;
        public bool CanRequestRetraction => !despawning;

        const float ExpiryAnimation = .85f;
        const float RetractionStart = .62f;
        const float DespawnClipLength = .8933333f;
        const float ShoreClearance = .45f;

        float expiresAt;
        bool configured;
        bool despawning;
        bool passedOverDeck;

        void Awake()
        {
            if (surfaceCollider == null) surfaceCollider = GetComponent<BoxCollider2D>();
            if (animator == null) animator = GetComponent<Animator>();
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (visualRoot == null) visualRoot = transform.Find("Visual");
            if (bridgeRenderer == null && visualRoot != null) bridgeRenderer = visualRoot.GetComponentInChildren<SpriteRenderer>();
        }

        void Start()
        {
            if (!configured) ConfigureSpan(spanWidth, direction, lifetime);
        }

        public void ConfigureSpan(float width, int buildDirection = 1, float tempLifetime = 0f)
        {
            spanWidth = Mathf.Max(1f, width);
            direction = buildDirection >= 0 ? 1 : -1;
            Lifetime = Mathf.Max(0f, tempLifetime);
            configured = true;
            despawning = false;
            passedOverDeck = false;
            ApplyGeometry();
            if (Lifetime > 0f) expiresAt = Time.time + Lifetime;
        }

        void ApplyGeometry()
        {
            if (surfaceCollider != null)
            {
                surfaceCollider.size = new Vector2(spanWidth, 0.36f);
                surfaceCollider.offset = new Vector2(direction * spanWidth * 0.5f, -0.18f);
            }
            if (bridgeRenderer != null)
            {
                bridgeRenderer.drawMode = SpriteDrawMode.Tiled;
                float height = bridgeRenderer.size.y > 0.05f ? bridgeRenderer.size.y : 1f;
                bridgeRenderer.size = new Vector2(spanWidth, height);
                var pos = bridgeRenderer.transform.localPosition;
                pos.x = direction * spanWidth * 0.5f;
                bridgeRenderer.transform.localPosition = pos;
                bridgeRenderer.flipX = direction < 0;
            }
            if (endCharacter != null)
            {
                var pos = endCharacter.transform.localPosition;
                pos.x = direction * (spanWidth - .25f);
                endCharacter.transform.localPosition = pos;
                endCharacter.flipX = direction < 0;
            }
        }

        void Update()
        {
            if (IsTemporary && Remaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            if (despawning) return;

            var game = Level01Game.Instance;
            var player = game && game.IsPlaying ? game.player : null;
            if (player && HasCrossed(player))
            {
                StartRetraction();
            }
            else if (IsTemporary && Remaining <= ExpiryAnimation)
            {
                despawning = true;
                if (animator != null) animator.SetTrigger("Despawn");
            }
        }

        public bool RequestRetraction()
        {
            if (!CanRequestRetraction) return false;
            StartRetraction();
            return true;
        }

        public bool IsPlayerOverDeck(FinnController player)
        {
            if (!player.BodyCollider || player.IsDead) return false;
            var body = player.BodyCollider.bounds;
            float start = transform.position.x;
            float end = start + spanWidth * direction;
            return body.max.x > Mathf.Min(start, end) && body.min.x < Mathf.Max(start, end) &&
                body.min.y >= transform.position.y - .12f;
        }

        void StartRetraction()
        {
            despawning = true;
            if (surfaceCollider) surfaceCollider.enabled = false;
            if (animator != null) animator.Play("Despawn", 0, RetractionStart / DespawnClipLength);

            float retractTime = ExpiryAnimation - RetractionStart;
            if (IsTemporary) expiresAt = Mathf.Min(expiresAt, Time.time + retractTime);
            Destroy(gameObject, retractTime);
        }

        bool HasCrossed(FinnController player)
        {
            if (!surfaceCollider || !surfaceCollider.enabled || !player.BodyCollider || player.IsDead) return false;

            var deck = surfaceCollider.bounds;
            var body = player.BodyCollider.bounds;
            float heel = direction > 0 ? body.min.x : body.max.x;
            float farEdge = direction > 0 ? deck.max.x : deck.min.x;
            if (body.center.x > deck.min.x && body.center.x < deck.max.x &&
                body.min.y >= deck.max.y - .12f)
                passedOverDeck = true;

            return passedOverDeck && player.Grounded && direction * (heel - farEdge) >= ShoreClearance;
        }

        // Animation Event hook (ready for 3D AudioClip in Slide 7 workflow).
        public void OnBridgeBuildEvent()
        {
            if (audioSource != null && buildClip != null) audioSource.PlayOneShot(buildClip);
        }
    }
}
