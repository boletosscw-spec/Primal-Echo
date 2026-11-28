using System.Collections;
using UnityEngine;

namespace PrimalEcho
{
    // Piedra que tiembla al pisarla, cae y reaparece.
    // Es de un solo sentido: se atraviesa desde abajo. Antes era un bloque sólido y, al reaparecer,
    // hacía de techo sobre el foso: el hongo de abajo estrellaba a Kael contra ella y ya no podía salir.
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class CrumbleBlock : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float shakeSeconds = 0.45f;
        [SerializeField, Min(0.5f)] private float respawnSeconds = 2.5f;
        [SerializeField] private Transform visual;
        private BoxCollider2D box;
        private SpriteRenderer[] renderers;
        private Vector3 rest;
        private bool busy;

        public void Configure(Transform v) => visual = v;

        private void Awake()
        {
            box = GetComponent<BoxCollider2D>();
            renderers = GetComponentsInChildren<SpriteRenderer>(true);
            if (visual != null) rest = visual.localPosition;

            // Solo sólida por arriba
            box.usedByEffector = true;
            var effector = GetComponent<PlatformEffector2D>();
            if (effector == null) effector = gameObject.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.surfaceArc = 170f;
        }

        private void OnCollisionEnter2D(Collision2D c) => TryStart(c.collider);
        private void OnCollisionStay2D(Collision2D c) => TryStart(c.collider);

        private void TryStart(Collider2D other)
        {
            if (busy || other.GetComponentInParent<PlayerController>() == null) return;
            if (other.bounds.min.y < box.bounds.max.y - 0.12f) return; // solo si Kael está encima
            StartCoroutine(Crumble());
        }

        private IEnumerator Crumble()
        {
            busy = true;
            float end = Time.time + shakeSeconds;
            while (Time.time < end)
            {
                if (visual != null) visual.localPosition = rest + (Vector3)(Random.insideUnitCircle * 0.05f);
                yield return null;
            }
            if (visual != null) visual.localPosition = rest;
            Set(false);
            yield return new WaitForSeconds(respawnSeconds);
            // No reaparece mientras Kael esté dentro o justo debajo (no lo encierra ni lo empuja)
            var player = GameObject.FindGameObjectWithTag("Player");
            var playerBody = player != null ? player.GetComponent<Collider2D>() : null;
            while (playerBody != null && Overlaps(playerBody.bounds))
                yield return new WaitForSeconds(0.2f);
            Set(true);
            busy = false;
        }

        private bool Overlaps(Bounds kael)
        {
            // (los bounds de un collider apagado vienen vacíos: se calculan a mano)
            Vector3 scale = transform.lossyScale;
            var zone = new Bounds(transform.TransformPoint(box.offset),
                                  new Vector3(box.size.x * Mathf.Abs(scale.x), box.size.y * Mathf.Abs(scale.y), 1f));
            zone.Expand(new Vector3(0.2f, 0.4f, 10f));
            return zone.Intersects(kael);
        }

        private void Set(bool solid)
        {
            box.enabled = solid;
            foreach (var r in renderers) r.enabled = solid;
        }
    }
}
