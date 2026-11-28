using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PrimalEcho
{
    // Farola-checkpoint: al tocarla se enciende y guarda el punto de reaparición.
    [RequireComponent(typeof(Collider2D))]
    public sealed class JungleCheckpoint : MonoBehaviour
    {
        [SerializeField] private string label = "Checkpoint";
        [SerializeField] private Light2D lamp;
        [SerializeField] private Color offColor = new Color(0.45f, 0.55f, 0.6f);
        [SerializeField] private Color onColor = new Color(1f, 0.82f, 0.45f);
        [SerializeField] private float offIntensity = 0.35f, onIntensity = 1.6f;

        public void Configure(string checkpointLabel, Light2D light)
        {
            label = checkpointLabel;
            lamp = light;
        }

        private void Awake() => SetLit(false);

        public string Label => label;

        /// <summary>Enciende esta farola (y apaga las demás) sin sonido: se usa al continuar la partida aquí.</summary>
        public void Encender()
        {
            foreach (var cp in FindObjectsByType<JungleCheckpoint>(FindObjectsSortMode.None)) cp.SetLit(cp == this);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            var respawn = other.GetComponentInParent<KaelRespawn>();
            if (respawn == null) return;
            bool nueva = !encendida;
            if (nueva) Sonidos.Play("checkpoint", 0.55f, 1f, transform.position, 0f);
            respawn.SetCheckpoint(transform.position, label);
            foreach (var cp in FindObjectsByType<JungleCheckpoint>(FindObjectsSortMode.None)) cp.SetLit(cp == this);
            if (nueva) SincronizacionPartida.RegistrarCheckpoint(label);
        }

        private bool encendida;

        private void SetLit(bool on)
        {
            encendida = on;
            if (lamp == null) return;
            lamp.color = on ? onColor : offColor;
            lamp.intensity = on ? onIntensity : offIntensity;
        }
    }
}
