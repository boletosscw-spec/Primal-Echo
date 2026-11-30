using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace PrimalEcho
{
    /// <summary>
    /// Menú de pausa. Se abre con Esc / P o con el botón View del control de Xbox (Start abre el brazalete).
    /// Opciones: continuar, reiniciar el nivel o volver al menú de inicio. Congela el juego y el sonido.
    /// Se instala solo en todas las escenas menos el menú de inicio, y solo se abre si Kael está en la escena.
    /// </summary>
    public sealed class MenuPausa : MonoBehaviour
    {
        private static MenuPausa instance;
        public static bool IsOpen => instance != null && instance.open;

        private static readonly string[] Opciones = { "Continuar", "Reiniciar nivel", "Menú principal" };

        private InputActionMap controls;
        private InputAction toggle, back, select, navigate;
        private bool open, toggleRequested, backRequested, selectRequested;
        private int selection;
        private float openedAt, nextMove, previousTimeScale = 1f;
        private BraceletMenu bracelet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            TryInstall();
            SceneManager.sceneLoaded += (_, __) => TryInstall();
        }

        private static void TryInstall()
        {
            if (instance != null) return;
            if (SceneManager.GetActiveScene().name == GameOverScreen.MenuScene) return;
            new GameObject("MenuPausa").AddComponent<MenuPausa>();
        }

        private void Awake()
        {
            instance = this;
            controls = new InputActionMap("Pausa");
            toggle = controls.AddAction("Pausa", InputActionType.Button);
            toggle.AddBinding("<Keyboard>/escape");
            toggle.AddBinding("<Keyboard>/p");
            toggle.AddBinding("<Gamepad>/select");
            toggle.performed += _ => toggleRequested = true;
            back = controls.AddAction("Volver", InputActionType.Button);
            back.AddBinding("<Gamepad>/buttonEast");
            back.performed += _ => backRequested = true;
            select = controls.AddAction("Elegir", InputActionType.Button);
            select.AddBinding("<Keyboard>/enter");
            select.AddBinding("<Keyboard>/space");
            select.AddBinding("<Gamepad>/buttonSouth");
            select.performed += _ => selectRequested = true;
            navigate = controls.AddAction("Navegar", InputActionType.Value, expectedControlLayout: "Vector2");
            navigate.AddBinding("<Gamepad>/leftStick");
            navigate.AddBinding("<Gamepad>/dpad");
            navigate.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            navigate.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            controls.Enable();
        }

        private void Update()
        {
            if (bracelet == null)
            {
                var player = GameObject.FindGameObjectWithTag("Player");
                if (player != null) bracelet = player.GetComponent<BraceletMenu>();
            }

            if (!open)
            {
                selectRequested = backRequested = false;
                if (!toggleRequested) return;
                toggleRequested = false;
                // No se pausa encima del brazalete, del game over ni de una cinemática (que ya congela el tiempo)
                if (GameObject.FindGameObjectWithTag("Player") == null) return; // escenas sin Kael (logo, cinemáticas)
                if (GameOverScreen.IsOpen || (bracelet != null && bracelet.IsActive) || Time.timeScale <= 0f) return;
                Open();
                return;
            }

            if (toggleRequested || backRequested) { toggleRequested = backRequested = false; Close(); return; }

            Vector2 move = navigate.ReadValue<Vector2>();
            if (Mathf.Abs(move.y) > 0.5f && Time.unscaledTime >= nextMove)
            {
                selection = (selection + (move.y < 0f ? 1 : Opciones.Length - 1)) % Opciones.Length;
                nextMove = Time.unscaledTime + 0.22f;
            }
            else if (Mathf.Abs(move.y) < 0.2f) nextMove = 0f;

            if (selectRequested) { selectRequested = false; Choose(selection); }
        }

        private void Open()
        {
            open = true;
            selection = 0;
            openedAt = Time.unscaledTime;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
        }

        private void Close()
        {
            open = false;
            Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f;
            AudioListener.pause = false;
        }

        private void Choose(int option)
        {
            switch (option)
            {
                case 0: Close(); break;
                case 1:
                    Close(); Time.timeScale = 1f;
                    SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                    break;
                case 2:
                    SincronizacionPartida.Guardar();
                    Close(); Time.timeScale = 1f;
                    SceneManager.LoadScene(GameOverScreen.MenuScene);
                    break;
            }
        }

        private void OnDestroy()
        {
            if (open) { Time.timeScale = previousTimeScale > 0f ? previousTimeScale : 1f; AudioListener.pause = false; }
            controls?.Dispose();
            if (instance == this) instance = null;
        }

        private void OnGUI()
        {
            HudEstilo.EmpezarGUI(); // dibuja dentro de la imagen del juego (sin las franjas negras)
            if (!open) return;
            GUI.depth = -900;
            int ui = HudEstilo.Ui;
            float t = Time.unscaledTime - openedAt;
            float a = Mathf.Clamp01(t / 0.15f);
            HudEstilo.Oscurecer(a);

            // Panel central
            float itemH = 14 * ui;
            float w = 0f;
            foreach (string o in Opciones) w = Mathf.Max(w, HudEstilo.Ancho("> " + o + " <", 2 * ui));
            w = Mathf.Max(w, HudEstilo.Ancho("PAUSA", 3 * ui)) + 24 * ui;
            float h = 3 * 8 * ui + 14 * ui + Opciones.Length * itemH + 22 * ui;
            var panel = new Rect((HudEstilo.AnchoPantalla - w) / 2f, (HudEstilo.AltoPantalla - h) / 2f, w, h);
            HudEstilo.Panel(panel, ui, a, HudEstilo.Cyan);

            float cx = HudEstilo.AnchoPantalla / 2f, y = panel.y + 9 * ui;
            HudEstilo.Centrado("PAUSA", cx, y, 3 * ui, HudEstilo.Naranja, a);
            y += 3 * 8 * ui + 6 * ui;
            HudEstilo.Caja(new Rect(panel.x + 10 * ui, y, w - 20 * ui, ui), HudEstilo.Cyan, a * .5f);
            y += 8 * ui;

            for (int i = 0; i < Opciones.Length; i++)
            {
                var row = new Rect(panel.x, y + i * itemH - 3 * ui, w, itemH);
                Event e = Event.current;
                if (row.Contains(e.mousePosition))
                {
                    if (e.type == EventType.MouseMove) selection = i;
                    if (e.type == EventType.MouseDown) { selection = i; Choose(i); e.Use(); return; }
                }
                bool sel = selection == i;
                string label = sel ? "> " + Opciones[i] + " <" : Opciones[i];
                HudEstilo.Centrado(label, cx, y + i * itemH, 2 * ui, sel ? HudEstilo.Cyan : HudEstilo.Apagado, a);
            }

            HudEstilo.Centrado("A / Enter  elegir     B / Esc  continuar", cx, panel.yMax + 8 * ui, ui, HudEstilo.Apagado, a);
        }
    }
}
