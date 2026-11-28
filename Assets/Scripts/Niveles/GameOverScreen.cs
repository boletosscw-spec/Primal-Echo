using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace PrimalEcho
{
    /// <summary>
    /// Pantalla de GAME OVER: aparece cuando Kael se queda sin corazones.
    /// Opciones: reintentar desde el último checkpoint o volver al menú de inicio.
    /// Funciona con teclado, ratón y control de Xbox (stick / cruceta + A). Congela el juego mientras está abierta.
    /// </summary>
    public sealed class GameOverScreen : MonoBehaviour
    {
        public const string MenuScene = "Menu_Inicio";

        private static GameOverScreen instance;
        public static bool IsOpen => instance != null && instance.open;

        private Action onRetry;
        private string checkpointName;
        private bool open, choosing;
        private int selection;
        private float openedAt, nextMove, previousTimeScale = 1f;
        private InputActionMap controls;
        private InputAction navigate, select;
        private bool selectRequested;


        /// <summary>Muestra la pantalla. onRetry se llama cuando el jugador elige reintentar.</summary>
        public static void Show(string checkpoint, Action retry)
        {
            if (instance == null)
            {
                var go = new GameObject("GameOver");
                instance = go.AddComponent<GameOverScreen>();
            }
            instance.Open(checkpoint, retry);
        }

        private void Awake()
        {
            controls = new InputActionMap("GameOver");
            select = controls.AddAction("Elegir", InputActionType.Button);
            select.AddBinding("<Keyboard>/enter");
            select.AddBinding("<Keyboard>/space");
            select.AddBinding("<Gamepad>/buttonSouth");
            select.AddBinding("<Gamepad>/start");
            select.performed += _ => selectRequested = true;
            navigate = controls.AddAction("Navegar", InputActionType.Value, expectedControlLayout: "Vector2");
            navigate.AddBinding("<Gamepad>/leftStick");
            navigate.AddBinding("<Gamepad>/dpad");
            navigate.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            navigate.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        }

        private void Open(string checkpoint, Action retry)
        {
            checkpointName = string.IsNullOrEmpty(checkpoint) ? "el inicio" : checkpoint;
            onRetry = retry;
            selection = 0;
            open = true;
            choosing = false;
            selectRequested = false;
            openedAt = Time.unscaledTime;
            previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            controls.Enable();
            MusicaJuego.GameOver();
            Vibracion.Pulso(0.4f, 0.6f, 0.35f);
        }

        private void Update()
        {
            if (!open) return;
            float t = Time.unscaledTime - openedAt;
            // Medio segundo para que el oscurecido entre y no se elija nada por accidente
            if (t < 0.9f) { selectRequested = false; return; }
            choosing = true;

            Vector2 move = navigate.ReadValue<Vector2>();
            if (Mathf.Abs(move.y) > 0.5f && Time.unscaledTime >= nextMove)
            {
                selection = 1 - selection; // solo hay dos opciones
                nextMove = Time.unscaledTime + 0.25f;
                Sonidos.Play("objeto_recoger", 0.25f, 1.4f, null, 0f);
            }
            else if (Mathf.Abs(move.y) < 0.2f) nextMove = 0f;

            if (selectRequested) { selectRequested = false; Choose(selection); }
        }

        private void Choose(int option)
        {
            open = false;
            controls.Disable();
            Time.timeScale = previousTimeScale;
            if (option == 0)
            {
                MusicaJuego.FinGameOver();
                var retry = onRetry;
                onRetry = null;
                retry?.Invoke();
            }
            else
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(MenuScene);
            }
        }

        private void OnDestroy()
        {
            controls?.Dispose();
            if (open) Time.timeScale = previousTimeScale;
            if (instance == this) instance = null;
        }

        // ───────────── Dibujo ─────────────
        private static readonly Color Cyan = new Color(0.45f, 0.95f, 1f), Ember = new Color(0.95f, 0.35f, 0.25f),
            Muted = new Color(0.62f, 0.72f, 0.7f);

        private void OnGUI()
        {
            HudEstilo.EmpezarGUI(); // dibuja dentro de la imagen del juego (sin las franjas negras)
            if (!open) return;
            GUI.depth = -1000;
            int ui = HudEstilo.Ui;
            float t = Time.unscaledTime - openedAt;
            float fade = Mathf.Clamp01(t / 0.8f);
            float textFade = Mathf.Clamp01((t - 0.35f) / 0.6f);
            float w = HudEstilo.AnchoPantalla, h = HudEstilo.AltoPantalla, cx = w / 2f;

            // Oscurecido con una franja rojiza apagada al centro
            HudEstilo.Caja(new Rect(0, 0, w, h), new Color(0.02f, 0.01f, 0.02f, 0.85f), fade);
            HudEstilo.Caja(new Rect(0, h * 0.3f, w, h * 0.4f), new Color(0.25f, 0.03f, 0.03f, 0.25f), fade);

            // Título con la fuente del HUD, grande
            int big = 5 * ui;
            float rise = Mathf.Round((1f - textFade) * 8f) * ui;
            float titleY = h * 0.3f + rise;
            HudEstilo.Centrado("GAME OVER", cx, titleY, big, Ember, textFade);

            // Línea decorativa
            float lineW = Mathf.Round(HudEstilo.Ancho("GAME OVER", big) * textFade);
            HudEstilo.Caja(new Rect(cx - lineW / 2f, titleY + 8 * big + 6 * ui, lineW, ui), Cyan, 0.6f * textFade);

            if (!choosing && t < 0.9f) return;

            string[] options = { "Reintentar - " + checkpointName, "Volver al menú" };
            float itemH = 16 * ui, y0 = h * 0.6f;
            for (int i = 0; i < options.Length; i++)
            {
                var r = new Rect(cx - 160 * ui, y0 + i * itemH - 3 * ui, 320 * ui, itemH);
                Event e = Event.current;
                if (r.Contains(e.mousePosition))
                {
                    if (e.type == EventType.MouseMove) selection = i;
                    if (e.type == EventType.MouseDown) { selection = i; Choose(i); e.Use(); return; }
                }
                bool sel = selection == i;
                string label = sel ? "> " + options[i] + " <" : options[i];
                HudEstilo.Centrado(label, cx, y0 + i * itemH, 2 * ui, sel ? Cyan : Muted, sel ? textFade : 0.85f * textFade);
            }

            HudEstilo.Centrado("A / Enter  elegir     Stick / Flechas  mover", cx, h - 24 * ui, ui, Muted, 0.7f * textFade);
        }
    }
}
