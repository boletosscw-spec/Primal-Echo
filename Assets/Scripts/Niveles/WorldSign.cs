using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PrimalEcho
{
    // Cartel de ayuda con el estilo del HUD: panel holográfico y fuente de píxeles.
    // Aparece cuando Kael se acerca. El formato del texto lo explica HoloText.
    // Sustituye en juego a los carteles de TextMesh que coloca el generador de niveles (objeto "Carteles").
    public sealed class WorldSign : MonoBehaviour
    {
        [SerializeField, TextArea] private string text = "";
        [SerializeField, Min(1f)] private float showDistance = 11f;
        [SerializeField, Min(40)] private int maxLineWidth = 170; // en píxeles de la fuente

        private HoloText panel;
        private Transform player;
        private float alpha;
        private bool near;

        // Solo se ve UN cartel a la vez: el más cercano a Kael (antes salían varios juntos y se enciman)
        private static readonly List<WorldSign> all = new List<WorldSign>();
        private static WorldSign chosen;
        private static int chosenFrame = -1;
        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        private static WorldSign Chosen()
        {
            if (chosenFrame == Time.frameCount) return chosen;
            chosenFrame = Time.frameCount;
            float best = float.MaxValue; WorldSign pick = null;
            foreach (var s in all)
            {
                if (s == null || !s.near || s.player == null) continue;
                float d = Mathf.Abs(s.player.position.x - s.transform.position.x);
                if (d < best) { best = d; pick = s; }
            }
            // El que ya se veía se queda hasta que otro esté claramente más cerca
            if (chosen != null && chosen != pick && chosen.near && chosen.player != null
                && Mathf.Abs(chosen.player.position.x - chosen.transform.position.x) < best + 2f) pick = chosen;
            chosen = pick;
            return chosen;
        }

        public void Configure(string value) { text = value; panel = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
            ConvertAll();
        }

        private static void Loaded(Scene scene, LoadSceneMode mode) => ConvertAll();

        private static void ConvertAll()
        {
            foreach (var mesh in FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
            {
                var parent = mesh.transform.parent;
                if (parent == null || parent.name != "Carteles" || mesh.GetComponent<WorldSign>()) continue;
                mesh.gameObject.AddComponent<WorldSign>().Configure(mesh.text);
                if (mesh.TryGetComponent(out MeshRenderer oldText)) oldText.enabled = false;
            }
        }

        private void Start()
        {
            var tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null) player = tagged.transform;
        }

        private void Update()
        {
            near = player != null && Mathf.Abs(player.position.x - transform.position.x) < showDistance
                && Mathf.Abs(player.position.y - transform.position.y) < 9f;
            bool visible = near && Chosen() == this && !Textos.HayTexto;
            alpha = Mathf.MoveTowards(alpha, visible ? 1f : 0f, Time.deltaTime * 4f);
        }

        private void OnGUI()
        {
            if (alpha <= 0.01f || Event.current.type != EventType.Repaint || Time.timeScale <= 0f) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            if (panel == null) panel = new HoloText(text, maxLineWidth);
            Vector3 screen = cam.WorldToScreenPoint(transform.position);
            if (panel.Empty || screen.z < 0f) return;
            int ui = HoloText.Scale;
            float w = panel.Width(ui), h = panel.Height(ui);
            float bob = Mathf.Round(Mathf.Sin(Time.time * 2f + transform.position.x) * 2f) * ui;
            float x = Mathf.Clamp(screen.x - w / 2f, 4 * ui, Screen.width - w - 4 * ui);
            int oldDepth = GUI.depth;
            GUI.depth = 5; // por detrás del HUD y del brazalete
            panel.Draw(x, Screen.height - screen.y - h / 2f + bob, ui, alpha, HoloText.Cyan);
            GUI.depth = oldDepth;
        }
    }
}
