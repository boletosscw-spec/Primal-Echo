using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace PrimalEcho
{
    // Guía del tutorial (solo en la escena Nivel_00_Tutorial):
    //  · Muestra UNA instrucción a la vez, arriba al centro, con el estilo del HUD.
    //  · Cada instrucción se da por cumplida cuando Kael hace de verdad la acción; hasta entonces
    //    una barrera de energía cierra el paso a la siguiente zona.
    //  · Los enemigos del tutorial no se mueven ni atacan: son blancos de práctica.
    // Las posiciones (en tiles) corresponden a Tools/niveles/tutorial_musgo.py: si cambias el mapa, ajusta los pasos.
    public sealed class TutorialDirector : MonoBehaviour
    {
        private const string SceneName = "Nivel_00_Tutorial";

        private sealed class Step
        {
            public string pad, keys;      // texto con control de Xbox / con teclado
            public float gateX = -1f;     // barrera que se abre al cumplir el paso (-1 = sin barrera)
            public float gateY;           // altura del suelo donde está la barrera
            public Func<bool> done;
            public GameObject gate;
        }

        private readonly List<Step> steps = new List<Step>();
        private PlayerController player;
        private Collider2D body;
        private BraceletMenu bracelet;
        private HoloText panel;
        private string shown;
        private int current;
        private float alpha, praiseUntil, nextEnemyScan, startX;
        private bool dashed, braceletOpened, groundAlive = true, flyerAlive = true;
        private float enFosoDesde = -1f;

        // Foso bajo las piedras que se derrumban (ver tutorial_musgo.py: G(147,153,8) y DERRUMBE(147,153,15))
        private const float FosoX0 = 147f, FosoX1 = 153f, FosoAltura = 11f;
        private static readonly Vector2 RiscoSeguro = new Vector2(144.5f, 15.05f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
            Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != SceneName || FindFirstObjectByType<TutorialDirector>() != null) return;
            new GameObject("Tutorial_Director").AddComponent<TutorialDirector>();
        }

        private float X => player.transform.position.x;
        private float Feet => body != null ? body.bounds.min.y : player.transform.position.y;
        private bool StandingAt(float minX, float minY) => player.IsGrounded && X >= minX && Feet >= minY - 0.3f;

        private void Start()
        {
            player = FindFirstObjectByType<PlayerController>();
            if (player == null) { enabled = false; return; }
            body = player.GetComponent<Collider2D>();
            bracelet = player.GetComponent<BraceletMenu>();
            startX = X;

            // Los carteles fijos del mapa no se usan aquí: la guía muestra un texto a la vez.
            var signs = GameObject.Find("Carteles");
            if (signs != null) signs.SetActive(false);

            Add("Usa el [STICK_IZQUIERDO] para MOVERTE", "Usa [A] y [D] para MOVERTE",
                () => Mathf.Abs(X - startX) > 5f);
            Add("Pulsa [A] para SALTAR · Sube al escalón", "Pulsa [ESPACIO] para SALTAR · Sube al escalón",
                () => StandingAt(23f, 10f));
            Add("Salta el hueco y llega al muro de piedra", "Salta el hueco y llega al muro de piedra",
                () => StandingAt(38f, 10f));
            Add("En el aire pulsa [A] otra vez: DOBLE SALTO · Sube el muro", "En el aire pulsa [ESPACIO] otra vez: DOBLE SALTO · Sube el muro",
                () => StandingAt(48f, 14f));
            Add("Abre tu BRAZALETE con [START] · Ahí están tus MEJORAS y tu INVENTARIO · Ciérralo con [B]",
                "Abre tu BRAZALETE con [TAB] · Ahí están tus MEJORAS y tu INVENTARIO · Ciérralo con [ESC]",
                () => braceletOpened && (bracelet == null || !bracelet.IsActive), 60.4f, 14f);
            Add("Cruza el foso: DOBLE SALTO y en el aire [RB] para el DASH", "Cruza el foso: DOBLE SALTO y en el aire [SHIFT] para el DASH",
                () => dashed && StandingAt(71f, 14f), 77f, 14f);
            Add("Las RAMAS se atraviesan saltando desde abajo · Súbete a una", "Las RAMAS se atraviesan saltando desde abajo · Súbete a una",
                () => player.IsGrounded && X >= 91f && X <= 104f && Feet >= 9.7f, 104f, 8f);
            Add("Ataca con la LANZA: [X] · Destruye al centinela", "Ataca con la LANZA: [J] · Destruye al centinela",
                () => !groundAlive, 113.6f, 8f);
            Add("Dispara el ARCO con [Y] · Derriba al volador · Con [ARRIBA] apuntas en diagonal",
                "Dispara el ARCO con [K] · Derriba al volador · Con [W] apuntas en diagonal",
                () => !flyerAlive, 128.6f, 8f);
            Add("En el aire: [ABAJO] + [X] para rebotar en espinas · Inclina el stick para picar en diagonal",
                "En el aire: [S] + [J] para rebotar en espinas · Añade [A] o [D] para picar en diagonal",
                () => X >= 134.5f);
            Add("Pisa el HONGO AZUL: te lanza hasta el risco", "Pisa el HONGO AZUL: te lanza hasta el risco",
                () => StandingAt(140f, 15f));
            Add("Esas piedras se DERRUMBAN al pisarlas · Cruza sin detenerte", "Esas piedras se DERRUMBAN al pisarlas · Cruza sin detenerte",
                () => StandingAt(153f, 15f));
            Add("Sigue hasta la SALIDA para entrar al VALLE DEL ECO",
                "Sigue hasta la SALIDA para entrar al VALLE DEL ECO", () => false);

            // Al continuar la partida en un checkpoint: se saltan los pasos que quedaron atrás y se abren sus barreras
            if (SincronizacionPartida.Restaurado) SaltarPasosHechos();
        }

        // Dónde está cada paso en el mapa (en orden): con eso se sabe cuáles ya hizo Kael si continúa más adelante
        private static readonly float[] ZonaPaso = { 0f, 23f, 38f, 48f, 60.4f, 77f, 104f, 113.6f, 128.6f, 134.5f, 140f, 153f, 9999f };

        private void SaltarPasosHechos()
        {
            float x = X;
            int primero = 0;
            while (primero < steps.Count - 1 && primero < ZonaPaso.Length && ZonaPaso[primero] < x - 0.5f) primero++;
            for (int i = 0; i < primero; i++)
                if (steps[i].gate != null) { Destroy(steps[i].gate); steps[i].gate = null; }
            current = primero;
            startX = x;
        }

        private void Add(string pad, string keys, Func<bool> done, float gateX = -1f, float gateY = 0f)
        {
            var step = new Step { pad = pad, keys = keys, done = done, gateX = gateX, gateY = gateY };
            if (gateX >= 0f) step.gate = BuildGate(gateX, gateY);
            steps.Add(step);
        }

        // Barrera de energía: pared fina en la capa del terreno con un haz cian visible.
        private GameObject BuildGate(float x, float y)
        {
            var gate = new GameObject("Barrera_Tutorial") { layer = 6 };
            gate.transform.SetParent(transform);
            gate.transform.position = new Vector3(x, y, 0f);
            var wall = gate.AddComponent<BoxCollider2D>();
            wall.size = new Vector2(0.4f, 40f);
            wall.offset = new Vector2(0f, 20f);
            var beam = new GameObject("Haz");
            beam.transform.SetParent(gate.transform, false);
            beam.transform.localScale = new Vector3(0.22f, 12f, 1f);
            var renderer = beam.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0f), 4f);
            var reference = player.GetComponentInChildren<SpriteRenderer>();
            if (reference != null) { renderer.sortingLayerID = reference.sortingLayerID; renderer.sortingOrder = reference.sortingOrder + 1; }
            return gate;
        }

        private void Update()
        {
            if (player == null || steps.Count == 0) return;
            if (bracelet == null) bracelet = player.GetComponent<BraceletMenu>();
            if (bracelet != null && bracelet.IsActive && current >= 4) braceletOpened = true;
            if (current == 5 && player.IsDashing && !player.DashStartedOnGround) dashed = true;

            if (Time.unscaledTime >= nextEnemyScan)
            {
                nextEnemyScan = Time.unscaledTime + 0.2f;
                FreezeEnemies();
            }

            // Haz de las barreras: late mientras están cerradas
            foreach (var step in steps)
            {
                if (step.gate == null) continue;
                var renderer = step.gate.GetComponentInChildren<SpriteRenderer>();
                if (renderer != null)
                    renderer.color = new Color(0.25f, 0.92f, 1f, 0.35f + 0.2f * Mathf.Sin(Time.time * 5f + step.gateX));
            }

            RescatarDelFoso();

            if (Time.timeScale > 0f && current < steps.Count - 1 && steps[current].done())
            {
                if (steps[current].gate != null) Destroy(steps[current].gate);
                current++;
                praiseUntil = Time.unscaledTime + 1.6f;
            }
        }

        // Si Kael cae al foso de las piedras que se derrumban, vuelve solo al risco (sin perder vida).
        // Antes se quedaba atrapado: las piedras reaparecían encima como techo y el suelo del foso
        // se guardaba como "suelo seguro", así que ni las espinas lo sacaban.
        private void RescatarDelFoso()
        {
            bool enFoso = player.IsGrounded && X > FosoX0 + 0.1f && X < FosoX1 - 0.1f && Feet < FosoAltura;
            if (!enFoso) { enFosoDesde = -1f; return; }
            if (enFosoDesde < 0f) { enFosoDesde = Time.time; return; }
            if (Time.time - enFosoDesde < 0.5f) return;
            enFosoDesde = -1f;
            float pies = player.transform.position.y - Feet;          // del pivote a las plantas
            var destino = new Vector3(RiscoSeguro.x, RiscoSeguro.y + pies, 0f);
            if (player.TryGetComponent(out Rigidbody2D rb)) { rb.linearVelocity = Vector2.zero; rb.position = destino; }
            player.transform.position = destino;
        }

        // Blancos de práctica: sin IA ni daño por contacto; el terrestre además no se desplaza con los golpes.
        private void FreezeEnemies()
        {
            bool ground = false, flyer = false;
            foreach (var enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            {
                if (enemy.TryGetComponent(out CentinelaTerrestre walker))
                {
                    ground = true;
                    if (walker.enabled)
                    {
                        walker.enabled = false;
                        if (enemy.TryGetComponent(out Rigidbody2D rb)) rb.constraints |= RigidbodyConstraints2D.FreezePositionX;
                        foreach (var hazard in enemy.GetComponentsInChildren<ContactHazard>(true)) hazard.CanDealDamage = () => false;
                    }
                }
                else if (enemy.TryGetComponent(out CentinelaVolador wings))
                {
                    flyer = true;
                    if (wings.enabled)
                    {
                        wings.enabled = false;
                        foreach (var hazard in enemy.GetComponentsInChildren<ContactHazard>(true)) hazard.CanDealDamage = () => false;
                    }
                }
                else if (enemy.GetComponent<RobotPatrol>() != null) ground = true;   // aún sin convertir
                else flyer = true;
            }
            groundAlive = ground; flyerAlive = flyer;
        }

        private void OnGUI()
        {
            HudEstilo.EmpezarGUI(); // dibuja dentro de la imagen del juego (sin las franjas negras)
            if (Event.current.type != EventType.Repaint || player == null || steps.Count == 0) return;
            if (bracelet != null && bracelet.IsActive) return; // el menú del brazalete tapa la guía
            if (LevelGoal.Completado) return; // al llegar a la meta solo queda el aviso de TUTORIAL COMPLETADO
            if (Textos.HayTexto) { alpha = 0f; return; } // espera a que se vaya el aviso; luego vuelve a aparecer
            bool praise = Time.unscaledTime < praiseUntil && current > 0;
            var step = steps[praise ? current - 1 : current];
            string text = Gamepad.current != null ? step.pad : step.keys;
            if (praise) text = "¡BIEN HECHO!";
            if (text != shown) { shown = text; panel = new HoloText(text, 230); alpha = 0f; }
            alpha = Mathf.MoveTowards(alpha, 1f, Time.unscaledDeltaTime * 4f);
            int ui = HoloText.Scale;
            float x = (HudEstilo.AnchoPantalla - panel.Width(ui)) / 2f;
            float y = 8 * ui - (1f - alpha) * 6f * ui; // arriba al centro, a la altura del HUD
            int oldDepth = GUI.depth;
            GUI.depth = 4;
            panel.Draw(x, y, ui, alpha, praise ? HoloText.Green : HoloText.Cyan);
            GUI.depth = oldDepth;
        }
    }
}
