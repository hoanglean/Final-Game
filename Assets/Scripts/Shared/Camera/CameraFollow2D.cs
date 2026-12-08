using UnityEngine;
using UnityEngine.Tilemaps;

namespace OooAdventure
{
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        public Transform target;
        public float left = -5, right = 115, bottom = -2, top = 12;
        public bool fitWholeArena;
        public float arenaPadding = .5f;

        const float VerticalFraming = .70f;
        Camera view;
        Vector3 velocity;
        float baseHalfHeight, zoomVelocity;
        float? lastFloor;

        void Awake() => ReadCamera();

        void ReadCamera()
        {
            view = GetComponent<Camera>();
            baseHalfHeight = view.orthographicSize;
        }

        void LateUpdate()
        {
            if (fitWholeArena)
            {
                FrameArena();
                return;
            }
            if (target) Follow(false);
        }

        void Follow(bool instant)
        {
            var game = Level01Game.Instance;
            if (game && game.ground)
                UpdateFloor(game.ground);

            float feet = target.position.y;
            float floor = Mathf.Min(lastFloor ?? feet, feet);
            float head = feet + 1.15f;
            // Tall jumps may need extra space to show Finn and the ground together.
            float halfHeight = Mathf.Max(baseHalfHeight, (head - floor) / (2 * VerticalFraming));
            if (instant || view.orthographicSize < halfHeight)
            {
                view.orthographicSize = halfHeight;
                zoomVelocity = 0;
            }
            else
            {
                view.orthographicSize = Mathf.SmoothDamp(view.orthographicSize, halfHeight,
                    ref zoomVelocity, .22f, Mathf.Infinity, Time.unscaledDeltaTime);
            }

            halfHeight = view.orthographicSize;
            float halfWidth = halfHeight * view.aspect;
            float x = ClampViewCenter(target.position.x + 2, left, right, halfWidth);
            float lowestCenter = head - halfHeight * VerticalFraming;
            float highestCenter = floor + halfHeight * VerticalFraming;
            float y = Mathf.Clamp(floor + 1.85f, lowestCenter, highestCenter);
            var goal = new Vector3(x, ClampViewCenter(y, bottom, top, halfHeight), -10);
            var position = instant ? goal : Vector3.SmoothDamp(transform.position, goal,
                ref velocity, .16f, Mathf.Infinity, Time.unscaledDeltaTime);

            position.x = ClampViewCenter(position.x, left, right, halfWidth);
            position.y = ClampViewCenter(Mathf.Clamp(position.y, lowestCenter, highestCenter),
                bottom, top, halfHeight);
            transform.position = position;
        }

        void UpdateFloor(Tilemap ground)
        {
            // The ground is filled from the base up. Skip detached balconies and platforms.
            var cell = ground.WorldToCell(target.position);
            var bounds = ground.cellBounds;
            cell.y = bounds.yMin;
            if (!ground.HasTile(cell)) return;

            while (cell.y < bounds.yMax && ground.HasTile(cell))
                cell.y++;
            lastFloor = ground.CellToWorld(cell).y;
        }

        static float ClampViewCenter(float desired, float min, float max, float halfSize)
        {
            return max - min <= halfSize * 2
                ? (min + max) * .5f
                : Mathf.Clamp(desired, min + halfSize, max - halfSize);
        }

        void FrameArena()
        {
            view.orthographicSize = Mathf.Max((top - bottom) * .5f, (right - left) * .5f / view.aspect) + arenaPadding;
            transform.position = new Vector3((left + right) * .5f, (bottom + top) * .5f, -10);
        }

        public void Snap()
        {
            if (!view) ReadCamera();
            if (fitWholeArena)
            {
                FrameArena();
                return;
            }
            if (!target) return;
            velocity = Vector3.zero;
            lastFloor = null;
            Follow(true);
        }
    }
}
