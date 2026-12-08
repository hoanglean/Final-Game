using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OooAdventure
{
    public sealed class HomeMenu : MonoBehaviour
    {
        public const string SceneName = "Home";
        public const string ForestScene = "Level01_FrozenForest";
        public const string BossScene = "Boss01_FrostGuardian";

        public static string[] ChapterOneScenes { get; } =
        {
            ForestScene, "Level02_FrozenForest", "Level03_FrozenForest",
            "Level04_IceCave", "Level05_IceCave", "Level06_IceCave",
            "Level07_IceCastle", "Level08_IceCastle", "Level09_IceCastle"
        };
        public static readonly string[][] Chapters = {
            ChapterOneScenes,
            new[]{"C2_01_CityGate","C2_02_CityGate","C2_03_CityGate","C2_04_Factory","C2_05_Factory","C2_06_Factory","C2_07_ControlRoom","C2_08_ControlRoom","C2_09_ControlRoom"},
            new[]{"C3_01_Village","C3_02_Village","C3_03_Village","C3_04_Stronghold","C3_05_Stronghold","C3_06_Stronghold","C3_07_ThroneHall","C3_08_ThroneHall","C3_09_ThroneHall"}
        };
        public static readonly string[] BossScenes={BossScene,"Boss02_MechaBoss","Boss03_DarkKnight"};

        [SerializeField] GameObject mainPanel, guidePanel, chapterPanel;
        [SerializeField] GameObject[] levelPanels;

        GameObject currentPanel, areaPanel, selectedChapter;
        Button[] areaLevels;
        TMP_Text areaHeading, areaSubtitle;

        [System.Serializable]
        struct LevelIcon
        {
            public Sprite normal, highlighted, pressed, locked;
        }
        [SerializeField] LevelIcon[] levelIcons;
        bool loading;

        void Start()
        {
            areaPanel = Instantiate(levelPanels[0], levelPanels[0].transform.parent);
            areaPanel.name = "Area Level Panel";
            areaPanel.SetActive(false);
            areaHeading = areaPanel.transform.Find("Heading").GetComponent<TMP_Text>();
            areaSubtitle = areaPanel.transform.Find("Subtitle").GetComponent<TMP_Text>();
            areaLevels = areaPanel.GetComponentsInChildren<Button>(true)
                .Where(button => button.name != "Back")
                .OrderBy(button => ((RectTransform)button.transform).anchoredPosition.x)
                .ToArray();

            for (int i = 0; i < areaLevels.Length; i++)
                areaLevels[i].name = "LV " + (i + 1);

            foreach (var chapter in levelPanels)
            {
                int chapterIndex=System.Array.IndexOf(levelPanels,chapter);
                var levels=Chapters[chapterIndex];
                var unavailable = chapter.transform.Find("Unavailable");
                if (unavailable) unavailable.gameObject.SetActive(false);
                string bossScene=BossScenes[chapterIndex];
                foreach (var area in chapter.GetComponentsInChildren<Button>(true))
                {
                    if (area.name == "Back") continue;
                    area.onClick = new Button.ButtonClickedEvent();
                    switch (area.name)
                    {
                        case "Frost Guardian":
                        case "Mecha Boss":
                        case "Hiệp Sĩ Bóng Tối":
                            area.interactable = Application.CanStreamedLevelBeLoaded(bossScene);
                            area.onClick.AddListener(()=>Load(bossScene));
                            break;
                        default:
                            area.interactable = true;
                            int startIndex = area.name switch {
                                "Rừng Băng" or "Cổng Thành" or "Làng Hoang" => 0,
                                "Hang Băng" or "Nhà Máy" or "Thành Trì" => 3,
                                "Lâu Đài Băng" or "Phòng Điều Khiển" or "Sảnh Ngai" => 6, _ => -1 };
                            area.onClick.AddListener(() => ShowArea(chapter, area, levels,startIndex));
                            break;
                    }
                }
            }

            ShowMain();
        }

        void ShowArea(GameObject chapter, Button area, string[] levels,int startIndex)
        {
            selectedChapter = chapter;
            areaHeading.text = area.name;
            const int levelCount = 3;
            areaSubtitle.text = startIndex >= 0 && Application.CanStreamedLevelBeLoaded(levels[startIndex])
                ? "Chọn cấp độ" : "Các cấp độ đang phát triển";
            for (int i = 0; i < areaLevels.Length; i++)
            {
                var level = areaLevels[i];
                bool visible = i < levelCount;
                level.gameObject.SetActive(visible);
                if (!visible) continue;

                float x = (i - (levelCount - 1) / 2f) * 200f;
                var levelRect = (RectTransform)level.transform;
                levelRect.anchoredPosition = new Vector2(x, levelRect.anchoredPosition.y);
                string scene = startIndex >= 0 ? levels[startIndex + i] : null;
                bool playable = scene != null && Application.CanStreamedLevelBeLoaded(scene);
                level.interactable = playable;
                level.onClick = new Button.ButtonClickedEvent();
                if (playable) level.onClick.AddListener(() => Load(scene));
                var icon = levelIcons[i];
                level.image.sprite = playable ? icon.normal : icon.locked;
                level.spriteState = new SpriteState
                {
                    highlightedSprite = icon.highlighted,
                    selectedSprite = icon.highlighted,
                    pressedSprite = icon.pressed,
                    disabledSprite = icon.locked
                };
            }
            Show(areaPanel);
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Back();
        }

        public void ShowMain() => Show(mainPanel);
        public void ShowGuide() => Show(guidePanel);
        public void ShowChapters() => Show(chapterPanel);

        public void ShowChapter(int index)
        {
            if (index >= 0 && index < levelPanels.Length) Show(levelPanels[index]);
        }

        public void Back()
        {
            if (currentPanel == null || currentPanel == mainPanel || loading) return;
            if (currentPanel == guidePanel || currentPanel == chapterPanel) ShowMain();
            else if (currentPanel == areaPanel) Show(selectedChapter);
            else ShowChapters();
        }

        public void Play() => Load(ForestScene);
        public void PlayBoss() => Load(BossScene);

        void Show(GameObject next)
        {
            if (loading || next == null) return;
            if (currentPanel != null) currentPanel.SetActive(false);
            currentPanel = next;
            currentPanel.SetActive(true);
            if (EventSystem.current != null)
            {
                var first = next.GetComponentsInChildren<Button>().FirstOrDefault(button => button.IsInteractable());
                EventSystem.current.SetSelectedGameObject(first != null ? first.gameObject : null);
            }
        }

        void Load(string scene)
        {
            if (loading || !Application.CanStreamedLevelBeLoaded(scene)) return;
            loading = true;
            Time.timeScale = 1;
            SceneManager.LoadScene(scene);
        }
    }
}

