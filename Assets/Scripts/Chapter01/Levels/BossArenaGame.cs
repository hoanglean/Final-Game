using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace OooAdventure
{
    public class BossArenaGame : Level01Game
    {
        public FrostBossController boss;
        public EnemyController chapterBoss;
        public string chapterBossName, skillHint;
        public int chapterNumber=1;
        int shownHealth=-1;
        public Image bossHealthFill;
        public TMP_Text bossHealthText, bossPhaseText;
        [SerializeField] GameObject endingDialoguePanel;
        [SerializeField] Button endingDialogueContinue;

        protected override void Start()
        {
            base.Start();
            if(chapterBoss)chapterBoss.onDefeated.AddListener(BossDefeated);
            if (endingDialoguePanel && endingDialogueContinue)
                endingDialogueContinue.onClick.AddListener(CloseEndingDialogue);
            Notify(chapterBoss?skillHint:"Né vùng đỏ • Nhảy qua đòn lao • Áp sát và nhấn Enter để đánh", 6);
        }
        void LateUpdate(){if(chapterBoss && chapterBoss.Health!=shownHealth)RefreshHud();}

        public override void RefreshHud()
        {
            base.RefreshHud();
            if(chapterNumber>1){
                objectiveText.text="Đánh bại "+chapterBossName;
                if(!chapterBoss)return;
                shownHealth=chapterBoss.Health;
                bossHealthFill.fillAmount=(float)shownHealth/chapterBoss.maxHealth;
                bossHealthText.text=shownHealth+" / "+chapterBoss.maxHealth;
                bossPhaseText.text=shownHealth==0?"ĐÃ ĐÁNH BẠI":shownHealth*2<=chapterBoss.maxHealth?"GIAI ĐOẠN 2":"GIAI ĐOẠN 1";
                return;
            }
            objectiveText.text = "Đánh bại Kẻ Giữ Băng";
            if (boss == null || bossHealthFill == null) return;
            bossHealthFill.fillAmount = (float)boss.Health / boss.maxHealth;
            bossHealthText.text = boss.Health + " / " + boss.maxHealth;
            bossPhaseText.text = boss.IsDead ? "ĐÃ ĐÁNH BẠI" : "GIAI ĐOẠN " + boss.Phase;
            bossHealthFill.color = boss.Phase == 2 ? new Color(.9f,.35f,.65f) : new Color(.3f,.85f,1);
        }

        public void BossDefeated()
        {
            foreach (var shot in FindObjectsByType<IceProjectile>(FindObjectsSortMode.None)) Destroy(shot.gameObject);
            foreach (var pillar in FindObjectsByType<IcePillarHazard>(FindObjectsSortMode.None)) Destroy(pillar.gameObject);
            foreach(var shot in FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None)){shot.gameObject.SetActive(false);Destroy(shot.gameObject);}
            RefreshHud();
            StartCoroutine(Victory());
        }

        IEnumerator Victory()
        {
            yield return new WaitForSeconds(1.8f);
            if (!player.IsDead && IsPlaying) ShowPanel(Mode.Won);
        }

        protected override void ShowPanel(Mode mode)
        {
            if (endingDialoguePanel) endingDialoguePanel.SetActive(false);
            base.ShowPanel(mode);
            if (mode == Mode.Paused) return;
            if(chapterNumber>1){
                panelTitle.text=mode==Mode.Dead?"Finn đã gục ngã":"Đã hạ "+chapterBossName+"!";
                panelBody.text=mode==Mode.Dead?skillHint:"Đã hoàn thành Chương "+chapterNumber+".";
                if (mode == Mode.Won && endingDialoguePanel && endingDialogueContinue)
                {
                    resultPanel.SetActive(false);
                    endingDialoguePanel.SetActive(true);
                    endingDialogueContinue.Select();
                }
                return;
            }
            panelTitle.text = mode == Mode.Dead ? "Finn đã gục ngã" : "Đã hạ Kẻ Giữ Băng!";
            panelBody.text = mode == Mode.Dead
                ? "Né vùng đỏ và nhảy qua đòn lao.\nÁp sát khi Kẻ Giữ Băng nghỉ."
                : "Đã hoàn thành Chương 1.";
        }

        void CloseEndingDialogue()
        {
            endingDialoguePanel.SetActive(false);
            resultPanel.SetActive(true);
        }
    }
}
