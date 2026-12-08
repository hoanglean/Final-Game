using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OooAdventure
{
    public class JakeSkillHud : MonoBehaviour
    {
        public FinnController player;
        public GameObject shieldSlot;
        public Image shieldFill;
        public TMP_Text shieldStatusText;
        public GameObject bridgeSlot;
        public Image bridgeFill;
        public TMP_Text bridgeStatusText;

        static readonly Color ReadyColor = new Color(1f, 0.78f, 0.28f, 1f);
        static readonly Color ActiveColor = new Color(1f, 0.92f, 0.45f, 1f);
        static readonly Color CooldownColor = new Color(0.45f, 0.58f, 0.72f, 0.95f);

        void Update()
        {
            if (player == null && Level01Game.Instance != null) player = Level01Game.Instance.player;
            if (player == null) return;

            if (shieldSlot != null && !shieldSlot.activeSelf) shieldSlot.SetActive(true);
            if (shieldFill != null)
            {
                shieldFill.fillAmount = player.ShieldFillAmount;
                shieldFill.color = player.HasActiveShield ? ActiveColor
                    : (player.ShieldCooldownRemaining > 0f ? CooldownColor : ReadyColor);
            }
            if (shieldStatusText != null)
            {
                shieldStatusText.text = player.HasActiveShield
                    ? $"{player.ShieldRemaining:0.0}s"
                    : (player.ShieldCooldownRemaining > 0f ? $"Hồi {player.ShieldCooldownRemaining:0.0}s" : "Sẵn sàng");
            }

            bool showBridge = player.CanUseJakeBridge;
            if (bridgeSlot != null && bridgeSlot.activeSelf != showBridge) bridgeSlot.SetActive(showBridge);
            if (!showBridge) return;

            if (bridgeFill != null)
            {
                bridgeFill.fillAmount = player.BridgeFillAmount;
                bridgeFill.color = player.HasActiveTempBridge ? ActiveColor
                    : (player.BridgeCooldownRemaining > 0f ? CooldownColor : ReadyColor);
            }
            if (bridgeStatusText != null)
            {
                bridgeStatusText.text = player.HasActiveTempBridge
                    ? $"{player.TempBridgeRemaining:0.0}s"
                    : (player.BridgeCooldownRemaining > 0f ? $"Hồi {player.BridgeCooldownRemaining:0.0}s" : "Sẵn sàng");
            }
        }
    }
}
