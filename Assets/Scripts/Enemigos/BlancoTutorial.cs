using System.Collections.Generic;
using UnityEngine;

namespace PrimalEcho
{
    public enum TipoBlancoTutorial { Terrestre, Volador }

    [RequireComponent(typeof(EnemyHealth), typeof(Rigidbody2D))]
    public sealed class BlancoTutorial : MonoBehaviour
    {
        private const int TerrainLayer = 6;
        private const float AltoAtlas = 2.5f, AltoAeris = 2.1f;
        private static readonly Dictionary<string, Sprite[]> Cache = new Dictionary<string, Sprite[]>();
        private static bool cerrando;

        [SerializeField] private TipoBlancoTutorial tipo;
        private EnemyHealth salud;
        private EnemyFeedback reaccion;
        private SpriteRenderer visual;
        private Sprite[] reposo, movimiento, dano, destruccion, actual;
        private Vector3 posicionAnterior, posicionVisual;
        private float velocidad, tiempo;
        private bool miraIzquierda;

        public TipoBlancoTutorial Tipo => tipo;
        public void Configurar(TipoBlancoTutorial tipoInicial) => tipo = tipoInicial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void PrepararCierre()
        {
            cerrando = false;
            Application.quitting -= MarcarCierre;
            Application.quitting += MarcarCierre;
        }

        private static void MarcarCierre() => cerrando = true;

        private void Awake()
        {
            bool terrestre = tipo == TipoBlancoTutorial.Terrestre;
            salud = GetComponent<EnemyHealth>();
            reaccion = GetComponent<EnemyFeedback>();
            salud.SetHealth(terrestre ? 10 : 5);
            var cuerpo = GetComponent<Rigidbody2D>();
            if (terrestre)
            {
                cuerpo.constraints = RigidbodyConstraints2D.FreezeRotation | RigidbodyConstraints2D.FreezePositionX;
                cuerpo.mass = 6f;
                var tamano = new Vector2(2.6f, 1.6f);
                foreach (var caja in GetComponentsInChildren<BoxCollider2D>(true))
                {
                    caja.size = caja.isTrigger ? tamano * 0.9f : tamano;
                    caja.offset = new Vector2(0f, tamano.y / 2f);
                }
            }
            else
            {
                cuerpo.bodyType = RigidbodyType2D.Kinematic;
                foreach (var circulo in GetComponents<CircleCollider2D>()) circulo.radius = 0.8f;
            }

            foreach (var peligro in GetComponentsInChildren<ContactHazard>(true))
                peligro.CanDealDamage = () => false;

            visual = GetComponentInChildren<SpriteRenderer>(true);
            if (visual == null) { enabled = false; return; }
            string jefe = terrestre ? "Atlas" : "Aeris";
            float alto = terrestre ? AltoAtlas : AltoAeris;
            float pivote = terrestre ? 0.04f : 0.5f;
            reposo = CargarHoja(jefe, terrestre ? "Idle" : "Vuelo", alto, pivote);
            movimiento = CargarHoja(jefe, terrestre ? "Caminar" : "Aleteo", alto, pivote) ?? reposo;
            dano = CargarHoja(jefe, terrestre ? "Aturdido" : "Danado", alto, pivote) ?? reposo;
            destruccion = CargarHoja(jefe, "Muerte", alto, 0.04f);
            if (reposo == null) { enabled = false; return; }

            visual.flipX = false;
            visual.sortingOrder = 8;
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localScale = Vector3.one;
            posicionAnterior = transform.position;
            posicionVisual = visual.transform.position;
            actual = reposo;
            visual.sprite = reposo[0];
        }

        private void Start()
        {
            if (tipo != TipoBlancoTutorial.Terrestre || !TryGetComponent(out BoxCollider2D caja)) return;
            var kael = GameObject.FindGameObjectWithTag("Player");
            if (kael == null) return;
            foreach (var colision in kael.GetComponentsInChildren<Collider2D>()) Physics2D.IgnoreCollision(caja, colision);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt > 0f) velocidad = Mathf.Lerp(velocidad, (transform.position - posicionAnterior).magnitude / dt, 0.25f);
            posicionAnterior = transform.position;
            posicionVisual = visual.transform.position;
            miraIzquierda = visual.transform.lossyScale.x < 0f;

            bool golpeado = reaccion != null && reaccion.Stunned;
            Sprite[] siguiente = golpeado ? dano : velocidad > 0.25f ? movimiento : reposo;
            if (actual != siguiente) { actual = siguiente; tiempo = 0f; }
            tiempo += dt;

            int cuadro = (int)(tiempo * (golpeado ? 12f : 8f));
            visual.sprite = actual[golpeado ? Mathf.Min(cuadro, actual.Length - 1) : cuadro % actual.Length];
        }

        private void OnDestroy()
        {
            if (destruccion == null || cerrando || !gameObject.scene.isLoaded ||
                ReferenceEquals(salud, null) || salud.Remaining > 0) return;
            var restos = new GameObject("Blanco_Tutorial_Restos");
            restos.transform.position = posicionVisual;
            restos.transform.localScale = new Vector3(miraIzquierda ? -1f : 1f, 1f, 1f);
            var renderer = restos.AddComponent<SpriteRenderer>();
            renderer.sprite = destruccion[0];
            if (visual != null)
            {
                renderer.sortingLayerID = visual.sortingLayerID;
                renderer.sortingOrder = visual.sortingOrder - 1;
                renderer.sharedMaterial = visual.sharedMaterial;
            }
            var suelo = Physics2D.Raycast((Vector2)posicionVisual + Vector2.up * 0.2f, Vector2.down, 40f, 1 << TerrainLayer);
            restos.AddComponent<RestosEnemigo>().Init(renderer, destruccion, 10f, suelo.collider != null ? suelo.point.y : posicionVisual.y);
        }

        private static Sprite[] CargarHoja(string jefe, string clip, float alto, float pivote)
        {
            string ruta = $"Jefes/{jefe}/{clip}";
            if (Cache.TryGetValue(ruta, out var cached) && cached[0] != null) return cached;
            var texture = Resources.Load<Texture2D>(ruta);
            if (texture == null)
            {
                Debug.LogWarning($"Blanco del tutorial: falta la textura {ruta}.");
                return null;
            }
            texture.filterMode = FilterMode.Point;
            const float anchoCuadro = 512f;
            int cantidad = Mathf.Max(1, Mathf.RoundToInt(texture.width / anchoCuadro));
            float ancho = (float)texture.width / cantidad;
            float ppu = texture.height / alto;
            var cuadros = new Sprite[cantidad];
            for (int i = 0; i < cantidad; i++)
                cuadros[i] = Sprite.Create(texture, new Rect(i * ancho, 0f, ancho, texture.height),
                    new Vector2(0.5f, pivote), ppu, 0, SpriteMeshType.FullRect);
            Cache[ruta] = cuadros;
            return cuadros;
        }
    }
}
