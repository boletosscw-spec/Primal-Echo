using System.Collections.Generic;
using UnityEngine;

namespace PrimalEcho
{
    // Pensamientos de Kael y pistas: al cruzar la zona por primera vez aparece un texto
    // arriba al centro de la pantalla. Si llegan varios seguidos, se muestran en orden.
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class NarracionZona : MonoBehaviour
    {
        [SerializeField, TextArea] private string texto = "";
        [SerializeField, Min(1f)] private float duracion = 4.5f;
        private bool usada;

        private static readonly Queue<(string texto, float dur, float x, float cuando)> cola = new Queue<(string, float, float, float)>();
        private static NarracionZona pantalla;     // la zona que dibuja (la primera que se activó)
        private static HoloText actual;
        private static float hasta, inicio;

        public void Configure(string value, float seconds) { texto = value; duracion = seconds; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reiniciar() { cola.Clear(); pantalla = null; actual = null; hasta = 0f; }

        private void Awake() => GetComponent<BoxCollider2D>().isTrigger = true;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (usada || other.GetComponentInParent<PlayerController>() == null) return;
            usada = true;
            cola.Enqueue((texto, duracion, transform.position.x, Time.time));
            if (pantalla == null) pantalla = this;
        }

        private void OnDestroy() { if (pantalla == this) pantalla = null; }

        private void Update()
        {
            if (pantalla == null) pantalla = this;
            if (pantalla != this) return;
            if (LevelGoal.Completado) { cola.Clear(); actual = null; Textos.Soltar(Turno); return; }
            // Espera su turno: si hay un diálogo, un aviso o lo que sea en pantalla, el pensamiento aguarda
            if (actual != null && Time.time < hasta + 0.4f && !Textos.Tomar(Turno))
            {
                hasta += Time.deltaTime; inicio += Time.deltaTime;
                return;
            }
            // Un pensamiento que esperó mucho ya no tiene sentido (p. ej. "más espinas" cuando ya estás en la base): se descarta
            var kael = GameObject.FindGameObjectWithTag("Player");
            while (cola.Count > 0)
            {
                var p = cola.Peek();
                bool lejos = kael != null && Mathf.Abs(kael.transform.position.x - p.x) > 18f;
                if (lejos || Time.time - p.cuando > 12f) cola.Dequeue(); else break;
            }
            if (Time.time >= hasta + 0.4f && cola.Count > 0 && Textos.Tomar(Turno))
            {
                var (t, d, _, _) = cola.Dequeue();
                actual = new HoloText(t, 240);
                inicio = Time.time; hasta = Time.time + Mathf.Max(d, Textos.TiempoLectura(t));
            }
            if (Time.time >= hasta + 0.4f && actual != null) { actual = null; Textos.Soltar(Turno); }
        }

        private static readonly object Turno = new object();

        private void OnGUI()
        {
            HudEstilo.EmpezarGUI(); // dibuja dentro de la imagen del juego (sin las franjas negras)
            if (pantalla != this || actual == null || Event.current.type != EventType.Repaint || Time.timeScale <= 0f) return;
            if (Textos.Bloqueado) return;
            float a = Mathf.Clamp01((Time.time - inicio) / 0.35f) * Mathf.Clamp01((hasta + 0.4f - Time.time) / 0.4f);
            int ui = HoloText.Scale;
            float w = actual.Width(ui);
            actual.Draw((HudEstilo.AnchoPantalla - w) / 2f, HudEstilo.AltoPantalla * 0.13f, ui, a, HoloText.Green);
        }
    }
}
