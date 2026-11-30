using UnityEngine;

namespace PrimalEcho
{
    public sealed class RestosEnemigo : MonoBehaviour
    {
        private SpriteRenderer target;
        private Sprite[] frames;
        private float duration, fps, time, groundY, fall, hold;

        public void Init(SpriteRenderer renderer, Sprite[] sprites, float framesPerSecond, float ground, float holdSeconds = 1.5f)
        {
            target = renderer;
            frames = sprites;
            fps = framesPerSecond;
            groundY = ground;
            hold = holdSeconds;
            duration = sprites.Length / framesPerSecond;
        }

        private void Update()
        {
            if (target == null) { Destroy(gameObject); return; }
            time += Time.deltaTime;
            target.sprite = frames[Mathf.Min((int)(time * fps), frames.Length - 1)];
            Vector3 p = transform.position;
            if (p.y > groundY)
            {
                fall += 30f * Time.deltaTime;
                p.y = Mathf.Max(groundY, p.y - fall * Time.deltaTime);
                transform.position = p;
            }
            float rest = time - duration - hold;
            if (rest <= 0f) return;
            Color c = target.color;
            c.a = 1f - rest / 0.6f;
            target.color = c;
            if (rest >= 0.6f) Destroy(gameObject);
        }
    }
}
