using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;
using TMPro;

namespace OooAdventure
{
    public class Level01Game : MonoBehaviour
    {
        public enum Mode { Playing = 1, Paused, Dead, Won }
        public static Level01Game Instance { get; private set; }
        public FinnController player;
        public Image healthFill;
        public TMP_Text healthText, shardText, objectiveText, notificationText, promptText, panelTitle, panelBody;
        [SerializeField] GameObject notificationPanel, promptPanel;
        [SerializeField] AudioSource gameplayAudio;
        [SerializeField] AudioClip gearSound, healingSound, switchSound, victorySound;
        public GameObject overlay, pausePanel, resultPanel;
        public Button resumeButton, homeButton;
        public Button primaryButton, secondaryButton;
        public TMP_Text primaryText, secondaryText;
        public int RequiredShards = 3;
        public string levelTitle, nextScene;
        public bool lastGearFromGuardian;
        public Tilemap ground;
        public TileBase slipperyTile;
        public TileBase conveyorTile;
        public Tilemap conveyorPlatforms;
        public float conveyorSpeed;
        public int Shards { get; private set; }
        public Mode CurrentMode { get; private set; }
        public bool IsPlaying => CurrentMode == Mode.Playing;
        float notificationUntil, promptUntil;
        Sprite retryIcon;
        SpriteState retrySprites;
        void Awake()
        {
            Instance = this; Time.timeScale = 1;
            Physics2D.IgnoreLayerCollision(LayerMask.NameToLayer("Player"), LayerMask.NameToLayer("Enemy"));
            Physics2D.IgnoreLayerCollision(LayerMask.NameToLayer("Enemy"), LayerMask.NameToLayer("Enemy"));
            Physics2D.IgnoreLayerCollision(LayerMask.NameToLayer("PlayerSword"), LayerMask.NameToLayer("Player"));
            Physics2D.IgnoreLayerCollision(LayerMask.NameToLayer("PlayerSword"), LayerMask.NameToLayer("PlayerSword"));
            int shieldLayer = LayerMask.NameToLayer("JakeShield");
            if (shieldLayer >= 0)
            {
                Physics2D.IgnoreLayerCollision(shieldLayer, LayerMask.NameToLayer("Player"));
                Physics2D.IgnoreLayerCollision(shieldLayer, LayerMask.NameToLayer("Ground"));
                Physics2D.IgnoreLayerCollision(shieldLayer, LayerMask.NameToLayer("Pickup"));
                Physics2D.IgnoreLayerCollision(shieldLayer, LayerMask.NameToLayer("PlayerSword"));
                Physics2D.IgnoreLayerCollision(shieldLayer, shieldLayer);
            }
        }
        protected virtual void Start()
        {
            primaryButton.onClick.AddListener(GoHome);
            retryIcon = secondaryButton.image.sprite;
            retrySprites = secondaryButton.spriteState;
            secondaryButton.onClick.AddListener(ContinueOrRestart);
            resumeButton.onClick.AddListener(BeginRun);
            homeButton.interactable = true;
            homeButton.onClick.AddListener(GoHome);
            RefreshHud(); BeginRun();
        }
        void Update()
        {
            var key = Keyboard.current;
            if (key != null && key.escapeKey.wasPressedThisFrame)
            { if (IsPlaying && !player.IsDead) ShowPanel(Mode.Paused); else if (CurrentMode == Mode.Paused) BeginRun(); }
            if (Time.unscaledTime > notificationUntil) SetMessage(notificationText, notificationPanel, "");
            if (Time.unscaledTime > promptUntil) SetMessage(promptText, promptPanel, "");
        }
        public void BeginRun()
        { CurrentMode = Mode.Playing; overlay.SetActive(false); Time.timeScale = 1; }
        public void CollectShard()
        {
            Shards = Mathf.Min(RequiredShards, Shards + 1); RefreshHud(); PlaySound(gearSound);
            Notify(Shards == RequiredShards ? "Đủ 3 bánh răng! Tới cuối màn và nhấn E để mở cổng." : "Đã nhặt được một bánh răng đồng!", 4);
        }
        public virtual void RefreshHud()
        {
            healthFill.fillAmount = (float)player.Health / player.maxHealth;
            healthText.text = player.Health + " / " + player.maxHealth;
            shardText.text = Shards + " / " + RequiredShards;
            objectiveText.text = Shards < RequiredShards ? "Thu thập 3 bánh răng" : "Sửa cổng thời gian  [E]";
        }
        public void Notify(string text, float seconds = 4)
        {
            SetMessage(notificationText, notificationPanel, text);
            notificationUntil = Time.unscaledTime + seconds;
        }
        public void Prompt(string text)
        {
            SetMessage(promptText, promptPanel, text);
            promptUntil = Time.unscaledTime + .1f;
        }
        static void SetMessage(TMP_Text label, GameObject panel, string text)
        {
            if (label.text != text) label.text = text;
            if (panel == null) return;
            bool visible = !string.IsNullOrEmpty(text);
            if (panel.activeSelf != visible) panel.SetActive(visible);
        }
        public void PlayerDied() { StartCoroutine(DeathDelay()); }
        IEnumerator DeathDelay()
        { yield return new WaitForSeconds(1f); ShowPanel(Mode.Dead); }
        public bool TryFinish()
        {
            if (Shards < RequiredShards)
            {
                Notify(lastGearFromGuardian
                    ? "Cần đủ 3 bánh răng. Bánh răng cuối do kẻ giữ cổng canh giữ."
                    : "Cần đủ 3 bánh răng để mở cổng. Kiểm tra lại các lối đi phía trước.", 5);
                return false;
            }
            ShowPanel(Mode.Won); return true;
        }
        public void RestartLevel()
        { Time.timeScale = 1; SceneManager.LoadScene(SceneManager.GetActiveScene().name); }
        bool CanContinue => CurrentMode == Mode.Won && !string.IsNullOrEmpty(nextScene)
            && Application.CanStreamedLevelBeLoaded(nextScene);

        void ContinueOrRestart()
        {
            if (!CanContinue) { RestartLevel(); return; }
            Time.timeScale = 1;
            SceneManager.LoadScene(nextScene);
        }

        public bool IsSlippery(Vector2 feet) => ground != null && slipperyTile != null
            && ground.GetTile(ground.WorldToCell(feet)) == slipperyTile;
        public bool IsOnConveyor(Vector2 feet) => conveyorTile != null &&
            ((ground != null && ground.GetTile(ground.WorldToCell(feet)) == conveyorTile) ||
             (conveyorPlatforms != null && conveyorPlatforms.GetTile(conveyorPlatforms.WorldToCell(feet)) == conveyorTile));

        void GoHome()
        {
            Time.timeScale = 1;
            SceneManager.LoadScene(HomeMenu.SceneName);
        }
        protected virtual void ShowPanel(Mode mode)
        {
            CurrentMode = mode; Time.timeScale = 0; overlay.SetActive(true);
            bool paused = mode == Mode.Paused;
            pausePanel.SetActive(paused);
            resultPanel.SetActive(!paused);
            if (paused) return;
            if (mode == Mode.Won) PlaySound(victorySound);
            secondaryButton.gameObject.SetActive(true);
            bool advance = CanContinue;
            if (retryIcon != null)
            {
                secondaryButton.image.sprite = advance ? resumeButton.image.sprite : retryIcon;
                secondaryButton.spriteState = advance ? resumeButton.spriteState : retrySprites;
            }
            if (mode == Mode.Dead)
            { panelTitle.text = "Đừng bỏ cuộc, Finn!"; panelBody.text = "Chơi lại để bắt đầu màn từ đầu."; }
            else
            {
                panelTitle.text = "Đã mở cổng thời gian!";
                panelBody.text = string.IsNullOrEmpty(levelTitle) ? "Đã thu thập đủ bánh răng." : levelTitle;
            }
        }
        public void PlayHealingSound() => PlaySound(healingSound);
        public void PlaySwitchSound() => PlaySound(switchSound);

        void PlaySound(AudioClip clip)
        {
            if (gameplayAudio && clip) gameplayAudio.PlayOneShot(clip);
        }

        void OnDestroy()
        { if (Instance == this) { Instance = null; Time.timeScale = 1; } }
    }
}
