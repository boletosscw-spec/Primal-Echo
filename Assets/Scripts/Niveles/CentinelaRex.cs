using UnityEngine;
using UnityEngine.SceneManagement;

namespace PrimalEcho
{
    // CENTINELA REX · jefe final (hojas en Assets/Resources/CentinelaRex).
    // Aparece solo en el Templo de Némesis, delante de la salida, y la salida queda cerrada hasta vencerlo.
    //
    // Cómo pelea:
    //  · Cerca y de frente: MORDIDA.
    //  · Si Kael se le pone detrás: COLETAZO (barrido bajo a ambos lados; se esquiva saltando).
    //  · Lejos: GRUÑIDO de aviso -> EMBESTIDA -> COLETAZO al frenar.
    //  · Si Kael se queda quieto tensando el arco, lo castiga con la embestida aunque esté a media distancia.
    //  · Tarda un instante en girarse: rodearlo abre una ventana, pero responde con la cola.
    //  · Cada cierto daño se tambalea y contraataca.
    //  · Con media vida entra en FURIA: avisa menos tiempo, corre más y descansa menos.
    // No se le puede empujar ni aturdir a golpes, y vuelve a su sitio con la vida llena si Kael muere.
    // Al despertar se cierra una compuerta detrás de Kael: no se puede salir de la sala hasta vencerlo.
    // Sonidos: rex_rugido, rex_grunido, rex_paso, rex_mordida, rex_coletazo, rex_embestida, rex_frenar,
    // rex_dano, rex_aturdido y rex_muerte (Resources/Sonidos; sin archivo se usan los sintetizados).
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D), typeof(EnemyHealth))]
    public sealed class CentinelaRex : MonoBehaviour
    {
        private enum State { Dormant, Roar, Approach, Bite, Growl, Charge, Brake, Tail, Recover, Stagger }
        private enum Clip { Idle, Caminar, Embestida, Frenar, Coletazo, Mordida, Rugido, Gruñido, Aturdido, Dañado, Muerte }

        // Hojas nuevas: Assets/Resources/CentinelaRex/Rex_<nombre>.png, una fila, cuadros de 512×296 mirando a la derecha
        private static readonly string[] ClipNames = { "Idle", "Caminar", "Embestida", "Frenar", "Coletazo", "Mordida", "Rugido", "Gruñido", "Aturdido", "Dañado", "Muerte" };
        private const float FrameWidth = 512f, FrameHeight = 296f;
        private const float PixelsPerUnit = 78f;      // cuerpo ≈ 6 unidades de largo y 3.2 de alto
        private const float FeetPivot = 12f / 296f;   // los pies están a 12 px del borde inferior
        private const int TerrainLayer = 6;
        private static bool quitting;

        [SerializeField, Min(1)] private int maxHealth = 60;
        [SerializeField, Min(1)] private int attackDamage = 2;
        [SerializeField, Min(0f)] private float wakeRange = 12f;
        [Header("Movimiento")]
        [SerializeField, Min(0f)] private float walkSpeed = 2.2f;
        [SerializeField, Min(0f)] private float runSpeed = 5f;
        [SerializeField, Min(0f)] private float turnDelay = 0.35f;
        [Header("Mordida")]
        [SerializeField, Min(0f)] private float biteRange = 1.6f;
        [SerializeField, Min(0.1f)] private float biteSeconds = 0.7f;
        [Header("Gruñido + embestida")]
        [SerializeField, Min(0.1f)] private float growlSeconds = 0.8f;
        [SerializeField, Min(0f)] private float chargeSpeed = 14f;
        [SerializeField, Min(0.1f)] private float chargeSeconds = 1.1f;
        [SerializeField, Min(0f)] private float chargeMinGap = 4.5f;
        [SerializeField, Min(0f)] private float chargeCooldown = 3.5f;
        [Header("Coletazo")]
        [SerializeField, Min(0f)] private float tailRange = 3f;
        [SerializeField, Min(0.1f)] private float tailSeconds = 0.75f;
        [Header("Aguante")]
        [SerializeField, Min(0f)] private float recoverSeconds = 0.7f;
        [SerializeField, Min(1)] private int staggerEvery = 12;

        private Rigidbody2D body;
        private BoxCollider2D box;
        private EnemyHealth health;
        private SpriteRenderer sprite;
        private Sprite[][] clips;
        private Transform player;
        private Collider2D playerCollider;
        private KaelHealth playerHealth;
        private KaelShooter playerShooter;
        private KaelRespawn playerRespawn;
        private Collider2D goal;
        private Vector3 home;
        private State state = State.Dormant;
        private int facing = -1, chargeDir = -1, lastHealth, damageTaken;
        private float timer, duration = 1f, behindTime, nextCharge, flashUntil, moveSpeed;
        private bool hitDone, engaged, furyRoared, dazed, sfxDone;
        private Texture2D pixel;
        private float pasoT, ultimoDano;
        // Compuerta que se cierra detrás de Kael al empezar la pelea (como en las salas de Atlas y Aeris)
        private CompuertaNemesis compuerta;
        private int ladoEntrada;
        private bool compuertaCerrada;

        private bool Furious => health != null && health.Remaining * 2 <= maxHealth;
        /// <summary>¿Está peleando contra Kael? (lo usa la música para el tema del jefe)</summary>
        public bool Engaged => engaged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            quitting = false;
            Application.quitting += () => quitting = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            TrySpawn();
            SceneManager.sceneLoaded += (_, __) => TrySpawn();
        }

        // Coloca al jefe delante de la meta del último nivel y despeja esa plataforma de otros enemigos.
        private static void TrySpawn()
        {
            if (!SceneManager.GetActiveScene().name.Contains("Templo")) return;
            if (FindAnyObjectByType<CentinelaRex>(FindObjectsInactive.Include) != null) return;
            // Al continuar en un checkpoint después de vencerlo, ya no vuelve a salir
            if (SincronizacionPartida.Restaurado && SincronizacionPartida.ObtenerJefesDerrotados().Contains("CentinelaRex")) return;
            var levelGoal = FindAnyObjectByType<LevelGoal>();
            // Nivel 2 nuevo: el constructor pone el marcador "Vista_Centinela_Rex" en su sala (la salida ahora está
            // después de NÉMESIS, así que el Rex ya no cierra la salida: al vencerlo abre la compuerta hacia NÉMESIS)
            var marca = GameObject.Find("Vista_Centinela_Rex");
            if (levelGoal == null && marca == null) return;

            Vector2 g = levelGoal != null ? (Vector2)levelGoal.transform.position : Vector2.zero;
            Vector2 spot = marca != null ? (Vector2)marca.transform.position : new Vector2(g.x - 9f, g.y - 1.5f);
            // Si en la escena está el marcador "Vista_Centinela_Rex", el jefe aparece donde lo hayas puesto
            if (SoloVistaEditor.RexSpot.HasValue && SoloVistaEditor.RexScene == SceneManager.GetActiveScene().name)
                spot = SoloVistaEditor.RexSpot.Value;
            var hit = Physics2D.Raycast(spot + Vector2.up * 2.5f, Vector2.down, 12f, 1 << TerrainLayer);
            if (hit.collider != null) spot = hit.point;

            foreach (var enemy in FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (enemy.GetComponent<JefeBase>() != null) continue;   // nunca borra a otro jefe (p. ej. NÉMESIS)
                Vector2 p = enemy.transform.position;
                if (Mathf.Abs(p.x - spot.x) < 26f && Mathf.Abs(p.y - spot.y) < 9f) Destroy(enemy.gameObject);
            }
            // El jefe pelea solo: si su sala era una emboscada, se desactiva (sin compuertas ni enemigos extra)
            foreach (var arena in FindObjectsByType<ArenaLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (Mathf.Abs(arena.transform.position.x - spot.x) < 30f) Destroy(arena.gameObject);

            var go = new GameObject("Centinela_Rex");
            go.transform.position = new Vector3(spot.x, spot.y + 0.02f, 0f);
            var rex = go.AddComponent<CentinelaRex>();
            if (marca == null && levelGoal != null)
            {
                rex.goal = levelGoal.GetComponent<Collider2D>();
                if (rex.goal != null) rex.goal.enabled = false; // la salida se abre al vencerlo
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            box = GetComponent<BoxCollider2D>();
            health = GetComponent<EnemyHealth>();
            body.gravityScale = 3f; body.mass = 60f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            box.size = new Vector2(3f, 2.6f);
            box.offset = new Vector2(0f, 1.3f);
            health.SetHealth(maxHealth);
            lastHealth = maxHealth;
            home = transform.position;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            sprite = visual.AddComponent<SpriteRenderer>();
            sprite.sortingOrder = 8; // por encima de la decoración del mapa (5), por debajo de Kael (10)

            // Tocarlo también hace daño
            var hurt = new GameObject("Golpe");
            hurt.transform.SetParent(transform, false);
            var hurtBox = hurt.AddComponent<BoxCollider2D>();
            hurtBox.isTrigger = true; hurtBox.size = box.size * 0.9f; hurtBox.offset = box.offset;
            hurt.AddComponent<ContactHazard>();

            var sheets = Resources.LoadAll<Texture2D>("CentinelaRex");
            clips = new Sprite[ClipNames.Length][];
            for (int i = 0; i < clips.Length; i++) clips[i] = Load(sheets, ClipNames[i]);
            if (clips[0] != null) sprite.sprite = clips[0][0];
            pixel = Texture2D.whiteTexture;
        }

        private void Start()
        {
            var tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged == null) return;
            player = tagged.transform;
            playerCollider = tagged.GetComponent<Collider2D>();
            playerHealth = tagged.GetComponent<KaelHealth>();
            playerShooter = tagged.GetComponent<KaelShooter>();
            playerRespawn = tagged.GetComponent<KaelRespawn>();
            if (playerRespawn != null) playerRespawn.Respawned += ResetFight;
            var kaelSprite = tagged.GetComponentInChildren<SpriteRenderer>();
            if (kaelSprite != null)
            {
                sprite.sharedMaterial = kaelSprite.sharedMaterial;
                sprite.sortingLayerID = kaelSprite.sortingLayerID;
            }
            foreach (var c in tagged.GetComponentsInChildren<Collider2D>()) Physics2D.IgnoreCollision(box, c);
        }

        // Kael murió: el jefe vuelve a su sitio con la vida llena
        private void ResetFight()
        {
            health.SetHealth(maxHealth);
            lastHealth = maxHealth; damageTaken = 0;
            body.linearVelocity = Vector2.zero;
            transform.position = home;
            engaged = false; furyRoared = false; dazed = false; state = State.Dormant; facing = -1;
            QuitarCompuerta(); // Kael reaparece en el checkpoint: la sala se vuelve a abrir
        }

        private void Sonido(string nombre, float volumen, float tono = 1f) => Sonidos.Play(nombre, volumen, tono, transform.position);

        // ---------------- Compuerta de la sala ----------------

        /// <summary>Al empezar la pelea: compuerta detrás de Kael (del lado por donde entró).</summary>
        private void PrepararCompuerta()
        {
            if (compuerta != null || player == null) return;
            ladoEntrada = player.position.x >= transform.position.x ? 1 : -1;
            float x = player.position.x + ladoEntrada * 2.6f;
            var hit = Physics2D.Raycast(new Vector2(x, player.position.y + 1f), Vector2.down, 12f, 1 << TerrainLayer);
            float piso = hit.collider != null ? hit.point.y : home.y;
            compuerta = CompuertaNemesis.Crear(x, piso, cerrada: false);
            compuertaCerrada = false;
        }

        /// <summary>Baja la compuerta en cuanto Kael quedó del lado de adentro (así nunca le cae encima).</summary>
        private void VigilarCompuerta()
        {
            if (compuerta == null || compuertaCerrada || player == null) return;
            float adentro = (compuerta.transform.position.x - player.position.x) * ladoEntrada;
            if (adentro > 1.2f)
            {
                compuertaCerrada = true;
                compuerta.Cerrar();
            }
        }

        private void QuitarCompuerta(bool abrirAnimada = false)
        {
            if (compuerta == null) return;
            if (abrirAnimada && compuertaCerrada) { compuerta.Abrir(); Destroy(compuerta.gameObject, 3f); }
            else Destroy(compuerta.gameObject);
            compuerta = null; compuertaCerrada = false;
        }

        private void Begin(State next, float seconds)
        {
            state = next; timer = duration = Mathf.Max(0.05f, seconds); hitDone = false; sfxDone = false;
            switch (next)
            {
                case State.Roar:
                    bool furia = Furious && furyRoared;
                    Sonido(furia ? "rex_rugido_furia" : "rex_rugido", 1f, furia ? 0.95f : 1f);
                    Sacudida.Hacer(furia ? 1.8f : 1.3f, furia ? 0.9f : 0.7f);
                    Vibracion.Pulso(0.6f, 0.3f, 0.5f);
                    break;
                case State.Growl: Sonido("rex_grunido", 0.85f); break;
                case State.Charge: Sonido("rex_embestida", 0.9f); Sacudida.Hacer(0.7f, 0.2f); break;
                case State.Brake: Sonido("rex_frenar", 0.8f); break;
                case State.Stagger: Sonido("rex_dano", 0.8f, 0.8f); Sonido("rex_aturdido", 0.5f, 0.7f); break;
            }
        }

        private bool FloorAhead(int dir, Bounds b) =>
            Physics2D.Raycast(new Vector2(b.center.x + dir * (b.extents.x + 0.3f), b.min.y + 0.3f), Vector2.down, 1.3f, 1 << TerrainLayer);

        private bool WallAhead(int dir, Bounds b) =>
            Physics2D.Raycast(b.center, Vector2.right * dir, b.extents.x + 0.2f, 1 << TerrainLayer);

        private bool CanRun(int dir, Bounds b) => FloorAhead(dir, b) && !WallAhead(dir, b);

        private void Strike(Bounds zone)
        {
            if (hitDone || playerCollider == null || playerHealth == null) return;
            if (!zone.Intersects(playerCollider.bounds)) return;
            hitDone = true;
            playerHealth.Hit(attackDamage, transform.position);
        }

        private void FixedUpdate()
        {
            Bounds b = box.bounds;
            float dx = 0f, dy = 0f, gap = 99f;
            if (player != null)
            {
                dx = player.position.x - b.center.x;
                dy = player.position.y - b.min.y;
                float playerHalf = playerCollider != null ? playerCollider.bounds.extents.x : 0.25f;
                gap = Mathf.Abs(dx) - b.extents.x - playerHalf;
            }
            int toPlayer = dx >= 0f ? 1 : -1;
            bool fury = Furious;
            float tempo = fury ? 0.65f : 1f; // en furia todo avisa y descansa menos
            timer -= Time.fixedDeltaTime;
            float progress = 1f - Mathf.Clamp01(timer / duration);
            float vx = 0f;

            // Daño recibido: destello y, cada cierto daño, se tambalea (salvo en pleno ataque)
            int remaining = health.Remaining;
            if (remaining < lastHealth)
            {
                damageTaken += lastHealth - remaining;
                flashUntil = Time.time + 0.09f;
                if (Time.time - ultimoDano > 0.15f) { ultimoDano = Time.time; Sonido("rex_dano", 0.45f, Random.Range(0.95f, 1.1f)); }
                if (state == State.Dormant) PrepararCompuerta();
                if (state == State.Dormant) { engaged = true; facing = toPlayer; Begin(State.Roar, growlSeconds); }
                else if (damageTaken >= staggerEvery && (state == State.Approach || state == State.Recover || state == State.Bite))
                {
                    damageTaken = 0;
                    Begin(State.Stagger, 0.45f);
                }
            }
            lastHealth = remaining;

            // Al llegar a media vida ruge una vez para avisar que entra en FURIA
            if (fury && !furyRoared && (state == State.Approach || state == State.Recover))
            {
                furyRoared = true; facing = toPlayer;
                Begin(State.Roar, 1.1f);
            }

            switch (state)
            {
                case State.Dormant:
                    if (player != null && Mathf.Abs(dx) < wakeRange && Mathf.Abs(dy) < 6f)
                    {
                        engaged = true; facing = toPlayer;
                        PrepararCompuerta();
                        Begin(State.Roar, growlSeconds + 0.3f);
                    }
                    break;

                case State.Roar:
                    if (timer <= 0f) { state = State.Approach; nextCharge = Time.time + 1f; }
                    break;

                case State.Approach:
                    if (player == null || (!compuertaCerrada && (Mathf.Abs(dx) > 24f || Mathf.Abs(dy) > 10f))) { engaged = false; state = State.Dormant; QuitarCompuerta(); break; }
                    if (toPlayer != facing)
                    {
                        // Kael está detrás: si está a tiro, coletazo; si no, tarda un instante en girarse
                        if (gap < tailRange) { Begin(State.Tail, tailSeconds * tempo); break; }
                        behindTime += Time.fixedDeltaTime;
                        if (behindTime >= turnDelay * tempo) { facing = toPlayer; behindTime = 0f; }
                        break;
                    }
                    behindTime = 0f;
                    if (gap <= biteRange && dy < 3.2f) { Begin(State.Bite, biteSeconds * tempo); break; }
                    bool bowThreat = playerShooter != null && playerShooter.Rooted;
                    if (Time.time >= nextCharge && (gap > chargeMinGap || (bowThreat && gap > 2.5f)))
                    {
                        Begin(State.Growl, growlSeconds * tempo);
                        break;
                    }
                    if (CanRun(facing, b)) vx = facing * (gap > 3f ? runSpeed * (fury ? 1.25f : 1f) : walkSpeed);
                    break;

                case State.Bite: // el golpe cae a mitad de la animación
                    if (!sfxDone && progress > 0.32f) { sfxDone = true; Sonido("rex_mordida", 0.9f); }
                    if (progress > 0.4f && progress < 0.7f)
                        Strike(new Bounds(new Vector3(b.center.x + facing * (b.extents.x + 1f), b.min.y + 1.4f, 0f), new Vector3(2.4f, 2.8f, 10f)));
                    if (timer <= 0f) { Begin(State.Recover, recoverSeconds * 0.5f * tempo); dazed = false; }
                    break;

                case State.Growl: // aviso: sigue a Kael con la mirada y fija la dirección al final
                    if (progress < 0.8f) facing = toPlayer;
                    if (timer <= 0f) { chargeDir = facing; Begin(State.Charge, chargeSeconds); }
                    break;

                case State.Charge:
                    vx = chargeDir * chargeSpeed * (fury ? 1.15f : 1f);
                    Strike(b);
                    bool passed = dx * chargeDir < -3f; // ya rebasó a Kael
                    if (timer <= 0f || passed || !CanRun(chargeDir, b))
                    {
                        vx = 0f;
                        nextCharge = Time.time + chargeCooldown * tempo;
                        Begin(State.Brake, 0.3f * tempo); // derrapa y luego remata con la cola
                    }
                    break;

                case State.Brake: // derrape: va perdiendo velocidad
                    if (CanRun(chargeDir, b)) vx = chargeDir * chargeSpeed * 0.35f * Mathf.Clamp01(timer / duration);
                    if (timer <= 0f) Begin(State.Tail, tailSeconds * tempo);
                    break;

                case State.Tail: // barrido bajo a los dos lados: se esquiva saltando
                    if (!sfxDone && progress > 0.42f) { sfxDone = true; Sonido("rex_coletazo", 0.9f); }
                    if (progress > 0.5f && progress < 0.8f)
                        Strike(new Bounds(new Vector3(b.center.x, b.min.y + 0.7f, 0f), new Vector3(b.size.x + 5f, 1.4f, 10f)));
                    if (timer <= 0f) { Begin(State.Recover, recoverSeconds * tempo); dazed = true; } // queda aturdido: ventana para pegarle
                    break;

                case State.Recover: // ventana para pegarle
                    if (timer <= 0f) state = State.Approach;
                    break;

                case State.Stagger:
                    if (timer <= 0f)
                    {
                        if (gap < tailRange) Begin(State.Tail, tailSeconds * tempo); // contraataca
                        else { state = State.Approach; nextCharge = Time.time; }
                    }
                    break;
            }

            moveSpeed = Mathf.Abs(vx);
            body.linearVelocity = new Vector2(vx, body.linearVelocity.y);

            // Pisadas: más seguidas cuanto más rápido va; en la embestida retumba la cámara
            if (moveSpeed > 0.1f)
            {
                pasoT -= Time.fixedDeltaTime;
                if (pasoT <= 0f)
                {
                    bool carga = state == State.Charge;
                    pasoT = carga ? 0.17f : moveSpeed > walkSpeed + 0.5f ? 0.3f : 0.5f;
                    Sonido("rex_paso", carga ? 0.75f : 0.5f, Random.Range(0.9f, 1.05f));
                    if (carga) Sacudida.Hacer(0.45f, 0.1f);
                }
            }
            else pasoT = 0.05f;

            VigilarCompuerta();
        }

        private void Update()
        {
            if (sprite == null || clips == null) return;
            Vector3 s = sprite.transform.localScale;
            s.x = Mathf.Abs(s.x) * facing; // el sprite mira a la derecha
            sprite.transform.localScale = s;
            sprite.color = Time.time < flashUntil ? new Color(1f, 0.45f, 0.4f, 1f)
                : Furious ? new Color(1f, 0.86f, 0.82f, 1f) : Color.white;

            Clip clip = Clip.Idle; bool once = false; float fps = 7f;
            switch (state)
            {
                case State.Roar: clip = Clip.Rugido; once = true; break;
                case State.Growl: clip = Clip.Gruñido; once = true; break;
                case State.Approach:
                    if (moveSpeed > walkSpeed + 0.5f) { clip = Clip.Caminar; fps = 14f; }
                    else if (moveSpeed > 0.1f) { clip = Clip.Caminar; fps = 9f; }
                    break;
                case State.Bite: clip = Clip.Mordida; once = true; break;
                case State.Charge: clip = Clip.Embestida; fps = 14f; break;
                case State.Brake: clip = Clip.Frenar; once = true; break;
                case State.Tail: clip = Clip.Coletazo; once = true; break;
                case State.Recover: if (dazed) { clip = Clip.Aturdido; fps = 8f; } break;
                case State.Stagger: clip = Clip.Dañado; once = true; break;
            }
            Sprite[] frames = clips[(int)clip] ?? clips[0];
            if (frames == null) return;
            int index = once
                ? Mathf.Min(frames.Length - 1, (int)((1f - Mathf.Clamp01(timer / duration)) * frames.Length))
                : (int)(Time.time * fps) % frames.Length;
            sprite.sprite = frames[index];
        }

        // Barra de vida mientras dura la pelea
        private void OnGUI()
        {
            if (!engaged || health == null || pixel == null) return;
            if (Event.current.type != EventType.Repaint) return;
            HudEstilo.BarraJefe(Furious ? "CENTINELA REX - FURIA" : "CENTINELA REX", (float)health.Remaining / maxHealth,
                Furious ? new Color(1f, 0.35f, 0.2f) : new Color(0.25f, 0.85f, 1f));
        }

        private void OnDestroy()
        {
            if (playerRespawn != null) playerRespawn.Respawned -= ResetFight;
            if (quitting || !gameObject.scene.isLoaded) return;
            if (ReferenceEquals(health, null) || health.Remaining > 0) { QuitarCompuerta(); return; }
            Sonidos.Play("rex_muerte", 1f, 1f, transform.position);
            Sacudida.Hacer(2.2f, 1f);
            QuitarCompuerta(abrirAnimada: true);   // vencido: se vuelve a abrir la sala
            if (goal != null) goal.enabled = true; // vencido: se abre la salida
            Nemesis.AbrirPuertaDelRex();           // (Nivel 2 nuevo) se abre el paso a la cámara de NÉMESIS
            SincronizacionPartida.RegistrarJefeDerrotado("CentinelaRex");

            Sprite[] death = clips != null ? clips[(int)Clip.Muerte] : null;
            if (death == null) return;
            var go = new GameObject("Centinela_Rex_Restos");
            go.transform.position = transform.position;
            go.transform.localScale = new Vector3(facing, 1f, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = death[0];
            if (sprite != null)
            {
                renderer.sortingLayerID = sprite.sortingLayerID;
                renderer.sortingOrder = sprite.sortingOrder - 1;
                renderer.sharedMaterial = sprite.sharedMaterial;
            }
            go.AddComponent<CentinelaRestos>().Init(renderer, death, 7f, transform.position.y, 6f);
        }

        // Busca Rex_<clip> comparando nombres normalizados (así la ñ funciona aunque el archivo venga en otra forma Unicode)
        private static Sprite[] Load(Texture2D[] sheets, string clip)
        {
            string wanted = ("Rex_" + clip).Normalize(System.Text.NormalizationForm.FormC);
            Texture2D texture = null;
            foreach (var t in sheets)
                if (t != null && t.name.Normalize(System.Text.NormalizationForm.FormC) == wanted) { texture = t; break; }
            if (texture == null)
            {
                Debug.LogWarning("Centinela Rex: falta la hoja Assets/Resources/CentinelaRex/Rex_" + clip + ".png");
                return null;
            }
            texture.filterMode = FilterMode.Point;
            // El número de cuadros sale del ancho de la hoja (cuadros de 512×296)
            int count = Mathf.Max(1, Mathf.RoundToInt(texture.width / (texture.height * FrameWidth / FrameHeight)));
            float width = (float)texture.width / count;
            float ppu = PixelsPerUnit * width / FrameWidth; // por si Unity redujo la textura
            var frames = new Sprite[count];
            for (int i = 0; i < count; i++)
                frames[i] = Sprite.Create(texture, new Rect(i * width, 0f, width, texture.height),
                    new Vector2(0.5f, FeetPivot), ppu, 0, SpriteMeshType.FullRect);
            return frames;
        }
    }
}
