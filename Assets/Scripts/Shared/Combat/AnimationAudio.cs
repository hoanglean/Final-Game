using UnityEngine;

namespace OooAdventure
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class AnimationAudio : MonoBehaviour
    {
        [SerializeField] AudioClip rangedSound;
        AudioSource source;
        public bool IsRangedAttack { get; set; }

        void Awake() => source = GetComponent<AudioSource>();

        public void PlayAnimationSound(AudioClip clip)
        {
            if (clip) source.PlayOneShot(clip);
        }

        public void PlayAttackSound(AudioClip clip) => PlayAnimationSound(IsRangedAttack && rangedSound ? rangedSound : clip);
    }
}
