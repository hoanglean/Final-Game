using System.Collections;
using UnityEngine;

namespace OooAdventure
{
    public class ArenaSignatureSkill : MonoBehaviour
    {
        public enum Skill { ReactorBeam, PhantomBlades }
        public Skill skill;
        public EnemyController caster;
        public Material effectMaterial;
        [SerializeField] AudioClip signatureSound;
        public float left = -11.8f, right = 11.8f;

        readonly LineRenderer[] strokes = new LineRenderer[3];
        BossArenaGame arena;
        AnimationAudio signatureAudio;
        bool CombatActive => caster && !caster.IsDead && arena.player && !arena.player.IsDead;

        IEnumerator Start()
        {
            arena = GetComponent<BossArenaGame>();
            if (caster && caster.animator) signatureAudio = caster.animator.GetComponent<AnimationAudio>();
            for (int i = 0; i < strokes.Length; i++)
            {
                var part = new GameObject("Skill Stroke " + (i + 1));
                part.transform.SetParent(transform, false);
                var line = part.AddComponent<LineRenderer>();
                line.useWorldSpace = true;
                line.sharedMaterial = effectMaterial;
                line.sortingLayerName = "Entities";
                line.sortingOrder = 8 + i;
                line.numCapVertices = 2;
                line.enabled = false;
                strokes[i] = line;
            }

            yield return new WaitForSeconds(2.6f);
            while (CombatActive)
            {
                if (!arena.IsPlaying || !caster.Active)
                {
                    yield return null;
                    continue;
                }
                bool phaseTwo = caster.Health * 2 <= caster.maxHealth;
                int pulses = phaseTwo ? 2 : 1;
                for (int i = 0; i < pulses && CombatActive; i++)
                    yield return Cast();
                yield return new WaitForSeconds(phaseTwo ? 2.5f : 3.5f);
            }
        }

        void Draw(int index, float width, Color color, params Vector3[] points)
        {
            var line = strokes[index];
            line.enabled = true;
            line.startWidth = line.endWidth = width;
            line.startColor = line.endColor = color;
            line.positionCount = points.Length;
            line.SetPositions(points);
        }

        void Clear()
        {
            foreach (var line in strokes)
                if (line) line.enabled = false;
        }

        void OnDisable() => Clear();

        IEnumerator Cast()
        {
            bool beam = skill == Skill.ReactorBeam;
            float x = Mathf.Clamp(arena.player.transform.position.x, left + 1, right - 1);
            var color = beam ? new Color(1, .46f, .05f) : new Color(.78f, .22f, 1);
            caster.animator.SetTrigger("Shoot");
            arena.Notify(beam ? "LÒ PHẢN ỨNG • Nhảy qua tia quét!" : "VẾT NỨT BÓNG TỐI • Rời khỏi dấu ấn!", 1.2f);

            for (float t = 0; t < .9f && CombatActive; t += Time.deltaTime)
            {
                float width = .025f + .035f * Mathf.Abs(Mathf.Sin(t * 14));
                if (beam)
                    Draw(0, width, color, new Vector3(left, .52f), new Vector3(right, .52f));
                else
                    Draw(0, width, color, new Vector3(x - 1.05f, .05f), new Vector3(x, .5f),
                        new Vector3(x + 1.05f, .05f), new Vector3(x, -.12f), new Vector3(x - 1.05f, .05f));
                yield return null;
            }

            if (CombatActive && arena.IsPlaying && signatureAudio) signatureAudio.PlayAnimationSound(signatureSound);
            bool hit = false;
            for (float t = 0; t < .26f && CombatActive; t += Time.deltaTime)
            {
                var bounds = beam ? DrawBeam(color) : DrawBlades(x, t, color);
                if (!hit && arena.IsPlaying && bounds.Intersects(arena.player.BodyCollider.bounds))
                {
                    arena.player.TakeDamage(beam ? 19 : 22, new Vector2(x, 0));
                    hit = true;
                }
                yield return null;
            }
            Clear();
        }

        Bounds DrawBeam(Color color)
        {
            var start = new Vector3(left, .52f);
            var end = new Vector3(right, .52f);
            Draw(0, .34f, color, start, end);
            Draw(1, .11f, Color.white, start, end);
            return new Bounds((start + end) / 2, new Vector3(right - left, .34f, 2));
        }

        Bounds DrawBlades(float x, float elapsed, Color color)
        {
            float height = Mathf.Lerp(.45f, 3.3f, Mathf.Min(1, elapsed * 16));
            Draw(0, .2f, color, new Vector3(x - 1, 0), new Vector3(x - .35f, height * .55f), new Vector3(x + .7f, height));
            Draw(1, .17f, color, new Vector3(x + 1, 0), new Vector3(x + .3f, height * .55f), new Vector3(x - .7f, height));
            Draw(2, .07f, Color.white, new Vector3(x, 0), new Vector3(x + .15f, height * .55f), new Vector3(x, height));
            return new Bounds(new Vector3(x, height / 2), new Vector3(2, height, 2));
        }
    }
}
