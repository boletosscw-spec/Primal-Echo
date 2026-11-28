using UnityEngine;

namespace PrimalEcho
{
    public enum ItemKind { Fruit, Core, Chip, Pieza }

    // Objeto recogible: fruta de la selva, núcleo de centinela o chip de memoria.
    // Dibuja su propio sprite a partir del icono de Assets/Resources/HUD, así no necesita arte en la escena.
    public sealed class ItemPickup : MonoBehaviour
    {
        [SerializeField] private ItemKind kind;
        [SerializeField] private string chipId = "";
        [SerializeField] private string chipTitle = "";
        [SerializeField, TextArea] private string chipText = "";
        private Transform visual;
        private float phase;
        private bool taken;

        public void Configure(ItemKind value, string id = "", string title = "", string text = "")
        {
            kind = value; chipId = id; chipTitle = title; chipText = text;
        }

        public static string IconName(ItemKind kind) =>
            kind == ItemKind.Fruit ? "HUD/icono_fruta" : kind == ItemKind.Core ? "HUD/icono_nucleo" : "HUD/icono_chip";

        /// <summary>Icono de una pieza del arco de plasma (HUD/icono_celula, HUD/icono_lente).</summary>
        public static string PiezaIcon(string id) => "HUD/icono_" + id;
        public static string PiezaNombre(string id) => id == BraceletProgress.Celula ? "Célula de plasma" : "Lente de enfoque";

        /// <summary>Crea el objeto en el mundo (lo usan los enemigos al soltar núcleos).</summary>
        public static ItemPickup Spawn(ItemKind kind, Vector3 position)
        {
            var go = new GameObject(kind == ItemKind.Core ? "Nucleo_Centinela" : kind == ItemKind.Fruit ? "Fruta_Selva" : "Chip_Memoria");
            go.transform.position = position;
            var item = go.AddComponent<ItemPickup>();
            item.kind = kind;
            return item;
        }

        private void Awake()
        {
            if (!TryGetComponent(out Collider2D trigger))
            {
                var circle = gameObject.AddComponent<CircleCollider2D>();
                circle.radius = .6f;
                trigger = circle;
            }
            trigger.isTrigger = true;
            phase = transform.position.x;
        }

        private void Start()
        {
            var player = FindFirstObjectByType<PlayerController>();
            var progress = player ? player.GetComponent<BraceletProgress>() : null;
            // Un chip ya leído no vuelve a aparecer.
            if (kind == ItemKind.Chip && progress != null && progress.HasChip(chipId)) { Destroy(gameObject); return; }
            // Una pieza ya recogida tampoco
            if (kind == ItemKind.Pieza && progress != null && progress.HasPiece(chipId)) { Destroy(gameObject); return; }

            var texture = Resources.Load<Texture2D>(kind == ItemKind.Pieza ? PiezaIcon(chipId) : IconName(kind));
            if (texture == null) return;
            texture.filterMode = FilterMode.Point;
            var go = new GameObject("Visual");
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 16f);
            var reference = player ? player.GetComponentInChildren<SpriteRenderer>() : null;
            if (reference != null)
            {
                renderer.sortingLayerID = reference.sortingLayerID;
                renderer.sortingOrder = reference.sortingOrder - 1;
            }
            else renderer.sortingOrder = 6;
            visual = go.transform;
        }

        private void Update()
        {
            if (visual != null) visual.localPosition = Vector3.up * Mathf.Sin(Time.time * 2.4f + phase) * .12f;
        }

        private void OnTriggerEnter2D(Collider2D other) => TryTake(other);
        private void OnTriggerStay2D(Collider2D other) => TryTake(other);

        private void TryTake(Collider2D other)
        {
            if (taken) return;
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null) return;
            // Si por alguna razón Kael no tiene el progreso del brazalete, se lo ponemos en vez de ignorar el objeto.
            if (!player.TryGetComponent(out BraceletProgress progress)) progress = player.gameObject.AddComponent<BraceletProgress>();

            // Primero se marca como recogido y se oculta, para que desaparezca pase lo que pase después.
            taken = true;
            foreach (var c in GetComponents<Collider2D>()) c.enabled = false;
            if (visual != null) visual.gameObject.SetActive(false);

            try
            {
                switch (kind)
                {
                    case ItemKind.Fruit:
                        if (progress.AddFruit())
                            LevelHUD.Notify("Fruta de la selva (" + progress.Fruits + "/" + BraceletProgress.MaxFruits + ") · cómela desde el brazalete");
                        else if (player.TryGetComponent(out KaelHealth health) && health.Heal(1))
                            LevelHUD.Notify("Bolsa de frutas llena · Kael se come esta (+1 corazón)");
                        else
                            LevelHUD.Notify("Bolsa de frutas llena (" + BraceletProgress.MaxFruits + "/" + BraceletProgress.MaxFruits + ")");
                        break;
                    case ItemKind.Pieza:
                        progress.AddPiece(chipId);
                        LevelHUD.Notify(progress.PieceCount >= 2
                            ? PiezaNombre(chipId) + " · ¡Ya tienes las dos piezas! Instala el ARCO DE PLASMA en el brazalete"
                            : PiezaNombre(chipId) + " (1/2) · junta las dos piezas para el ARCO DE PLASMA", 5f);
                        break;
                    case ItemKind.Core:
                        progress.AddCore();
                        LevelHUD.Notify("Núcleo de centinela obtenido · sirve para las mejoras de nivel II", 4f);
                        break;
                    default:
                        progress.AddChip(chipId, chipTitle, chipText);
                        LevelHUD.Notify("Chip de memoria: " + chipTitle + " · léelo en el inventario", 4f);
                        break;
                }
                Sonidos.Play(kind == ItemKind.Core || kind == ItemKind.Pieza ? "llave_recoger" : "objeto_recoger", 0.6f, kind == ItemKind.Fruit ? 1.1f : 1f, transform.position, 0.02f);
            }
            finally
            {
                Destroy(gameObject);
            }
        }
    }

    // Núcleos de centinela: cada JEFE suelta uno al caer (Atlas en el Nivel 1, Aeris en el Nivel 2) y el Rex tres.
    // Los centinelas pesados (si se usan) sueltan uno. Así LANZA II y FLECHAS II siempre se pueden comprar.
    internal static class ItemDrops
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Install()
        {
            EnemyHealth.Died -= Drop;
            EnemyHealth.Died += Drop;
        }

        private static void Drop(EnemyHealth enemy)
        {
            int cores = enemy.GetComponent<CentinelaRex>() ? 3
                : enemy.GetComponent<Atlas>() || enemy.GetComponent<Aeris>() ? 1
                : enemy.TryGetComponent(out CentinelaTerrestre walker) && walker.Heavy ? 1 : 0;
            if (cores == 0) return;
            // Se deja en el suelo debajo del enemigo (Aeris muere volando: el núcleo no debe quedar en el aire)
            Vector2 origin = enemy.transform.position + Vector3.up;
            var hit = Physics2D.Raycast(origin, Vector2.down, 40f, 1 << 6);
            Vector3 floor = hit.collider != null ? (Vector3)hit.point + Vector3.up * 0.9f : (Vector3)origin;
            for (int i = 0; i < cores; i++)
                ItemPickup.Spawn(ItemKind.Core, floor + Vector3.right * (i - (cores - 1) * .5f) * 1.2f);
        }
    }

    // Piezas del ARCO DE PLASMA: una en cada nivel, en un lugar fijo. Se colocan solas al cargar el nivel
    // (no hace falta reconstruir el mapa) y no vuelven a salir si ya se recogieron.
    //  · CÉLULA DE PLASMA: Nivel 1, junto al refugio de Orin (después de Atlas).
    //  · LENTE DE ENFOQUE: Nivel 2, en la sala de servidores (después de Aeris, antes del Rex).
    internal static class PiezasPlasma
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Loaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += Loaded;
            Loaded(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), UnityEngine.SceneManagement.LoadSceneMode.Single);
        }

        private static void Loaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (mode != UnityEngine.SceneManagement.LoadSceneMode.Single) return;
            if (scene.name.StartsWith("Nivel_01")) Colocar(BraceletProgress.Celula, new Vector3(446.5f, 8.9f, 0f));
            else if (scene.name.StartsWith("Nivel_02")) Colocar(BraceletProgress.Lente, new Vector3(262f, 8.9f, 0f));
        }

        private static void Colocar(string id, Vector3 donde)
        {
            var go = new GameObject("Pieza_" + id);
            go.transform.position = donde;
            go.AddComponent<ItemPickup>().Configure(ItemKind.Pieza, id);
            // brillo cian para que se note que es algo especial
            var luz = go.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            luz.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
            luz.color = new Color(0.35f, 0.95f, 1f);
            luz.intensity = 1.1f;
            luz.pointLightOuterRadius = 3f;
        }
    }
}
