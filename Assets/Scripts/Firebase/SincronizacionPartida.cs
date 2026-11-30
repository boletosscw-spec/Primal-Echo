using System;
using System.Collections.Generic;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PrimalEcho
{
    /// <summary>
    /// Sincroniza el progreso local (PlayerPrefs y componentes en escena) con Cloud Firestore
    /// a través de GuardadoNube. Agrupa guardados seguidos en una ventana de 3 segundos,
    /// funciona sin conexión o en modo invitado usando solo PlayerPrefs y reintenta subidas pendientes.
    /// </summary>
    public sealed class SincronizacionPartida : MonoBehaviour
    {
        private const string EscenaIntroLegada = "Cinematica_Intro";
        private const string EscenaBaseLegada = "Nivel_02_Templo_Nemesis";
        private const string PrefCheckpoint = "PrimalEcho_Checkpoint_v1";
        private const string PrefNivelActual = "PrimalEcho_NivelActual_v1";
        private const string PrefCheckpointNivel = "PrimalEcho_CheckpointNivel_v1";   // escena a la que pertenece el checkpoint
        private const string PrefJefes = "PrimalEcho_JefesDerrotados_v1";
        private const string PrefCorazonesMax = "PrimalEcho_CorazonesMax_v1";
        private const string PrefPendiente = "PrimalEcho_GuardadoPendiente_v1";
        private const float VentanaAgrupacion = 3f;
        private const int CorazonesBase = 5;

        [Serializable]
        private sealed class ListaJefes
        {
            public List<string> jefes = new List<string>();
        }

        private static SincronizacionPartida instancia;
        private static bool cerrando;

        private readonly List<string> jefesDerrotados = new List<string>();
        private string ultimoCheckpoint = "";
        private string ultimoNivel = "";
        private string nivelPendienteOverride;
        private bool subidaProgramada;
        private bool subiendo;
        private bool descargando;
        private float subirEn;

        public static SincronizacionPartida Instancia
        {
            get
            {
                if (instancia != null) return instancia;
                if (cerrando) return null;
                var go = new GameObject("Sincronizacion Partida");
                DontDestroyOnLoad(go);
                instancia = go.AddComponent<SincronizacionPartida>();
                return instancia;
            }
        }

        /// <summary>Último checkpoint encendido guardado localmente.</summary>
        public static string UltimoCheckpoint => Instancia != null ? Instancia.ultimoCheckpoint : PlayerPrefs.GetString(PrefCheckpoint, "");

        /// <summary>Escena donde se quedó el jugador ("" si no hay partida).</summary>
        public static string NivelGuardado => Instancia != null ? Instancia.ultimoNivel : NormalizarNivelGuardado(PlayerPrefs.GetString(PrefNivelActual, ""));

        /// <summary>Lo pone el menú al elegir "Continuar": al cargar el nivel, Kael aparece en su último checkpoint.</summary>
        public static bool ContinuarEnCheckpoint { get; set; }

        /// <summary>True si este nivel empezó en un checkpoint guardado (el tutorial salta los pasos ya hechos).</summary>
        public static bool Restaurado { get; private set; }

        /// <summary>Hay una partida guardada en esta computadora (para el botón "Continuar").</summary>
        public static bool HayPartidaGuardada => !string.IsNullOrEmpty(NivelGuardado);

        /// <summary>
        /// Borra el progreso para empezar de cero: nivel, checkpoint, jefes, corazones, brazalete y llave.
        /// Si hay sesión, también deja la partida de la nube en el inicio.
        /// </summary>
        public static void NuevaPartida(string escenaInicial)
        {
            var inst = Instancia;
            PlayerPrefs.DeleteKey(PrefCheckpoint);
            PlayerPrefs.DeleteKey(PrefCheckpointNivel);
            PlayerPrefs.DeleteKey(PrefJefes);
            PlayerPrefs.DeleteKey(PrefCorazonesMax);
            PlayerPrefs.DeleteKey(PrefPendiente);
            PlayerPrefs.DeleteKey("PrimalEcho_Brazalete_v1"); // inventario y mejoras del brazalete
            LabKey.Has = false;
            PlayerPrefs.SetString(PrefNivelActual, escenaInicial ?? "");
            PlayerPrefs.Save();
            if (inst == null) return;
            inst.ultimoCheckpoint = "";
            inst.ultimoNivel = escenaInicial ?? "";
            inst.jefesDerrotados.Clear();
            inst.subidaProgramada = false;
            inst.nivelPendienteOverride = null;
            if (GuardadoNube.Disponible) inst.EjecutarSubida(escenaInicial);
        }

        /// <summary>True si la última subida a Firestore falló y está pendiente de reintento.</summary>
        public static bool HayGuardadoPendiente => PlayerPrefs.GetInt(PrefPendiente, 0) == 1;

        /// <summary>Copia de la lista de jefes derrotados ("Atlas", "Aeris", "CentinelaRex").</summary>
        public static List<string> ObtenerJefesDerrotados() =>
            Instancia != null ? new List<string>(Instancia.jefesDerrotados) : LeerJefesPrefs();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ReiniciarEstaticos()
        {
            cerrando = false;
            instancia = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Instalar()
        {
            _ = Instancia;
        }

        private void Awake()
        {
            if (instancia != null && instancia != this) { Destroy(gameObject); return; }
            instancia = this;
            DontDestroyOnLoad(gameObject);
            CargarEstadoLocal();
            CuentaJugador.CambioSesion -= AlCambiarSesion;
            CuentaJugador.CambioSesion += AlCambiarSesion;
            SceneManager.sceneLoaded -= AlCargarEscena;
            SceneManager.sceneLoaded += AlCargarEscena;
        }

        private void OnDestroy()
        {
            if (instancia == this)
            {
                CuentaJugador.CambioSesion -= AlCambiarSesion;
                SceneManager.sceneLoaded -= AlCargarEscena;
                instancia = null;
            }
        }

        private void OnApplicationQuit()
        {
            cerrando = true;
            if (subidaProgramada && GuardadoNube.Disponible)
                MarcarPendiente(true);
        }

        private void Update()
        {
            if (!subidaProgramada || subiendo) return;
            if (Time.unscaledTime < subirEn) return;

            subidaProgramada = false;
            string overrideEscena = nivelPendienteOverride;
            nivelPendienteOverride = null;
            EjecutarSubida(overrideEscena);
        }

        // ------------------------------------------------------------------ eventos

        private void AlCambiarSesion()
        {
            if (GuardadoNube.Disponible)
            {
                SincronizarConNube();
            }
            else
            {
                subidaProgramada = false;
                nivelPendienteOverride = null;
            }
        }

        private void AlCargarEscena(Scene escena, LoadSceneMode modo)
        {
            if (modo != LoadSceneMode.Single) return;
            Restaurado = false;
            bool continuar = ContinuarEnCheckpoint;
            ContinuarEnCheckpoint = false;
            string escenaCheckpoint = NormalizarNivelGuardado(PlayerPrefs.GetString(PrefCheckpointNivel, ""));
            if (continuar && EsEscenaJugable(escena.name) && !string.IsNullOrEmpty(ultimoCheckpoint)
                && (escenaCheckpoint == escena.name || string.IsNullOrEmpty(escenaCheckpoint)))
                RestaurarCheckpoint(ultimoCheckpoint);
            if (EsEscenaJugable(escena.name))
            {
                ultimoNivel = escena.name;
                PlayerPrefs.SetString(PrefNivelActual, ultimoNivel);
                PlayerPrefs.Save();
            }
        }

        // ------------------------------------------------------------------ API pública

        /// <summary>Guarda el último checkpoint en PlayerPrefs y programa una subida a la nube.</summary>
        public static void RegistrarCheckpoint(string label)
        {
            var inst = Instancia;
            if (inst == null) return;
            if (!string.IsNullOrEmpty(label))
            {
                inst.ultimoCheckpoint = label;
                PlayerPrefs.SetString(PrefCheckpoint, label);
                PlayerPrefs.SetString(PrefCheckpointNivel, SceneManager.GetActiveScene().name);
            }
            inst.ActualizarMetadatosEscena();
            PlayerPrefs.Save();
            Guardar();
        }

        /// <summary>Registra a un jefe derrotado ("Atlas", "Aeris", "CentinelaRex") en PlayerPrefs y guarda en la nube.</summary>
        public static void RegistrarJefeDerrotado(string nombreJefe)
        {
            if (string.IsNullOrWhiteSpace(nombreJefe)) return;
            var inst = Instancia;
            if (inst == null) return;
            string limpio = nombreJefe.Trim();
            if (!inst.jefesDerrotados.Contains(limpio))
            {
                inst.jefesDerrotados.Add(limpio);
                GuardarJefesPrefs(inst.jefesDerrotados);
            }
            inst.ActualizarMetadatosEscena();
            PlayerPrefs.Save();
            Guardar();
        }

        /// <summary>
        /// Solicita guardar la partida en Firestore. Si se piden varias llamadas en menos de 3 segundos,
        /// se agrupan y se sube una sola vez con el estado más reciente.
        /// </summary>
        public static void Guardar(string nivelDestino = null)
        {
            var inst = Instancia;
            if (inst == null) return;

            inst.ActualizarMetadatosEscena(nivelDestino);
            if (!string.IsNullOrEmpty(nivelDestino))
                inst.nivelPendienteOverride = nivelDestino;

            // Si no hay sesión activa, es invitado o Firebase no está configurado, funciona solo con PlayerPrefs.
            if (!GuardadoNube.Disponible) return;

            if (!inst.subidaProgramada)
            {
                inst.subidaProgramada = true;
                inst.subirEn = Time.unscaledTime + VentanaAgrupacion;
            }
        }

        /// <summary>
        /// Descarga la partida desde Firestore al iniciar sesión o al elegir "Iniciar partida" con sesión activa.
        /// Si hay datos en la nube, los aplica localmente; si no hay datos en la nube, sube los locales.
        /// </summary>
        public static void SincronizarConNube(Action<bool> alTerminar = null)
        {
            if (!GuardadoNube.Disponible)
            {
                alTerminar?.Invoke(false);
                return;
            }
            var inst = Instancia;
            if (inst == null)
            {
                alTerminar?.Invoke(false);
                return;
            }
            if (inst.descargando)
            {
                alTerminar?.Invoke(false);
                return;
            }

            inst.descargando = true;
            GuardadoNube.Descargar((ok, datos, error) =>
            {
                inst.descargando = false;
                if (!ok)
                {
                    Debug.LogWarning("SincronizacionPartida: no se pudo descargar el progreso de la nube. " + error);
                    alTerminar?.Invoke(false);
                    return;
                }

                if (datos != null)
                {
                    inst.AplicarDatosDeNube(datos);
                    alTerminar?.Invoke(true);
                }
                else
                {
                    // El jugador todavía no tiene partida en la nube: se suben los datos locales.
                    inst.subidaProgramada = false;
                    inst.EjecutarSubida(null, alTerminar);
                }
            });
        }

        /// <summary>Arma un DatosPartida con el estado actual del juego y de PlayerPrefs.</summary>
        public static DatosPartida ArmarDatos(string nivelOverride = null)
        {
            var inst = Instancia;
            if (inst != null) inst.ActualizarMetadatosEscena(nivelOverride);

            string escenaActiva = SceneManager.GetActiveScene().name;
            string nivel = !string.IsNullOrEmpty(nivelOverride)
                ? nivelOverride
                : EsEscenaJugable(escenaActiva) || inst == null || string.IsNullOrEmpty(inst.ultimoNivel)
                    ? escenaActiva
                    : inst.ultimoNivel;

            string cp = inst != null ? inst.ultimoCheckpoint : PlayerPrefs.GetString(PrefCheckpoint, "");
            var respawn = FindFirstObjectByType<KaelRespawn>();
            if (respawn != null && !string.IsNullOrEmpty(respawn.CheckpointName) && string.IsNullOrEmpty(cp))
                cp = respawn.CheckpointName;

            int corazones = PlayerPrefs.GetInt(PrefCorazonesMax, CorazonesBase);
            var health = FindFirstObjectByType<KaelHealth>();
            if (health != null && health.Max > 0)
                corazones = health.Max;

            var datos = new DatosPartida
            {
                nivelActual = nivel ?? "",
                checkpoint = cp ?? "",
                jefesDerrotados = ObtenerJefesDerrotados(),
                llaveBase = LabKey.Has,
                corazonesMax = Mathf.Max(1, corazones),
            };

            BraceletProgress.RellenarDatosPartida(datos);
            return datos;
        }

        // ------------------------------------------------------------------ continuar en el checkpoint

        /// <summary>Pone a Kael en la farola guardada, con la cámara y Kiro, y quita lo que ya pasó de la historia.</summary>
        private static void RestaurarCheckpoint(string label)
        {
            JungleCheckpoint farola = null;
            foreach (var c in FindObjectsByType<JungleCheckpoint>(FindObjectsSortMode.None))
                if (c.Label == label) { farola = c; break; }
            var kael = FindFirstObjectByType<PlayerController>();
            if (farola == null || kael == null) return;

            Vector3 destino = farola.transform.position + Vector3.up * 0.3f;
            Vector3 delta = destino - kael.transform.position;
            kael.transform.position = destino;
            if (kael.TryGetComponent(out Rigidbody2D rb)) { rb.position = destino; rb.linearVelocity = Vector2.zero; }
            if (kael.GetComponent<KaelHealth>() != null)
            {
                var respawn = kael.GetComponent<KaelRespawn>();
                if (respawn == null) respawn = kael.gameObject.AddComponent<KaelRespawn>();
                respawn.SetCheckpoint(destino, label);
            }
            farola.Encender();

            // La cámara salta con Kael (sin barrido desde el inicio del nivel)
            foreach (var vcam in FindObjectsByType<CinemachineVirtualCamera>(FindObjectsSortMode.None))
                vcam.OnTargetObjectWarped(kael.transform, delta);
            var cam = Camera.main;
            if (cam != null) cam.transform.position += new Vector3(delta.x, delta.y, 0f);

            // NPC que ya se despidieron antes de esta farola (p. ej. Orin al principio del Nivel 1)
            bool orinAtras = false;
            foreach (var npc in FindObjectsByType<NpcGuardian>(FindObjectsSortMode.None))
                if (npc.Desaparece && npc.transform.position.x < destino.x - 4f)
                {
                    if (npc.GetComponentInChildren<ReparacionKiro>(true) != null || SceneManager.GetActiveScene().name.StartsWith("Nivel_01")) orinAtras = true;
                    npc.gameObject.SetActive(false);
                }
            // Si Kiro ya había despertado, aparece junto a Kael (y se quita el Kiro apagado)
            if (orinAtras)
            {
                foreach (var r in FindObjectsByType<ReparacionKiro>(FindObjectsSortMode.None)) r.gameObject.SetActive(false);
                KiroCompanero.Despertar(Resources.Load<Sprite>("Kiro/kiro_despierto"), destino + Vector3.left * 1.5f);
            }
            if (KiroCompanero.Actual != null) KiroCompanero.Actual.transform.position = destino + Vector3.left * 1.5f;

            Restaurado = true;
            LevelHUD.Notify("Continúas en · " + label, 3f);
        }

        // ------------------------------------------------------------------ internos

        private void EjecutarSubida(string nivelOverride, Action<bool> alTerminar = null)
        {
            if (!GuardadoNube.Disponible)
            {
                alTerminar?.Invoke(false);
                return;
            }

            DatosPartida datos = ArmarDatos(nivelOverride);
            subiendo = true;
            GuardadoNube.Subir(datos, (ok, error) =>
            {
                subiendo = false;
                if (!ok)
                {
                    MarcarPendiente(true);
                    Debug.LogWarning("SincronizacionPartida: falló la subida a la nube (quedó pendiente). " + error);
                    alTerminar?.Invoke(false);
                    return;
                }

                MarcarPendiente(false);
                alTerminar?.Invoke(true);
            });
        }

        private void AplicarDatosDeNube(DatosPartida datos)
        {
            if (datos == null) return;

            if (!string.IsNullOrEmpty(datos.nivelActual))
            {
                ultimoNivel = NormalizarNivelGuardado(datos.nivelActual);
                PlayerPrefs.SetString(PrefNivelActual, ultimoNivel);
            }

            ultimoCheckpoint = datos.checkpoint ?? "";
            PlayerPrefs.SetString(PrefCheckpoint, ultimoCheckpoint);
            if (!string.IsNullOrEmpty(datos.nivelActual)) PlayerPrefs.SetString(PrefCheckpointNivel, ultimoNivel);

            jefesDerrotados.Clear();
            if (datos.jefesDerrotados != null)
            {
                foreach (string j in datos.jefesDerrotados)
                    if (!string.IsNullOrWhiteSpace(j) && !jefesDerrotados.Contains(j))
                        jefesDerrotados.Add(j);
            }
            GuardarJefesPrefs(jefesDerrotados);

            LabKey.Has = datos.llaveBase;

            if (datos.corazonesMax > 0)
                PlayerPrefs.SetInt(PrefCorazonesMax, datos.corazonesMax);

            BraceletProgress.AplicarDesdeNube(datos);
            MarcarPendiente(false);
            PlayerPrefs.Save();
        }

        private void ActualizarMetadatosEscena(string nivelDestino = null)
        {
            string escena = !string.IsNullOrEmpty(nivelDestino) ? nivelDestino : SceneManager.GetActiveScene().name;
            if (EsEscenaJugable(escena))
            {
                ultimoNivel = escena;
                PlayerPrefs.SetString(PrefNivelActual, ultimoNivel);
            }

            var respawn = FindFirstObjectByType<KaelRespawn>();
            if (respawn != null && !string.IsNullOrEmpty(respawn.CheckpointName) && string.IsNullOrEmpty(ultimoCheckpoint))
            {
                ultimoCheckpoint = respawn.CheckpointName;
                PlayerPrefs.SetString(PrefCheckpoint, ultimoCheckpoint);
            }

            var health = FindFirstObjectByType<KaelHealth>();
            if (health != null && health.Max > 0)
                PlayerPrefs.SetInt(PrefCorazonesMax, health.Max);
        }

        private void CargarEstadoLocal()
        {
            ultimoCheckpoint = PlayerPrefs.GetString(PrefCheckpoint, "");
            ultimoNivel = NormalizarNivelGuardado(PlayerPrefs.GetString(PrefNivelActual, ""));
            jefesDerrotados.Clear();
            jefesDerrotados.AddRange(LeerJefesPrefs());
        }

        private static List<string> LeerJefesPrefs()
        {
            string json = PlayerPrefs.GetString(PrefJefes, "");
            if (string.IsNullOrEmpty(json)) return new List<string>();
            try
            {
                var contenedor = JsonUtility.FromJson<ListaJefes>(json);
                return contenedor != null && contenedor.jefes != null ? contenedor.jefes : new List<string>();
            }
            catch (ArgumentException)
            {
                return new List<string>();
            }
        }

        private static void GuardarJefesPrefs(List<string> jefes)
        {
            var contenedor = new ListaJefes { jefes = jefes ?? new List<string>() };
            PlayerPrefs.SetString(PrefJefes, JsonUtility.ToJson(contenedor));
        }

        private static void MarcarPendiente(bool pendiente)
        {
            PlayerPrefs.SetInt(PrefPendiente, pendiente ? 1 : 0);
            PlayerPrefs.Save();
        }

        internal static string NormalizarNivelGuardado(string escena) => escena switch
        {
            EscenaIntroLegada => "Nivel_00_Tutorial",
            EscenaBaseLegada => "Nivel_02_Base_Tecnologica",
            _ => escena
        };

        private static bool EsEscenaJugable(string escena) =>
            !string.IsNullOrEmpty(escena) && escena != "Menu_Inicio" && escena != EscenaIntroLegada;
    }
}
