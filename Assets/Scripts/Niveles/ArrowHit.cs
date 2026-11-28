using UnityEngine;

namespace PrimalEcho
{
    // Hace que la flecha dañe enemigos (robots, avispas, plantas) y se destruya al impactar.
    public sealed class ArrowHit : MonoBehaviour
    {
        private Vector2 dir;
        private int damage = 2;
        private bool done;
        private int perforaciones;   // plasma: cuántos enemigos más puede atravesar
        private readonly System.Collections.Generic.HashSet<EnemyHealth> golpeados = new System.Collections.Generic.HashSet<EnemyHealth>();

        public void Init(Vector2 direction, int dmg) { dir = direction; damage = dmg; }
        /// <summary>Flecha de plasma: atraviesa a los primeros enemigos (no se detiene en sus cuerpos).</summary>
        public void Perforar(int enemigos) { perforaciones = Mathf.Max(0, enemigos - 1); EsPlasma = true; }
        public bool EsPlasma { get; private set; }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (done || other.GetComponentInParent<PlayerController>() != null) return;
            var enemy = other.GetComponentInParent<EnemyHealth>();
            if (enemy == null || golpeados.Contains(enemy)) return;
            golpeados.Add(enemy);
            KaelVFX.Impact(other.ClosestPoint(transform.position), enemy);
            Sonidos.Play("flecha_impacto", 0.55f, 1f, transform.position);
            enemy.Hit(damage, dir * 2f);
            if (perforaciones > 0) { perforaciones--; return; }   // el plasma sigue de largo
            done = true;
            Destroy(gameObject);
        }
    }
}
