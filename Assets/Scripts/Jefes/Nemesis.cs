using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PrimalEcho
{
    // NÉMESIS · la IA de la base (jefe final del Nivel 2). No tiene cuerpo: la sala ES el enemigo.
    // Su "cara" es el OJO incrustado en la pared del fondo de la cámara del núcleo. Solo se le puede dañar cuando
    // el ojo está ABIERTO; el resto del tiempo usa la base para atacar.
    //
    //  FASE 1 · PROTOCOLO DE PURGA (100-65 %)
    //     El ojo está blindado. Hay 3 NODOS de energía (dos en el piso y uno en la plataforma del centro):
    //     cada nodo que Kael destruye le quita un buen pedazo de vida. Mientras tanto la sala ataca:
    //       · LÁSER BAJO a ras de suelo (se salta) o LÁSER ALTO a la altura de las plataformas (quédate abajo).
    //       · PURGA DEL PISO: tramos del piso parpadean y se electrifican (sube a las plataformas).
    //       · DISPAROS del ojo apuntados a Kael (el destello de Kiro los rompe).
    //  FASE 2 · ECOS (65-30 %)
    //     Proyecta hologramas de los jefes que Kael ya venció, usando su memoria:
    //       · ECO DEL REX: gruñe en una orilla y embiste a ras de suelo (sáltalo).
    //       · ECO DE AERIS: marca una línea roja desde una esquina de arriba y se lanza en picada.
    //       · ECO DE ATLAS: aparece debajo de Kael, pisotea y suelta dos ondas por el piso (sáltalas).
    //     Después de cada eco el ojo se ABRE unos segundos: ventana para dispararle (en diagonal desde el piso,
    //     o saltando desde la plataforma del centro).
    //  FASE 3 · SOBRECARGA (30-0 %)
    //     Todo más rápido y combinado. Cada tanto carga un APAGÓN que electrifica toda la sala:
    //     hay que usar el DESTELLO de Kiro (RB / Q) mientras carga. Si Kiro lo bloquea, NÉMESIS se sobrecarga:
    //     queda expuesto y recibe el doble de daño. Si no, el apagón quita 2 corazones.
    //
    // Aparece en el marcador "Vista_Nemesis" (lo pone el constructor del Nivel 2). Controla dos compuertas:
    // la de la sala del Rex (se abre al vencer al Rex) y la de la cámara (se cierra al empezar la pelea).
    // La salida del nivel se abre al vencerlo. No necesita hojas de sprites: el ojo, los láseres y los nodos
    // se dibujan por código; los ecos usan las hojas de Atlas, Aeris y el Rex en color holograma.
    public sealed class Nemesis : JefeBase
    {
        private enum Estado { Dormido, Intro, Elegir, Laser, Purga, Disparo, Eco, OjoAbierto, ApagonCarga, Sobrecargado, Transicion, Muerte }

        [SerializeField] private float mitadArena = 13.6f;
        [SerializeField] private float[] descanso = { 1.0f, 0.8f, 0.55f };

        private Estado estado = Estado.Dormido;
        private float timer, duracion = 1f, piso, techo;
        private bool hecho, bloqueado, permitirNodo, avisoBlindado, avisoOjo, avisoApagon;
        private int paso, ataques, ultimoEco = -1;
        private readonly List<EnemyHealth> nodos = new List<EnemyHealth>();
        private SpriteRenderer brillo, iris, pupila, parpadoArriba, parpadoAbajo, escudo, oscuridad;
        private Transform pupilaT;
        private float apertura;              // 0 = cerrado, 1 = abierto
        private CompuertaNemesis puertaRex, puertaArena;
        // Arte de ChatGPT (Assets/Resources/Jefes/Nemesis). Si falta, se dibuja el ojo por código como antes.
        private SpriteRenderer marco, ojo;
        private Sprite[] sCerrado, sAbrir, sAbierto, sDanado, sCargar, sSobrecarga, sMuerte;
        private bool conArte;
        private float golpeHasta, cambioOjo;
        private bool ojoAbiertoAntes;
        private const float PpuOjo = 512f / 4.6f;      // el cuadro de 512 px mide 4.6 unidades (el marco ~4 de alto)
        private Collider2D salida;
        private static Nemesis actual;

        protected override string Carpeta => "Nemesis";
        protected override string NombreVisible => "NÉMESIS";
        protected override float AltoVisual => 3f;
        protected override Vector2 TamanoCuerpo => new Vector2(3f, 3f);
        protected override Color ColorMarcador => new Color(0.8f, 0.2f, 0.2f);
        protected override float[] Umbrales => new[] { 0.65f, 0.3f };
        protected override string NombreFase => fase == 1 ? "PROTOCOLO DE PURGA" : fase == 2 ? "ECOS" : "SOBRECARGA";
        protected override bool DanaAlContacto => false;

        private float ArenaMin => home.x - mitadArena;
        private float ArenaMax => home.x + mitadArena;
        private Vector2 Ojo => home;
        private Vector2 CentroKael => Kael + Vector2.up * 1.2f;

        // ---------------- Aparición ----------------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Instalar()
        {
            IntentarAparecer();
            SceneManager.sceneLoaded += (_, __) => IntentarAparecer();
        }

        private static void IntentarAparecer()
        {
            if (FindAnyObjectByType<Nemesis>(FindObjectsInactive.Include) != null) return;
            var marca = GameObject.Find("Vista_Nemesis");
            if (marca == null) return;
            var go = new GameObject("NEMESIS_Nucleo");
            go.transform.position = marca.transform.position;
            go.AddComponent<Nemesis>();
        }

        /// <summary>Lo llama el Centinela Rex al morir: se abre la compuerta hacia la cámara de NÉMESIS.</summary>
        public static void AbrirPuertaDelRex()
        {
            if (actual != null && actual.puertaRex != null) actual.puertaRex.Abrir();
        }

        // ---------------- Ciclo de vida ----------------

        protected override void Awake()
        {
            maxHealth = 120;
            attackDamage = 1;
            base.Awake();
            actual = this;
            body.gravityScale = 0f;
            body.bodyType = RigidbodyType2D.Kinematic;
            box.offset = Vector2.zero;   // la caja va centrada en el ojo
            piso = SueloBajo(new Vector2(home.x - mitadArena + 0.6f, home.y), 20f);
            var hit = Physics2D.Raycast(Ojo + Vector2.up * 1.8f, Vector2.up, 20f, 1 << TerrainLayer);
            techo = hit.collider != null ? hit.point.y : home.y + 6f;
            CrearOjo();
            puertaRex = CompuertaNemesis.Crear(ArenaMin - 4.0f, piso, cerrada: true);
            puertaArena = CompuertaNemesis.Crear(ArenaMin - 0.4f, piso, cerrada: false);
            BarraEco.Usado += AlUsarDestello;
            EnemyHealth.Died += AlMorirAlgo;
        }

        protected override void Start()
        {
            base.Start();
            var goal = FindAnyObjectByType<LevelGoal>();
            if (goal != null) { salida = goal.GetComponent<Collider2D>(); if (salida != null) salida.enabled = false; }
            // Si al continuar la partida el Rex ya estaba vencido, la compuerta de su sala empieza abierta
            if (SincronizacionPartida.ObtenerJefesDerrotados().Contains("CentinelaRex")
                && FindAnyObjectByType<CentinelaRex>() == null) puertaRex.Abrir(instantaneo: true);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            BarraEco.Usado -= AlUsarDestello;
            EnemyHealth.Died -= AlMorirAlgo;
            if (actual == this) actual = null;
            if (puertaRex != null) Destroy(puertaRex.gameObject);
            if (puertaArena != null) Destroy(puertaArena.gameObject);
            if (BarraEco.AvisoCentral != null && estado == Estado.ApagonCarga) BarraEco.AvisoCentral = null;
        }

        private void Cambiar(Estado e, float segundos)
        {
            estado = e; timer = duracion = Mathf.Max(0.05f, segundos); hecho = false; paso = 0;
        }

        private void Sonido(string n, float v, float tono = 1f) => Sonidos.Play(n, v, tono, (Vector3)Ojo);

        /// <summary>NÉMESIS habla: muestra la línea y suena su voz sintética. 'extra' se muestra después (p. ej. el consejo de Kiro).</summary>
        private void Hablar(string frase, float segundos, string extra = null)
        {
            LevelHUD.Notify("NÉMESIS: \"" + frase + "\"" + (string.IsNullOrEmpty(extra) ? "" : "  ·  " + extra), segundos);
            Sonidos.Voz("nemesis", frase);
        }

        private bool dijoGolpe, dijoBloqueo;

        protected override void Despertar()
        {
            if (engaged || muerto) return;
            base.Despertar();
            puertaArena.Cerrar();
            Sonido("nemesis_despertar", 1f);
            Sacudida.Hacer(1.6f, 0.8f);
            Hablar("Llegaste lejos, humano. Pero aquí no hay nada que golpear... yo SOY esta base.", 5f);
            Cambiar(Estado.Intro, 2.6f);
            CrearNodos();
        }

        protected override void ReiniciarPelea()
        {
            if (muerto) return;
            base.ReiniciarPelea();      // vida llena y borra nodos, rayos y ecos (todo se registró)
            nodos.Clear();
            puertaArena.Abrir();
            if (estado != Estado.Dormido) Hablar("Otro intento fallido. Puedo esperar.", 3.5f);
            if (estado == Estado.ApagonCarga) BarraEco.AvisoCentral = null;
            estado = Estado.Dormido; ataques = 0; apertura = 0f;
            if (oscuridad != null) oscuridad.color = Color.clear;
        }

        // ---------------- Daño ----------------

        protected override int FiltrarGolpe(int dano, Vector2 impulso)
        {
            if (muerto) return 0;
            if (permitirNodo) return dano;                       // un nodo destruido
            if (EnTransicion || estado == Estado.Transicion || estado == Estado.Intro) return 0;
            if (estado == Estado.Sobrecargado) { Golpeado(); return dano * 2; }
            if (fase >= 2 && estado == Estado.OjoAbierto) { Golpeado(); return dano; }
            // blindado
            Sonidos.Play("nemesis_bloqueo", 0.5f, 1f, (Vector3)Ojo);
            if (escudo != null) escudo.color = new Color(0.4f, 0.95f, 1f, 0.7f);
            if (!avisoBlindado && fase == 1) { avisoBlindado = true; LevelHUD.Notify("Kiro: ¡El ojo está blindado! Destruye los 3 NODOS de energía", 4f); }
            return 0;
        }

        private void Golpeado()
        {
            golpeHasta = Time.time + 0.3f;
            Sonido("nemesis_dano", 0.7f, Random.Range(0.9f, 1.15f));
            if (!dijoGolpe && fase >= 2) { dijoGolpe = true; Hablar("Error... daño en el núcleo. Recalculando.", 3f); }
            ArteNemesis.Efecto("Impacto", 128, 128f / 1.6f, Ojo + Random.insideUnitCircle * 0.8f, 18f, 13);
            if (Random.value < 0.5f) ArteNemesis.Efecto("Chispas", 128, 128f / 1.4f, Ojo + Random.insideUnitCircle * 1.2f, 16f, 13);
        }

        public override void Aturdir(float segundos)
        {
            // El destello de Kiro cerca del ojo alarga la ventana en que está abierto
            if (muerto || !engaged) return;
            if (estado == Estado.OjoAbierto) timer = Mathf.Max(timer, Mathf.Min(segundos, 1.2f));
        }

        private void AlMorirAlgo(EnemyHealth e)
        {
            if (e == null || !nodos.Contains(e) || muerto) return;
            nodos.Remove(e);
            NodoNemesis.Restos(e.transform.position, this);
            Sonido("nemesis_nodo", 0.85f);
            Sacudida.Hacer(1.2f, 0.3f);
            permitirNodo = true;
            try { health.Hit(Mathf.CeilToInt(maxHealth * 0.35f / 3f) + 1, Vector2.zero); }
            finally { permitirNodo = false; }
            if (nodos.Count > 0 && !muerto && fase == 1)
                LevelHUD.Notify("Kiro: ¡Un nodo menos! Quedan " + nodos.Count, 2.5f);
        }

        private void AlUsarDestello()
        {
            if (estado == Estado.ApagonCarga && timer < duracion * 0.8f) bloqueado = true;
        }

        protected override void AlCambiarFase(int nueva)
        {
            Cambiar(Estado.Transicion, SegundosTransicion + 0.6f);
            Sonido("nemesis_fase", 0.9f, nueva == 3 ? 0.85f : 1f);
            Sonido("nemesis_sobrecarga", 0.6f);
            Sacudida.Hacer(2f, 0.6f);
            foreach (var n in nodos) if (n != null) Destroy(n.gameObject);
            nodos.Clear();
            if (nueva == 2)
                Hablar("Conozco a quienes venciste. Los recuerdo a todos.", 5f, "Kiro: ¡Cuando abra el ojo, dispárale!");
            else
                Hablar("SOBRECARGA.", 5f, "Kiro: ¡Si carga un apagón, usa mi destello (RB / Q)!");
        }

        protected override void Morir()
        {
            base.Morir();
            if (BarraEco.AvisoCentral != null) BarraEco.AvisoCentral = null;
            Cambiar(Estado.Muerte, 4.5f);
            Sonido("nemesis_muerte", 1f);
            Sonido("nemesis_sobrecarga", 0.8f, 0.8f);
            Sacudida.Hacer(3f, 1.2f);
            Hablar("Sin mí... ¿quién va a salvar la Tierra...?", 4.5f);
        }

        // ---------------- Combate ----------------

        private void Update()
        {
            if (player == null) return;
            float dt = Time.deltaTime;
            timer -= dt;
            float p = 1f - Mathf.Clamp01(timer / duracion);
            ActualizarOjo(dt);

            switch (estado)
            {
                case Estado.Dormido:
                    if (Kael.x > ArenaMin + 1.2f && Kael.x < ArenaMax && Mathf.Abs(Kael.y - piso) < 12f) Despertar();
                    break;

                case Estado.Intro:
                case Estado.Transicion:
                    if (timer <= 0f) Cambiar(Estado.Elegir, 0.6f);
                    break;

                case Estado.Elegir:
                    if (timer <= 0f) ElegirAtaque();
                    break;

                case Estado.Laser:
                    // fase 1-2: un láser; fase 3: bajo y luego alto
                    if (paso == 0) { paso = 1; LanzarLaser(Random.value < 0.5f); }
                    if (fase >= 3 && paso == 1 && p > 0.45f) { paso = 2; LanzarLaser(alto: Random.value < 0.5f, aviso: 0.6f); }
                    if (timer <= 0f) Siguiente();
                    break;

                case Estado.Purga:
                    if (!hecho) { hecho = true; LanzarPurga(fase >= 3 ? 3 : 2); }
                    if (fase >= 3 && paso == 0 && p > 0.5f) { paso = 1; Disparar(3); }
                    if (timer <= 0f) Siguiente();
                    break;

                case Estado.Disparo:
                {
                    int total = fase >= 3 ? 5 : 3;
                    int deberia = Mathf.Min(total, Mathf.FloorToInt(p * (total + 0.5f)));
                    while (paso < deberia) { paso++; Disparar(1); }
                    if (timer <= 0f) Siguiente();
                    break;
                }

                case Estado.Eco:
                    if (!hecho) { hecho = true; LanzarEco(); }
                    if (timer <= 0f) AbrirOjo(fase >= 3 ? 1.7f : 2.3f);
                    break;

                case Estado.OjoAbierto:
                    if (timer <= 0f) { Sonido("nemesis_ojo_cerrar", 0.6f); Siguiente(); }
                    break;

                case Estado.ApagonCarga:
                    if (oscuridad != null) oscuridad.color = new Color(0f, 0.02f, 0.05f, 0.55f * p);
                    if (timer <= 0f) Apagon();
                    break;

                case Estado.Sobrecargado:
                    if (Random.value < 0.15f) Chispa();
                    if (timer <= 0f) { if (oscuridad != null) oscuridad.color = Color.clear; Siguiente(); }
                    break;

                case Estado.Muerte:
                    if (Random.value < 0.3f) Chispa();
                    if (timer > 1.2f && Random.value < 0.12f)
                    {
                        ArteNemesis.Efecto("Impacto", 128, 128f / 2.2f, Ojo + Random.insideUnitCircle * 2.2f, 16f, 13);
                        Sacudida.Hacer(0.8f, 0.15f);
                    }
                    if (timer <= 0f && !hecho)
                    {
                        hecho = true;
                        puertaArena.Abrir();
                        if (salida != null) salida.enabled = true;
                        LevelHUD.Notify("Kiro: Se apagó... Lo logramos, Kael. La salida está abierta.", 4.5f);
                        enabled = false;
                    }
                    break;
            }
        }

        private void Siguiente() => Cambiar(Estado.Elegir, descanso[fase - 1]);

        /// <summary>Los restos de los nodos se quitan si la pelea se reinicia.</summary>
        public void RegistrarRestos(GameObject go) => Registrar(go);

        private void ElegirAtaque()
        {
            ataques++;
            if (fase == 1)
            {
                int r = ataques % 3;
                if (r == 1) Cambiar(Estado.Laser, 1.9f);
                else if (r == 2) Cambiar(Estado.Purga, 2.4f);
                else Cambiar(Estado.Disparo, 1.6f);
            }
            else if (fase == 2)
            {
                // eco, luego un ataque de la sala, luego otro eco...
                if (ataques % 2 == 1) Cambiar(Estado.Eco, 2.6f);
                else if (Random.value < 0.5f) Cambiar(Estado.Laser, 1.9f);
                else Cambiar(Estado.Purga, 2.3f);
            }
            else
            {
                if (ataques % 4 == 0) { CargarApagon(); return; }
                float r = Random.value;
                if (r < 0.4f) Cambiar(Estado.Eco, 2.2f);
                else if (r < 0.7f) Cambiar(Estado.Laser, 2.1f);
                else Cambiar(Estado.Purga, 2.4f);
            }
        }

        private void AbrirOjo(float segundos)
        {
            Cambiar(Estado.OjoAbierto, segundos);
            Sonido("nemesis_ojo_abrir", 0.75f);
            if (!avisoOjo) { avisoOjo = true; LevelHUD.Notify("Kiro: ¡Abrió el ojo! ¡Dispárale ahora!", 3f); }
        }

        private void CargarApagon()
        {
            Cambiar(Estado.ApagonCarga, 2.6f);
            bloqueado = false;
            BarraEco.PrepararDestello();          // Kiro siempre tiene listo el destello para esto
            BarraEco.AvisoCentral = avisoApagon ? "¡APAGÓN! RB (o Q) para el destello de Kiro"
                                                : "¡NÉMESIS carga un APAGÓN! Presiona RB (o Q): el destello de Kiro te protege";
            avisoApagon = true;
            Sonido("nemesis_apagon_carga", 0.9f);
        }

        private void Apagon()
        {
            BarraEco.AvisoCentral = null;
            if (bloqueado)
            {
                Sonido("nemesis_sobrecarga", 1f);
                Sacudida.Hacer(2.2f, 0.5f);
                if (!dijoBloqueo) { dijoBloqueo = true; Hablar("¿Esa luz...? Eso no estaba en mis cálculos.", 3.5f, "Kiro: ¡Está sobrecargado: ataca, el daño es doble!"); }
                else LevelHUD.Notify("Kiro: ¡Lo bloqueé! Está sobrecargado: ¡ataca, el daño es doble!", 3.5f);
                Cambiar(Estado.Sobrecargado, 3.6f);
                return;
            }
            Sonido("nemesis_apagon", 1f);
            Sacudida.Hacer(3f, 0.6f);
            if (playerHealth != null) playerHealth.Hit(2, Ojo);
            if (oscuridad != null) oscuridad.color = new Color(0.8f, 0.95f, 1f, 0.6f);
            LevelHUD.Notify("Kiro: ¡Usa mi destello (RB / Q) mientras carga el apagón!", 3.5f);
            Cambiar(Estado.Elegir, 1.2f);
            Invoke(nameof(LimpiarOscuridad), 0.25f);
        }

        private void LimpiarOscuridad() { if (oscuridad != null) oscuridad.color = Color.clear; }

        // ---------------- Ataques ----------------

        private void LanzarLaser(bool alto, float aviso = 0.95f)
        {
            // bajo: a ras de suelo (se salta) · alto: a la altura de las plataformas laterales (quédate en el piso)
            float y = alto ? piso + 4.35f : piso + 0.5f;
            float grosor = alto ? 0.7f : 0.75f;
            Registrar(RayoNemesis.Crear(new Vector2((ArenaMin + ArenaMax) / 2f, y), ArenaMax - ArenaMin - 0.6f, grosor, 0f,
                aviso * (fase >= 3 ? 0.8f : 1f), 0.45f));
            Sonido("nemesis_laser_carga", 0.7f, alto ? 1.15f : 0.9f);
        }

        private void LanzarPurga(int tramos)
        {
            // el piso se parte en 4 tramos: se electrifican 'tramos' de ellos (nunca todos)
            const int n = 4;
            float ancho = (ArenaMax - ArenaMin - 1f) / n;
            var lista = new List<int> { 0, 1, 2, 3 };
            for (int i = 0; i < lista.Count; i++) { int j = Random.Range(i, lista.Count); (lista[i], lista[j]) = (lista[j], lista[i]); }
            for (int k = 0; k < Mathf.Min(tramos, n - 1); k++)
            {
                float x0 = ArenaMin + 0.5f + lista[k] * ancho;
                Registrar(RayoNemesis.Crear(new Vector2(x0 + ancho / 2f, piso + 0.45f), ancho - 0.2f, 0.9f, 0f, 1.1f, 0.7f, suelo: true));
            }
            Sonido("nemesis_laser_carga", 0.6f, 0.7f);
        }

        private void Disparar(int balas)
        {
            Vector2 dir = (CentroKael - Ojo).normalized;
            float abanico = balas > 1 ? 14f : 0f;
            for (int i = 0; i < balas; i++)
            {
                float a = (i - (balas - 1) / 2f) * abanico + Random.Range(-4f, 4f);
                Vector2 d = Quaternion.Euler(0f, 0f, a) * dir;
                Registrar(BalaNemesis.Crear(Ojo + d * 1.3f, d * (fase >= 3 ? 11f : 9f)));
            }
            Sonido("nemesis_disparo", 0.6f, balas > 1 ? 0.9f : 1f);
        }

        private void LanzarEco()
        {
            int cual;
            do { cual = Random.Range(0, 3); } while (cual == ultimoEco);
            ultimoEco = cual;
            float vel = fase >= 3 ? 1.25f : 1f;
            int lado = Kael.x >= home.x ? -1 : 1;     // aparece del lado contrario a Kael
            switch (cual)
            {
                case 0: Registrar(EcoNemesis.Rex(lado > 0 ? ArenaMax - 1.5f : ArenaMin + 1.5f, piso, -lado, ArenaMin + 0.5f, ArenaMax - 0.5f, vel)); break;
                case 1: Registrar(EcoNemesis.Aeris(new Vector2(lado > 0 ? ArenaMax - 2f : ArenaMin + 2f, techo - 2.6f), player, piso, ArenaMin, ArenaMax, vel)); break;
                default: Registrar(EcoNemesis.Atlas(Mathf.Clamp(Kael.x, ArenaMin + 2f, ArenaMax - 2f), piso, ArenaMin + 0.5f, ArenaMax - 0.5f, vel)); break;
            }
            Sonido("nemesis_eco", 0.7f);
            Sonido(cual == 0 ? "rex_grunido" : cual == 1 ? "aeris_chillido" : "atlas_rascar", 0.55f, 1.25f);
        }

        private void CrearNodos()
        {
            nodos.Clear();
            float centroY = SueloBajo(new Vector2(home.x, home.y - 1.8f), 10f);
            Vector2[] puntos = { new Vector2(ArenaMin + 2.2f, piso), new Vector2(ArenaMax - 2.2f, piso), new Vector2(home.x, centroY) };
            foreach (var pt in puntos)
            {
                var n = NodoNemesis.Crear(pt);
                Registrar(n.gameObject);
                nodos.Add(n);
            }
            LevelHUD.Notify("Kiro: Esos NODOS le dan energía al escudo del ojo. ¡Rómpelos!", 4f);
        }

        private void Chispa()
        {
            if (ArteNemesis.Efecto("Chispas", 128, 128f / 1.4f, Ojo + Random.insideUnitCircle * 1.8f, 16f, 13) != null) return;
            var go = new GameObject("Chispa_Nemesis");
            go.transform.position = Ojo + Random.insideUnitCircle * 1.6f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Circulo; sr.color = new Color(1f, 0.85f, 0.5f, 0.9f); sr.sortingOrder = -12;
            go.transform.localScale = Vector3.one * Random.Range(0.2f, 0.45f);
            go.AddComponent<Desvanecer>().Init(0.35f);
        }

        // ---------------- El ojo ----------------

        private SpriteRenderer Capa(string nombre, Sprite s, Color c, float escala, int orden)
        {
            var go = new GameObject(nombre);
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * escala;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.color = c; sr.sortingOrder = orden;
            return sr;
        }

        private void CrearOjo()
        {
            brillo = Capa("Brillo", Circulo, new Color(1f, 0.2f, 0.15f, 0.25f), 5.5f, -18);
            iris = Capa("Iris", Circulo, new Color(0.55f, 0.05f, 0.05f, 1f), 2.3f, -17);
            pupila = Capa("Pupila", Circulo, new Color(1f, 0.35f, 0.25f, 1f), 1.0f, -16);
            pupilaT = pupila.transform;
            parpadoArriba = Capa("Parpado_Arriba", Cuadro, new Color(0.12f, 0.14f, 0.19f, 1f), 1f, -15);
            parpadoAbajo = Capa("Parpado_Abajo", Cuadro, new Color(0.12f, 0.14f, 0.19f, 1f), 1f, -15);
            escudo = Capa("Escudo", Circulo, Color.clear, 3.4f, -14);
            CargarArteOjo();
            // oscuridad de la sala durante el apagón
            var o = new GameObject("Apagon_Oscuridad");
            o.transform.position = new Vector3(home.x, home.y, 0f);
            o.transform.localScale = new Vector3(mitadArena * 2f + 8f, 30f, 1f);
            oscuridad = o.AddComponent<SpriteRenderer>();
            oscuridad.sprite = Cuadro; oscuridad.color = Color.clear; oscuridad.sortingOrder = 30;
            Registrar(o); // se limpia con la pelea; si se reinicia, se vuelve a crear abajo
        }

        private void CargarArteOjo()
        {
            Vector2 centro = new Vector2(0.5f, 0.5f);
            sCerrado = ArteNemesis.Hoja("Ojo_Cerrado", 512, PpuOjo, centro);
            sAbrir = ArteNemesis.Hoja("Ojo_Abrir", 512, PpuOjo, centro);
            sAbierto = ArteNemesis.Hoja("Ojo_Abierto", 512, PpuOjo, centro);
            sDanado = ArteNemesis.Hoja("Ojo_Dañado", 512, PpuOjo, centro);
            sCargar = ArteNemesis.Hoja("Ojo_Cargar", 512, PpuOjo, centro);
            sSobrecarga = ArteNemesis.Hoja("Ojo_Sobrecarga", 512, PpuOjo, centro);
            sMuerte = ArteNemesis.Hoja("Ojo_Muerte", 512, PpuOjo, centro);
            var sMarco = ArteNemesis.Hoja("Nemesis_Marco", 512, PpuOjo, centro);
            conArte = sAbierto != null && sCerrado != null;
            if (!conArte) return;
            // el ojo dibujado por código se esconde; queda el brillo rojo detrás y el aro del escudo
            iris.enabled = pupila.enabled = parpadoArriba.enabled = parpadoAbajo.enabled = false;
            brillo.transform.localScale = Vector3.one * 4.2f;
            if (sMarco != null) marco = Capa("Marco", sMarco[0], Color.white, 1f, -15);
            ojo = Capa("Ojo", sCerrado[0], Color.white, 1f, -16);
            escudo.transform.localScale = new Vector3(3.6f, 2.2f, 1f);
            // el emblema de la decoración (marco viejo) queda detrás: se apaga para que no se encime
            foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                if (sr != null && sr.sprite != null && sr.sprite.name.StartsWith("base_logo")
                    && Vector2.Distance(sr.transform.position, Ojo) < 3f) sr.enabled = false;
        }

        private static Sprite Cuadro_(Sprite[] f, float t, float fps) => f == null ? null : f[(int)(Mathf.Max(0f, t) * fps) % f.Length];
        private static Sprite Una(Sprite[] f, float progreso) => f == null ? null : f[Mathf.Clamp((int)(progreso * f.Length), 0, f.Length - 1)];

        private void ActualizarOjoArte()
        {
            bool abierto = estado == Estado.OjoAbierto || estado == Estado.Sobrecargado || estado == Estado.Intro;
            if (abierto != ojoAbiertoAntes) { ojoAbiertoAntes = abierto; cambioOjo = Time.time; }
            float desde = Time.time - cambioOjo;
            Sprite s;
            if (estado == Estado.Muerte) s = Una(sMuerte ?? sCerrado, Mathf.Clamp01(1f - timer / Mathf.Max(0.1f, duracion - 0.8f)));
            else if (estado == Estado.ApagonCarga) s = Una(sCargar ?? sAbierto, 1f - Mathf.Clamp01(timer / duracion));
            else if (estado == Estado.Sobrecargado) s = Cuadro_(sSobrecarga ?? sAbierto, desde, 14f);
            else if (estado == Estado.Transicion || (Time.time < golpeHasta && abierto)) s = Cuadro_(sDanado ?? sAbierto, Time.time, 14f);
            else if (abierto) s = desde < 0.35f && sAbrir != null ? Una(sAbrir, desde / 0.35f) : Cuadro_(sAbierto, Time.time, 10f);
            else if (desde < 0.25f && sAbrir != null && cambioOjo > 0f) s = Una(sAbrir, 1f - desde / 0.25f);   // se cierra
            else if (estado == Estado.Disparo && sCargar != null) s = Cuadro_(sCargar, Time.time, 10f);           // se pone rojo al disparar
            else s = Cuadro_(sCerrado, Time.time, 6f);
            if (s != null) ojo.sprite = s;
            // mira un poco hacia Kael (se mueve dentro del marco)
            Vector2 mira = player != null && estado != Estado.Muerte ? Vector2.ClampMagnitude((CentroKael - Ojo) * 0.03f, 0.18f) : Vector2.zero;
            ojo.transform.localPosition = Vector3.Lerp(ojo.transform.localPosition, mira, Time.deltaTime * 6f);
            if (marco != null) marco.color = estado == Estado.Muerte ? Color.Lerp(new Color(0.45f, 0.45f, 0.5f), Color.white, Mathf.Clamp01(timer / duracion)) : Color.white;
        }

        private void ActualizarOjo(float dt)
        {
            if (conArte) ActualizarOjoArte();
            if (oscuridad == null)
            {
                var o = new GameObject("Apagon_Oscuridad");
                o.transform.position = new Vector3(home.x, home.y, 0f);
                o.transform.localScale = new Vector3(mitadArena * 2f + 8f, 30f, 1f);
                oscuridad = o.AddComponent<SpriteRenderer>();
                oscuridad.sprite = Cuadro; oscuridad.color = Color.clear; oscuridad.sortingOrder = 30;
                Registrar(o);
            }
            bool abierto = estado == Estado.OjoAbierto || estado == Estado.Sobrecargado || estado == Estado.Intro;
            float objetivo = estado == Estado.Muerte ? 0f : abierto ? 1f : estado == Estado.Dormido ? 0.15f : 0.35f;
            apertura = Mathf.MoveTowards(apertura, objetivo, dt * 3f);

            // la pupila sigue a Kael
            Vector2 mira = player != null ? (CentroKael - Ojo) : Vector2.zero;
            pupilaT.localPosition = (Vector3)(Vector2.ClampMagnitude(mira * 0.08f, 0.55f));
            float pulso = 0.5f + 0.5f * Mathf.Sin(Time.time * (estado == Estado.ApagonCarga ? 18f : 3f));
            Color cPupila = estado == Estado.ApagonCarga ? Color.Lerp(new Color(1f, 0.4f, 0.3f), Color.white, pulso)
                          : estado == Estado.Sobrecargado ? new Color(1f, 0.95f, 0.6f)
                          : estado == Estado.Muerte ? new Color(0.3f, 0.1f, 0.1f, Mathf.Clamp01(timer / 4f))
                          : new Color(1f, 0.35f + 0.25f * pulso * apertura, 0.25f);
            pupila.color = cPupila;
            pupilaT.localScale = Vector3.one * (0.7f + 0.5f * apertura);
            brillo.color = new Color(1f, 0.2f, 0.15f, estado == Estado.Muerte ? 0.25f * Mathf.Clamp01(timer / 4f) : 0.12f + 0.25f * apertura + 0.1f * pulso);

            // párpados metálicos: se cierran de arriba y abajo
            float alto = 2.4f, cierre = (1f - apertura) * (alto / 2f);
            parpadoArriba.transform.localScale = new Vector3(2.6f, cierre + 0.05f, 1f);
            parpadoArriba.transform.localPosition = new Vector3(0f, alto / 2f - cierre / 2f, 0f);
            parpadoAbajo.transform.localScale = new Vector3(2.6f, cierre + 0.05f, 1f);
            parpadoAbajo.transform.localPosition = new Vector3(0f, -alto / 2f + cierre / 2f, 0f);

            // escudo: destello cian cuando bloquea, y un aro tenue mientras está blindado
            Color e = escudo.color;
            float base_ = (fase == 1 && engaged && !muerto) ? 0.18f : 0f;
            escudo.color = new Color(0.4f, 0.95f, 1f, Mathf.MoveTowards(e.a, base_, dt * 1.5f));
        }
    }

    // ───────────── piezas del combate ─────────────

    /// <summary>Compuerta blindada de la base: pared que sube al techo para abrirse y baja para cerrarse.</summary>
    public sealed class CompuertaNemesis : MonoBehaviour
    {
        private BoxCollider2D pared;
        private Transform visual;
        private float alto, objetivo, actual;   // 0 = cerrada (abajo), 1 = abierta (arriba)

        public static CompuertaNemesis Crear(float x, float piso, bool cerrada)
        {
            float techo = piso + 10f;
            var hit = Physics2D.Raycast(new Vector2(x, piso + 1.5f), Vector2.up, 25f, 1 << 6);
            if (hit.collider != null) techo = hit.point.y;
            var go = new GameObject("Compuerta_Nemesis");
            go.transform.position = new Vector3(x, piso, 0f);
            var c = go.AddComponent<CompuertaNemesis>();
            c.alto = techo - piso + 0.6f;
            c.pared = go.AddComponent<BoxCollider2D>();
            c.pared.size = new Vector2(0.9f, c.alto);
            c.pared.offset = new Vector2(0f, c.alto / 2f);
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            c.visual = vis.transform;
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sortingOrder = -5;   // detrás de los bloques del techo: al abrirse queda escondida
            Sprite dibujo = ProyectilesJefe.Cargar("Nemesis", "Compuerta", null, c.alto) ?? ProyectilesJefe.Cargar("Aeris", "Compuerta", null, c.alto);
            if (dibujo != null) sr.sprite = dibujo;
            else { sr.sprite = JefeBase.Cuadro; sr.color = new Color(0.3f, 0.34f, 0.4f); vis.transform.localScale = new Vector3(1.1f, c.alto, 1f); }
            c.objetivo = c.actual = cerrada ? 0f : 1f;
            c.Aplicar();
            return c;
        }

        public void Abrir(bool instantaneo = false)
        {
            objetivo = 1f;
            if (instantaneo) { actual = 1f; Aplicar(); }
            else
            {
                Sonidos.Play("compuerta_retumbo", 0.7f, 1f, transform.position);
                ArteNemesis.Efecto("Chispas", 128, 128f / 1.4f, (Vector2)transform.position + Vector2.up * 0.4f, 14f, 13);
            }
        }

        public void Cerrar()
        {
            objetivo = 0f;
            Sonidos.Play("compuerta_retumbo", 0.7f, 0.9f, transform.position);
        }

        private void Update()
        {
            if (Mathf.Approximately(actual, objetivo)) return;
            actual = Mathf.MoveTowards(actual, objetivo, Time.deltaTime * (objetivo > actual ? 0.8f : 2.2f));
            if (Mathf.Approximately(actual, 0f) && objetivo == 0f) Sacudida.Hacer(1.2f, 0.25f);
            Aplicar();
        }

        private void Aplicar()
        {
            // el dibujo se esconde en el techo al abrirse
            visual.localPosition = new Vector3(0f, alto / 2f + actual * alto, 0f);   // sprite centrado: sube y se esconde tras el techo
            pared.enabled = actual < 0.5f;
        }
    }

    /// <summary>Láser / tramo electrificado: parpadea de aviso y luego hace daño un momento.</summary>
    public sealed class RayoNemesis : MonoBehaviour
    {
        private SpriteRenderer sr; private BoxCollider2D col; private float t, aviso, dura, grosor, largo; private bool suelo;
        private Sprite[] fAviso, fHaz;

        public static GameObject Crear(Vector2 centro, float largo, float grosor, float angulo, float avisoSegundos, float duracion, bool suelo = false)
        {
            var go = new GameObject(suelo ? "Purga_Piso" : "Laser_Nemesis");
            go.transform.position = centro;
            go.transform.rotation = Quaternion.Euler(0f, 0f, angulo);
            var r = go.AddComponent<RayoNemesis>();
            r.largo = largo; r.grosor = grosor; r.suelo = suelo; r.aviso = avisoSegundos; r.dura = duracion;
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            r.sr = vis.AddComponent<SpriteRenderer>();
            r.sr.sortingOrder = 12;
            var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
            r.col = go.AddComponent<BoxCollider2D>(); r.col.isTrigger = true; r.col.size = new Vector2(largo, grosor); r.col.enabled = false;
            JsonUtility.FromJsonOverwrite("{\"damage\":1,\"allowsPogo\":false}", go.AddComponent<ContactHazard>());
            if (suelo)
            {
                // tramo de piso electrificado: el dibujo (96 px, 1.5 de alto) se apoya en el piso
                r.fHaz = ArteNemesis.Hoja("Purga_Piso", 256, 96f / 1.5f, new Vector2(0.5f, 0f));
                r.fAviso = r.fHaz;
                vis.transform.localPosition = new Vector3(0f, -grosor / 2f - 0.05f, 0f);
            }
            else
            {
                r.fHaz = ArteNemesis.Hoja("Laser_Haz", 256, 64f / (grosor * 1.3f), new Vector2(0.5f, 0.5f));
                r.fAviso = ArteNemesis.Hoja("Laser_Aviso", 256, 32f / 0.9f, new Vector2(0.5f, 0.5f));
            }
            if (r.fHaz == null) { r.sr.sprite = JefeBase.Cuadro; vis.transform.localPosition = Vector3.zero; vis.transform.localScale = new Vector3(largo, 0.08f, 1f); }
            else { r.sr.drawMode = SpriteDrawMode.Tiled; r.sr.tileMode = SpriteTileMode.Continuous; r.Mostrar(r.fAviso, 0f, true); }
            return go;
        }

        private void Mostrar(Sprite[] f, float fps, bool avisando)
        {
            if (f == null) return;
            sr.sprite = f[(int)(t * fps) % f.Length];
            float alto = suelo ? 1.5f : avisando ? 0.9f : grosor * 1.3f;
            sr.size = new Vector2(largo, alto);
        }

        private void Update()
        {
            t += Time.deltaTime;
            bool arte = fHaz != null;
            if (t < aviso)
            {
                float a = 0.3f + 0.45f * Mathf.Abs(Mathf.Sin(t * (t > aviso * 0.6f ? 30f : 16f)));
                if (arte)
                {
                    Mostrar(fAviso, 12f, true);
                    sr.color = suelo ? new Color(1f, 1f, 1f, a * 0.55f) : new Color(1f, 1f, 1f, 0.5f + a * 0.6f);
                }
                else sr.color = suelo ? new Color(1f, 0.75f, 0.2f, a * 0.8f) : new Color(1f, 0.2f, 0.15f, a);
                return;
            }
            if (!col.enabled)
            {
                col.enabled = true;
                Sacudida.Hacer(0.9f, 0.15f);
                Sonidos.Play(suelo ? "nemesis_purga" : "nemesis_laser", suelo ? 0.6f : 0.8f, 1f, transform.position);
                if (!arte) sr.transform.localScale = new Vector3(largo, grosor, 1f);
                if (!suelo)   // chispazo en las dos puntas del láser
                    for (int i = -1; i <= 1; i += 2)
                        ArteNemesis.Efecto("Impacto", 128, 128f / 1.4f, transform.position + transform.right * (largo / 2f * i), 18f, 13);
            }
            if (arte) { Mostrar(fHaz, 14f, false); sr.color = Color.white; }
            else sr.color = suelo ? new Color(0.6f, 1f, 1f, 0.75f - 0.35f * Mathf.Abs(Mathf.Sin(t * 45f)))
                                  : new Color(1f, 0.85f, 0.8f, 0.9f - 0.3f * Mathf.Abs(Mathf.Sin(t * 40f)));
            float fin = aviso + dura;
            if (t > fin - 0.12f) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, Mathf.Clamp01((fin - t) / 0.12f));
            if (t > fin) Destroy(gameObject);
        }
    }

    /// <summary>Disparo del ojo: esfera roja que va recta; el destello de Kiro la rompe.</summary>
    public sealed class BalaNemesis : MonoBehaviour
    {
        private float vida = 4.5f, t;
        private SpriteRenderer sr;
        private Sprite[] frames;

        public static GameObject Crear(Vector2 desde, Vector2 velocidad)
        {
            var go = new GameObject("Bala_Nemesis");
            go.transform.position = desde;
            go.transform.localScale = Vector3.one * 0.6f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = JefeBase.Circulo; sr.color = new Color(1f, 0.3f, 0.2f, 1f); sr.sortingOrder = 12;
            var frames = ArteNemesis.Hoja("Bala", 64, 64f / (0.75f / 0.6f), new Vector2(0.5f, 0.5f));   // ~0.75 unidades en pantalla (el objeto está a escala 0.6)
            if (frames != null) { sr.sprite = frames[0]; sr.color = Color.white; }
            var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic; rb.linearVelocity = velocidad;
            var c = go.AddComponent<CircleCollider2D>(); c.isTrigger = true; c.radius = 0.4f;
            JsonUtility.FromJsonOverwrite("{\"damage\":1,\"allowsPogo\":false}", go.AddComponent<ContactHazard>());
            go.AddComponent<ProyectilJefe>();
            var b = go.AddComponent<BalaNemesis>();
            b.sr = sr; b.frames = frames;
            return go;
        }

        private void Update()
        {
            vida -= Time.deltaTime; t += Time.deltaTime;
            if (frames != null) sr.sprite = frames[(int)(t * 14f) % frames.Length];
            else { float s = 0.6f + 0.08f * Mathf.Sin(Time.time * 30f); transform.localScale = new Vector3(s, s, 1f); }
            if (vida <= 0f) Destroy(gameObject);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            bool pared = other.gameObject.layer == 6 && !other.isTrigger;
            bool kael = other.GetComponentInParent<KaelHealth>() != null;
            if (!pared && !kael) return;
            ArteNemesis.Efecto("Impacto", 128, 128f / 1.2f, transform.position, 18f, 13);   // estalla
            if (pared) Destroy(gameObject);
            else Destroy(gameObject, 0.02f);   // deja que el ContactHazard haga el daño primero
        }
    }

    /// <summary>Nodo de energía (fase 1): una columna con un núcleo cian. Se rompe a golpes.</summary>
    public sealed class NodoNemesis : MonoBehaviour
    {
        private const float Ppu = 384f / 2.9f;                    // cuadro de 384 px = 2.9 unidades (la columna ~2.3)
        private static readonly Vector2 Pie = new Vector2(0.5f, 13f / 384f);
        private SpriteRenderer nucleo, dibujo;
        private Sprite[] activo, golpe;
        private float golpeHasta, t;
        private EnemyHealth hp;

        public static EnemyHealth Crear(Vector2 pie)
        {
            var go = new GameObject("Nodo_Nemesis");
            go.transform.position = pie;
            var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
            var box = go.AddComponent<BoxCollider2D>(); box.size = new Vector2(0.9f, 2.1f); box.offset = new Vector2(0f, 1.05f);
            var hp = go.AddComponent<EnemyHealth>();
            hp.SetHealth(8);
            var n = go.AddComponent<NodoNemesis>();
            n.hp = hp;
            n.activo = ArteNemesis.Hoja("Nodo_Activo", 256, Ppu, Pie);
            n.golpe = ArteNemesis.Hoja("Nodo_Golpe", 256, Ppu, Pie);
            if (n.activo != null)
            {
                var vis = new GameObject("Visual");
                vis.transform.SetParent(go.transform, false);
                n.dibujo = vis.AddComponent<SpriteRenderer>();
                n.dibujo.sprite = n.activo[0]; n.dibujo.sortingOrder = 7;
            }
            else
            {
                var columna = new GameObject("Columna");
                columna.transform.SetParent(go.transform, false);
                columna.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                columna.transform.localScale = new Vector3(0.75f, 1.9f, 1f);
                var sc = columna.AddComponent<SpriteRenderer>();
                sc.sprite = JefeBase.Cuadro; sc.color = new Color(0.2f, 0.24f, 0.3f); sc.sortingOrder = 7;
                var nuc = new GameObject("Nucleo");
                nuc.transform.SetParent(go.transform, false);
                nuc.transform.localPosition = new Vector3(0f, 1.25f, 0f);
                n.nucleo = nuc.AddComponent<SpriteRenderer>();
                n.nucleo.sprite = JefeBase.Circulo; n.nucleo.sortingOrder = 8;
            }
            var l = new GameObject("Luz");
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0f, 2.0f, 0f);
            var luz = l.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            luz.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
            luz.color = new Color(0.35f, 0.95f, 1f); luz.intensity = 1f; luz.pointLightOuterRadius = 2.4f;
            hp.Golpeado += n.AlGolpe;
            return hp;
        }

        private void AlGolpe(int dano)
        {
            golpeHasta = Time.time + 0.3f;
            ArteNemesis.Efecto("Chispas", 128, 128f / 1.2f, (Vector2)transform.position + new Vector2(Random.Range(-0.3f, 0.3f), 1.9f), 16f, 9);
            Sacudida.Hacer(0.4f, 0.08f);
        }

        private void OnDestroy() { if (hp != null) hp.Golpeado -= AlGolpe; }

        private void Update()
        {
            t += Time.deltaTime;
            if (dibujo != null)
            {
                bool golpeado = Time.time < golpeHasta && golpe != null;
                var f = golpeado ? golpe : activo;
                dibujo.sprite = f[(int)(t * (golpeado ? 14f : 9f)) % f.Length];
                return;
            }
            float s = 0.75f + 0.12f * Mathf.Sin(Time.time * 6f + transform.position.x);
            nucleo.transform.localScale = new Vector3(s, s, 1f);
            nucleo.color = new Color(0.45f, 0.95f, 1f, 1f);
        }

        /// <summary>Al romperse: el cristal estalla y la columna se queda apagada y humeando.</summary>
        public static void Restos(Vector3 pie, Nemesis duenio)
        {
            ArteNemesis.Efecto("Impacto", 128, 128f / 2.4f, (Vector2)pie + Vector2.up * 1.9f, 16f, 13);
            var roto = ArteNemesis.Hoja("Nodo_Roto", 256, Ppu, Pie);
            if (roto == null) return;
            var go = new GameObject("Nodo_Roto");
            go.transform.position = pie;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 6;
            go.AddComponent<AnimUnaVez>().Init(sr, roto, 12f, quedarse: true);
            if (duenio != null) duenio.RegistrarRestos(go);
        }
    }

    /// <summary>Holograma de un jefe vencido (Rex, Aeris o Atlas) que NÉMESIS proyecta para atacar.</summary>
    public sealed class EcoNemesis : MonoBehaviour
    {
        private enum Tipo { Rex, Aeris, Atlas }
        private Tipo tipo;
        private SpriteRenderer sr;
        private Sprite[] aviso, ataque;
        private float t, vel, piso, min, max, tAviso;
        private int dir;
        private Vector2 objetivo, direccion;
        private Transform kael;
        private Collider2D golpe;
        private SpriteRenderer linea;
        private bool lanzado;
        private static readonly Color Holo = new Color(0.45f, 1f, 1f, 0.7f);

        private static Sprite[] Hoja(string carpeta, string nombre, float aspecto, float alto, Vector2 pivote)
        {
            string buscado = nombre.Normalize(System.Text.NormalizationForm.FormC);
            Texture2D tex = null;
            foreach (var t in Resources.LoadAll<Texture2D>(carpeta))
                if (t != null && t.name.Normalize(System.Text.NormalizationForm.FormC) == buscado) { tex = t; break; }
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            int n = Mathf.Max(1, Mathf.RoundToInt(tex.width / (tex.height * aspecto)));
            float w = (float)tex.width / n;
            var frames = new Sprite[n];
            for (int i = 0; i < n; i++)
                frames[i] = Sprite.Create(tex, new Rect(i * w, 0f, w, tex.height), pivote, tex.height / alto, 0, SpriteMeshType.FullRect);
            return frames;
        }

        private static EcoNemesis Base(string nombre, Vector2 pos)
        {
            var go = new GameObject(nombre);
            go.transform.position = pos;
            var e = go.AddComponent<EcoNemesis>();
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            e.sr = vis.AddComponent<SpriteRenderer>();
            e.sr.sortingOrder = 9; e.sr.color = Holo;
            var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
            return e;
        }

        private void Hazard(Collider2D c)
        {
            c.isTrigger = true; c.enabled = false; golpe = c;
            JsonUtility.FromJsonOverwrite("{\"damage\":1,\"allowsPogo\":false}", gameObject.AddComponent<ContactHazard>());
        }

        public static GameObject Rex(float x, float piso, int dir, float min, float max, float vel)
        {
            var e = Base("Eco_Rex", new Vector2(x, piso));
            e.tipo = Tipo.Rex; e.dir = dir; e.piso = piso; e.min = min; e.max = max; e.vel = 15f * vel; e.tAviso = 0.9f / vel;
            e.aviso = Hoja("CentinelaRex", "Rex_Gruñido", 512f / 296f, 2.6f, new Vector2(0.5f, 12f / 296f));
            e.ataque = Hoja("CentinelaRex", "Rex_Embestida", 512f / 296f, 2.6f, new Vector2(0.5f, 12f / 296f));
            var b = e.gameObject.AddComponent<BoxCollider2D>(); b.size = new Vector2(2.6f, 1.6f); b.offset = new Vector2(0f, 0.8f);
            e.Hazard(b);
            e.sr.transform.localScale = new Vector3(dir, 1f, 1f);
            return e.gameObject;
        }

        public static GameObject Aeris(Vector2 desde, Transform kael, float piso, float min, float max, float vel)
        {
            var e = Base("Eco_Aeris", desde);
            e.tipo = Tipo.Aeris; e.kael = kael; e.piso = piso; e.min = min; e.max = max; e.vel = 17f * vel; e.tAviso = 0.85f / vel;
            e.aviso = Hoja("Jefes/Aeris", "Apuntar", 512f / 384f, 2.4f, new Vector2(0.5f, 0.5f));
            e.ataque = Hoja("Jefes/Aeris", "Picada", 512f / 384f, 2.4f, new Vector2(0.5f, 0.5f));
            var c = e.gameObject.AddComponent<CircleCollider2D>(); c.radius = 0.75f;
            e.Hazard(c);
            var l = new GameObject("Linea");
            l.transform.SetParent(e.transform, false);
            e.linea = l.AddComponent<SpriteRenderer>();
            e.linea.sprite = JefeBase.Cuadro; e.linea.sortingOrder = 11; e.linea.color = new Color(1f, 0.2f, 0.15f, 0.5f);
            return e.gameObject;
        }

        public static GameObject Atlas(float x, float piso, float min, float max, float vel)
        {
            var e = Base("Eco_Atlas", new Vector2(x, piso));
            e.tipo = Tipo.Atlas; e.piso = piso; e.min = min; e.max = max; e.vel = 10f * vel; e.tAviso = 0.8f / vel;
            e.aviso = Hoja("Jefes/Atlas", "Rascar", 512f / 296f, 2.6f, new Vector2(0.5f, 0.04f));
            e.ataque = Hoja("Jefes/Atlas", "Pisoton", 512f / 296f, 2.6f, new Vector2(0.5f, 0.04f));
            return e.gameObject;
        }

        private void Mostrar(Sprite[] frames, float fps)
        {
            if (frames == null || frames.Length == 0)
            {
                // sin hoja: un bloque holográfico del tamaño aproximado del jefe
                sr.sprite = JefeBase.Cuadro;
                float lado = sr.transform.localScale.x < 0f ? -1f : 1f;
                sr.transform.localScale = new Vector3(2f * lado, 1.6f, 1f);
                sr.transform.localPosition = tipo == Tipo.Aeris ? Vector3.zero : new Vector3(0f, 0.8f, 0f);
                return;
            }
            sr.sprite = frames[(int)(t * fps) % frames.Length];
        }

        private void Update()
        {
            t += Time.deltaTime;
            // parpadeo de holograma
            float a = Holo.a * (0.75f + 0.25f * Mathf.Sin(t * 40f)) * Mathf.Clamp01(t / 0.25f);
            sr.color = new Color(Holo.r, Holo.g, Holo.b, a);
            switch (tipo)
            {
                case Tipo.Rex:
                    if (t < tAviso) { Mostrar(aviso, 10f); return; }
                    golpe.enabled = true;
                    Mostrar(ataque, 14f);
                    transform.position += Vector3.right * dir * vel * Time.deltaTime;
                    if (transform.position.x < min || transform.position.x > max) Destroy(gameObject);
                    break;

                case Tipo.Aeris:
                {
                    Vector2 pos = transform.position;
                    if (t < tAviso)
                    {
                        if (kael != null && t < tAviso * 0.7f) objetivo = (Vector2)kael.position + Vector2.up * 0.9f;
                        direccion = (objetivo - pos).normalized;
                        sr.transform.localScale = new Vector3(direccion.x >= 0f ? 1f : -1f, 1f, 1f);
                        float largo = 30f;
                        if (direccion.y < -0.01f) largo = Mathf.Min(largo, (pos.y - piso) / -direccion.y);
                        linea.transform.localPosition = direccion * largo / 2f;
                        linea.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direccion.y, direccion.x) * Mathf.Rad2Deg);
                        bool fijo = t >= tAviso * 0.7f;
                        linea.transform.localScale = new Vector3(largo, fijo ? 0.14f : 0.06f, 1f);
                        linea.color = new Color(1f, 0.2f, 0.15f, fijo ? 0.9f : 0.4f + 0.3f * Mathf.Abs(Mathf.Sin(t * 18f)));
                        Mostrar(aviso, 8f);
                        return;
                    }
                    if (!lanzado) { lanzado = true; linea.enabled = false; golpe.enabled = true; }
                    Mostrar(ataque, 12f);
                    pos += direccion * vel * Time.deltaTime;
                    transform.position = pos;
                    if (pos.y <= piso + 0.4f || pos.x < min + 0.6f || pos.x > max - 0.6f || t > tAviso + 3f) Destroy(gameObject);
                    break;
                }

                case Tipo.Atlas:
                    if (t < tAviso) { Mostrar(aviso, 10f); return; }
                    if (!lanzado)
                    {
                        lanzado = true;
                        Sacudida.Hacer(1.8f, 0.3f);
                        Sonidos.Play("atlas_pisoton", 0.8f, 1.2f, transform.position);
                        OndaNemesis.Crear(new Vector2(transform.position.x, piso), 1, vel, min, max);
                        OndaNemesis.Crear(new Vector2(transform.position.x, piso), -1, vel, min, max);
                    }
                    Mostrar(ataque, 12f);
                    if (t > tAviso + 0.7f) Destroy(gameObject);
                    break;
            }
        }
    }

    /// <summary>Onda de choque a ras de suelo (del eco de Atlas). Se salta.</summary>
    public sealed class OndaNemesis : MonoBehaviour
    {
        private int dir; private float vel, min, max;

        public static void Crear(Vector2 pie, int dir, float vel, float min, float max)
        {
            var go = new GameObject("Onda_Nemesis");
            go.transform.position = new Vector3(pie.x, pie.y + 0.4f, 0f);
            var frames = ArteNemesis.Hoja("Onda", 128, 96f / 1.3f, new Vector2(0.5f, 5f / 96f));
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 12;
            if (frames != null)
            {
                sr.sprite = frames[0];
                vis.transform.localPosition = new Vector3(0f, -0.4f, 0f);
                vis.transform.localScale = new Vector3(dir, 1f, 1f);
                go.AddComponent<AnimUnaVez>().Init(sr, frames, 12f, quedarse: false, bucle: true);
            }
            else
            {
                vis.transform.localScale = new Vector3(0.9f, 0.8f, 1f);
                sr.sprite = JefeBase.Cuadro; sr.color = new Color(0.45f, 1f, 1f, 0.75f);
            }
            var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
            var c = go.AddComponent<BoxCollider2D>(); c.isTrigger = true; c.size = new Vector2(0.9f, 0.8f);
            JsonUtility.FromJsonOverwrite("{\"damage\":1,\"allowsPogo\":false}", go.AddComponent<ContactHazard>());
            go.AddComponent<ProyectilJefe>();
            var o = go.AddComponent<OndaNemesis>();
            o.dir = dir; o.vel = vel; o.min = min; o.max = max;
        }

        private void Update()
        {
            transform.position += Vector3.right * dir * vel * Time.deltaTime;
            if (transform.position.x < min || transform.position.x > max) Destroy(gameObject);
        }
    }

    /// <summary>Carga y corta las hojas de NÉMESIS (Assets/Resources/Jefes/Nemesis), una fila de cuadros cada una.</summary>
    public static class ArteNemesis
    {
        private static readonly Dictionary<string, Sprite[]> cache = new Dictionary<string, Sprite[]>();
        private static Texture2D[] texturas;

        public static Sprite[] Hoja(string nombre, int anchoCuadro, float ppu, Vector2 pivote)
        {
            string clave = nombre + "|" + ppu + "|" + pivote;
            if (cache.TryGetValue(clave, out var c) && (c == null || (c.Length > 0 && c[0] != null))) return c;
            if (texturas == null || texturas.Length == 0 || texturas[0] == null) texturas = Resources.LoadAll<Texture2D>("Jefes/Nemesis");
            string buscado = nombre.Normalize(System.Text.NormalizationForm.FormC);
            Texture2D tex = null;
            foreach (var t in texturas)
                if (t != null && t.name.Normalize(System.Text.NormalizationForm.FormC) == buscado) { tex = t; break; }
            if (tex == null) { cache[clave] = null; return null; }
            tex.filterMode = FilterMode.Point;
            int n = Mathf.Max(1, Mathf.RoundToInt((float)tex.width / anchoCuadro));
            float w = (float)tex.width / n;
            var frames = new Sprite[n];
            for (int i = 0; i < n; i++)
                frames[i] = Sprite.Create(tex, new Rect(i * w, 0f, w, tex.height), pivote, ppu, 0, SpriteMeshType.FullRect);
            cache[clave] = frames;
            return frames;
        }

        /// <summary>Efecto que se reproduce una vez y desaparece (impacto, chispas). Devuelve null si falta la hoja.</summary>
        public static GameObject Efecto(string nombre, int anchoCuadro, float ppu, Vector2 pos, float fps, int orden)
        {
            var frames = Hoja(nombre, anchoCuadro, ppu, new Vector2(0.5f, 0.5f));
            if (frames == null) return null;
            var go = new GameObject("Efecto_" + nombre);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-12f, 12f));
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = orden;
            if (Random.value < 0.5f) sr.flipX = true;
            go.AddComponent<AnimUnaVez>().Init(sr, frames, fps, quedarse: false);
            return go;
        }
    }

    /// <summary>Reproduce una hoja de cuadros: una vez (y se borra o se queda en el último cuadro) o en bucle.</summary>
    public sealed class AnimUnaVez : MonoBehaviour
    {
        private SpriteRenderer sr; private Sprite[] frames; private float fps, t; private bool quedarse, bucle;

        public void Init(SpriteRenderer renderer, Sprite[] cuadros, float cuadrosPorSegundo, bool quedarse, bool bucle = false)
        {
            sr = renderer; frames = cuadros; fps = cuadrosPorSegundo; this.quedarse = quedarse; this.bucle = bucle;
            if (sr != null && frames != null && frames.Length > 0) sr.sprite = frames[0];
        }

        private void Update()
        {
            if (sr == null || frames == null || frames.Length == 0) return;
            t += Time.deltaTime;
            int i = (int)(t * fps);
            if (bucle) { sr.sprite = frames[i % frames.Length]; return; }
            if (i < frames.Length) { sr.sprite = frames[i]; return; }
            if (quedarse) { sr.sprite = frames[frames.Length - 1]; enabled = false; }
            else Destroy(gameObject);
        }
    }
}
