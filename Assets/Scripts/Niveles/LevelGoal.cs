using UnityEngine;
using UnityEngine.SceneManagement;

namespace PrimalEcho
{
    public class LevelGoal : MonoBehaviour
    {
        [Tooltip("Vacío = se pone solo según la escena (TUTORIAL / NIVEL 1 / NIVEL 2 COMPLETADO)")]
        [SerializeField] private string levelTitle = "";
        [Tooltip("Vacío = muestra el tiempo y los fragmentos del nivel")]
        [SerializeField] private string levelSubtitle = "";

        private bool isCompleted = false;
        /// <summary>Verdadero cuando Kael ya llegó a la meta de este nivel.</summary>
        public static bool Completado { get; private set; }
        private void Awake() => Completado = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reiniciar()
        {
            Completado = false;
            SceneManager.sceneLoaded += (_, __) => Completado = false;
        }
        private float completedAt;
        private string title, subtitle;

        private void OnTriggerEnter2D(Collider2D collision)
        {
            if (isCompleted) return;
            if (collision.GetComponent<PlayerController>() != null || collision.CompareTag("Player") || collision.name == "Player")
            {
                if (TryGetComponent(out NextLevelExit exit) && !exit.CanExit) return;
                isCompleted = true;
                Completado = true;
                completedAt = Time.unscaledTime;
                title = BuildTitle();
                subtitle = BuildSubtitle();
                SincronizacionPartida.Guardar();
                var pc = collision.GetComponent<PlayerController>();
                if (pc != null)
                {
                    pc.PlayVictory();
                }
            }
        }

        private string BuildTitle()
        {
            string scene = SceneManager.GetActiveScene().name;
            // Los textos viejos guardados en las escenas ("NIVEL 1 COMPLETADO" en todos los niveles) se ignoran
            if (!string.IsNullOrEmpty(levelTitle) && levelTitle != "NIVEL 1 COMPLETADO") return levelTitle;
            if (scene.Contains("Tutorial") || scene.Contains("_00")) return "TUTORIAL COMPLETADO";
            if (scene.Contains("_02") || scene.Contains("Templo")) return "NIVEL 2 COMPLETADO";
            if (scene.Contains("_01") || scene.Contains("Valle")) return "NIVEL 1 COMPLETADO";
            return "NIVEL COMPLETADO";
        }

        private string BuildSubtitle()
        {
            // Se ignoran los textos viejos que el constructor dejó guardados en las escenas
            // ("Siguiente: Base de NÉMESIS" salía hasta en el tutorial)
            bool viejo = string.IsNullOrEmpty(levelSubtitle) || levelSubtitle.Contains("Bosque de las Ruinas")
                || levelSubtitle.StartsWith("Siguiente") || levelSubtitle.Contains("NÉMESIS") || levelSubtitle.Contains("NEMESIS");
            if (!viejo) return levelSubtitle;
            float e = LevelHUD.Elapsed;
            string text = $"Tiempo  {(int)(e / 60f):00}:{(int)(e % 60f):00}";
            if (LevelHUD.LevelShardTotal > 0) text += $"     Fragmentos  {LevelHUD.LevelShards}/{LevelHUD.LevelShardTotal}";
            return text;
        }

        private void OnGUI()
        {
            HudEstilo.EmpezarGUI(); // dibuja dentro de la imagen del juego (sin las franjas negras)
            if (!isCompleted || Event.current.type != EventType.Repaint) return;
            int ui = HudEstilo.Ui;
            float t = Time.unscaledTime - completedAt;
            float a = Mathf.Clamp01(t / 0.4f);
            float rise = Mathf.Round((1f - a) * 10f) * ui;

            float w = Mathf.Max(HudEstilo.Ancho(title, 3 * ui), HudEstilo.Ancho(subtitle, ui)) + 24 * ui;
            float h = 3 * 8 * ui + 8 * ui + 8 * ui + 20 * ui;
            var panel = new Rect((HudEstilo.AnchoPantalla - w) / 2f, 40 * ui + rise, w, h);
            HudEstilo.Panel(panel, ui, a, HudEstilo.Verde);

            float cx = HudEstilo.AnchoPantalla / 2f, y = panel.y + 9 * ui;
            HudEstilo.Centrado(title, cx, y, 3 * ui, HudEstilo.Naranja, a);
            y += 3 * 8 * ui + 5 * ui;
            HudEstilo.Caja(new Rect(panel.x + 10 * ui, y, w - 20 * ui, ui), HudEstilo.Verde, a * .5f);
            y += 5 * ui;
            HudEstilo.Centrado(subtitle, cx, y, ui, HudEstilo.Texto, a);
        }
    }
}
