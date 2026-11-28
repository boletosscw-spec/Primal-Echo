using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PrimalEcho
{
    // Páginas de cuenta del menú de inicio: iniciar sesión, crear cuenta y ver la sesión.
    // Los campos de texto son entradas del mismo menú: se escriben con el teclado cuando están seleccionados.
    public sealed partial class MenuInicio
    {
        private enum PaginaCuenta { Ninguna, Login, Registro, Sesion }

        private PaginaCuenta paginaCuenta;
        private Text txtEstado;
        private float repeticionBorrar;
        private bool estadoReciente;
        private string correoRecordado = "";
        private CanvasGroup grupoEstado;
        private Keyboard teclado;
        private RectTransform panelCuenta;
        private CanvasGroup grupoPanel;
        private string tituloPanel = "";

        // Medidas del formulario (unidades del lienzo del menú)
        private const float AnchoCaja = 480f, AltoCampo = 50f, AltoBoton = 54f, AnchoPanel = 640f;

        private void IniciarCuenta()
        {
            teclado = Keyboard.current;
            if (teclado != null) teclado.onTextInput += AlEscribir;
            txtEstado = Txt("Estado Cuenta", menuGrupo, fuenteNegrita, 22, Apagado, Vector2.zero, new Vector2(1100f, 40f));
            txtEstado.text = "";
            grupoEstado = txtEstado.gameObject.AddComponent<CanvasGroup>();
            grupoEstado.alpha = 0f;
            correoRecordado = CuentaJugador.Instancia.Correo;
        }

        private void OnDestroy()
        {
            if (teclado != null) teclado.onTextInput -= AlEscribir;
        }

        /// <summary>El mensaje aparece junto con las opciones del menú al terminar la intro.</summary>
        private void AnimarEstado(float tm)
        {
            if (grupoEstado != null) grupoEstado.alpha = Suave(Mathf.Clamp01((tm - 0.5f) / 0.4f));
        }

        /// <summary>Primera página: el menú si ya hay sesión (o Firebase no está configurado); si no, el login.</summary>
        private void AbrirInicio(bool animar)
        {
            if (!CuentaJugador.Configurado || CuentaJugador.Instancia.HaySesion) AbrirPrincipal(animar);
            else AbrirLogin(animar);
        }

        private Entrada EntradaCuenta()
        {
            return new Entrada
            {
                texto = "Cuenta",
                valor = () => !CuentaJugador.Configurado ? "Sin conexión"
                            : CuentaJugador.Instancia.HaySesion ? CuentaJugador.Instancia.Nombre
                            : "Invitado",
                confirmar = () =>
                {
                    if (!CuentaJugador.Configurado) { Estado("Firebase todavía no está configurado", Rojo); return; }
                    if (CuentaJugador.Instancia.HaySesion) AbrirSesion();
                    else AbrirLogin(true);
                },
            };
        }

        // ------------------------------------------------------------------ páginas

        private void AbrirLogin(bool animar)
        {
            var correo = Campo("Correo", correoRecordado, false, 60, "tu@correo.com", -30f);
            var clave = Campo("Contraseña", "", true, 40, "Tu contraseña", -114f);
            var e = new List<Entrada>
            {
                correo,
                clave,
                Boton("Entrar", -198f, () => Entrar(correo.contenido, clave.contenido)),
                Secundaria("Crear cuenta", -262f, () => AbrirRegistro(correo.contenido)),
                Secundaria("¿Olvidaste tu contraseña?", -300f, () => Recuperar(correo.contenido)),
                Secundaria("Jugar sin cuenta", -338f, JugarSinCuenta),
            };
            paginaCuenta = PaginaCuenta.Login;
            tituloPanel = "Iniciar sesión";
            CambiarPagina(e, string.IsNullOrEmpty(correo.contenido) ? 0 : 1, animar, "TAB / FLECHAS   CAMBIAR CAMPO        ENTER   ACEPTAR");
            Estado("Inicia sesión para guardar tu progreso en la nube", Apagado);
        }

        private void AbrirRegistro(string correoInicial)
        {
            var nombre = Campo("Nombre de jugador", "", false, 20, "Cómo te verán en la web", -30f);
            var correo = Campo("Correo", correoInicial, false, 60, "tu@correo.com", -114f);
            var clave = Campo("Contraseña", "", true, 40, "Mínimo 6 caracteres", -198f);
            var e = new List<Entrada>
            {
                nombre,
                correo,
                clave,
                Boton("Crear cuenta", -282f, () => Registrar(nombre.contenido, correo.contenido, clave.contenido)),
                Secundaria("Volver", -346f, Volver),
            };
            paginaCuenta = PaginaCuenta.Registro;
            tituloPanel = "Crear cuenta";
            CambiarPagina(e, 0, true, "TAB / FLECHAS   CAMBIAR CAMPO        ENTER   ACEPTAR        ESC   VOLVER");
            Estado("La misma cuenta sirve en la página web y en la app", Apagado);
        }

        private void AbrirSesion()
        {
            var cuenta = CuentaJugador.Instancia;
            var e = new List<Entrada>
            {
                new Entrada { texto = cuenta.Nombre, habilitada = false },
                new Entrada { texto = "Cerrar sesión", confirmar = () =>
                    {
                        correoRecordado = cuenta.Correo;
                        cuenta.CerrarSesion();
                        AbrirLogin(true);
                    } },
                new Entrada { texto = "Volver", confirmar = Volver },
            };
            paginaCuenta = PaginaCuenta.Sesion;
            CambiarPagina(e, 1, true, "ENTER / A   ACEPTAR        ESC / B   VOLVER");
            Estado(cuenta.Correo, Apagado);
        }

        /// <summary>Lo que hace "Volver" en las páginas de cuenta. Devuelve false si no es una de ellas.</summary>
        private bool VolverCuenta()
        {
            switch (paginaCuenta)
            {
                case PaginaCuenta.Login:
                    if (!CuentaJugador.ModoInvitado) return true; // es la primera página: no hay a dónde volver
                    paginaCuenta = PaginaCuenta.Ninguna;      // si ya estaba jugando como invitado, regresa al menú
                    return false;
                case PaginaCuenta.Registro:
                    Sonar(sVolver, 0.6f);
                    AbrirLogin(true);
                    return true;
                case PaginaCuenta.Sesion:
                    paginaCuenta = PaginaCuenta.Ninguna;
                    return false;
                default:
                    return false;
            }
        }

        // ------------------------------------------------------------------ acciones

        private void Entrar(string correo, string clave)
        {
            if (!CorreoValido(correo)) { Estado("Escribe un correo válido", Rojo); return; }
            if (string.IsNullOrEmpty(clave)) { Estado("Escribe tu contraseña", Rojo); return; }
            Esperar("Conectando…");
            CuentaJugador.Instancia.IniciarSesion(correo, clave, (ok, msg) => Respuesta(ok, msg));
        }

        private void Registrar(string nombre, string correo, string clave)
        {
            if (string.IsNullOrWhiteSpace(nombre)) { Estado("Escribe tu nombre de jugador", Rojo); return; }
            if (!CorreoValido(correo)) { Estado("Escribe un correo válido", Rojo); return; }
            if (clave.Length < 6) { Estado("La contraseña debe tener al menos 6 caracteres", Rojo); return; }
            Esperar("Creando cuenta…");
            CuentaJugador.Instancia.CrearCuenta(nombre, correo, clave, (ok, msg) => Respuesta(ok, msg));
        }

        private void Recuperar(string correo)
        {
            if (!CorreoValido(correo)) { Estado("Escribe tu correo para recuperar la contraseña", Rojo); return; }
            Esperar("Enviando correo…");
            CuentaJugador.Instancia.RecuperarContrasena(correo, (ok, msg) =>
            {
                ocupado = false;
                Estado(msg, ok ? Cian : Rojo);
            });
        }

        private void JugarSinCuenta()
        {
            CuentaJugador.ModoInvitado = true;
            paginaCuenta = PaginaCuenta.Ninguna;
            AbrirPrincipal(true);
            Estado("Jugando sin cuenta: el progreso solo se guarda en esta computadora", Apagado);
        }

        private void Esperar(string texto)
        {
            ocupado = true;
            Estado(texto, Cian);
        }

        private void Respuesta(bool ok, string msg)
        {
            ocupado = false;
            if (!ok) { Estado(msg, Rojo); return; }
            paginaCuenta = PaginaCuenta.Ninguna;
            AbrirPrincipal(true);
            Estado(msg, Cian);
        }

        private void Estado(string texto, Color color)
        {
            if (txtEstado == null) return;
            txtEstado.text = texto;
            txtEstado.color = Con(color, 0.9f);
            estadoReciente = true;
        }

        /// <summary>Coloca el mensaje debajo de la última opción. Se llama cada vez que cambia la página.</summary>
        private void ColocarEstado()
        {
            if (txtEstado == null) return;
            bool formulario = pagina.Count > 0 && pagina[pagina.Count - 1].ConDiseno;
            float y = formulario ? pagina[pagina.Count - 1].y - 44f : -pagina.Count * 64f - 18f;
            txtEstado.rectTransform.anchoredPosition = new Vector2(0f, y);
            txtEstado.fontSize = formulario ? 19 : 22;
            if (!estadoReciente) txtEstado.text = ""; // el mensaje que se puso justo antes de cambiar de página se conserva
            estadoReciente = false;
        }

        private static bool CorreoValido(string c)
        {
            c = (c ?? "").Trim();
            int arroba = c.IndexOf('@');
            return arroba > 0 && c.IndexOf('.', arroba) > arroba + 1 && !c.EndsWith(".") && !c.Contains(" ");
        }

        // ------------------------------------------------------------------ campos de texto

        private Entrada Campo(string etiqueta, string inicial, bool oculto, int maximo, string placeholder, float y)
        {
            var e = new Entrada
            {
                texto = etiqueta, esCampo = true, oculto = oculto, maximo = maximo, contenido = inicial ?? "",
                placeholder = placeholder, y = y, ancho = AnchoCaja, alto = AltoCampo, tam = 24,
            };
            e.valor = () => MostrarCampo(e);
            return e;
        }

        private static Entrada Boton(string texto, float y, System.Action accion)
        {
            return new Entrada { texto = texto, confirmar = accion, boton = true, y = y, ancho = AnchoCaja, alto = AltoBoton, tam = 28 };
        }

        private static Entrada Secundaria(string texto, float y, System.Action accion)
        {
            return new Entrada { texto = texto, confirmar = accion, pequena = true, y = y, tam = 24 };
        }

        private string MostrarCampo(Entrada e)
        {
            bool activo = pagina.Count > 0 && sel < pagina.Count && pagina[sel] == e;
            string cursor = activo && Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f ? "|" : " ";
            if (e.contenido.Length == 0)
            {
                string ph = "<color=#58707699>" + e.placeholder + "</color>";
                return activo ? "<color=#73F2FF>" + cursor + "</color>" + ph : ph;
            }
            string texto = e.oculto ? new string('•', e.contenido.Length) : e.contenido;
            const int visibles = 30;
            if (texto.Length > visibles) texto = "..." + texto.Substring(texto.Length - visibles);
            return texto + "<color=#73F2FF>" + cursor + "</color>";
        }

        // ------------------------------------------------------------------ dibujo del formulario

        /// <summary>Panel de fondo con título y ornamento. Solo existe en páginas con formulario.</summary>
        private void MontarPanelCuenta()
        {
            if (panelCuenta != null) Destroy(panelCuenta.gameObject);
            panelCuenta = null;
            if (pagina.Count == 0 || !pagina[0].ConDiseno) return;

            float arriba = pagina[0].y + 122f;
            float abajo = pagina[pagina.Count - 1].y - 72f;
            float alto = arriba - abajo;

            panelCuenta = Nuevo("Panel Cuenta", menuGrupo);
            panelCuenta.SetAsFirstSibling();
            panelCuenta.anchoredPosition = new Vector2(0f, (arriba + abajo) * 0.5f);
            grupoPanel = panelCuenta.gameObject.AddComponent<CanvasGroup>();
            grupoPanel.alpha = 0f;

            Img("Resplandor", panelCuenta, CargarSprite("brillo", false), Vector2.zero, new Vector2(AnchoPanel + 420f, alto + 320f), Con(Cian, 0.07f));
            Img("Borde", panelCuenta, null, Vector2.zero, new Vector2(AnchoPanel + 2f, alto + 2f), Con(Cian, 0.22f));
            Img("Fondo", panelCuenta, null, Vector2.zero, new Vector2(AnchoPanel, alto), new Color(0.01f, 0.035f, 0.05f, 0.84f));

            // Esquinas encendidas
            float hx = AnchoPanel * 0.5f, hy = alto * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    Img("Esquina H", panelCuenta, null, new Vector2(sx * (hx - 13f), sy * hy), new Vector2(28f, 3f), Con(Cian, 0.85f));
                    Img("Esquina V", panelCuenta, null, new Vector2(sx * hx, sy * (hy - 13f)), new Vector2(3f, 28f), Con(Cian, 0.85f));
                }

            float yTitulo = hy - 32f;
            Text titulo = Txt("Titulo Panel", panelCuenta, fuenteNegrita, 20, Con(Cian, 0.95f), new Vector2(0f, yTitulo), new Vector2(AnchoPanel, 30f));
            titulo.text = Espaciado(tituloPanel.ToUpperInvariant());
            Img("Ornamento Panel", panelCuenta, CargarSprite("orn_inf", false), new Vector2(0f, yTitulo - 30f), new Vector2(230f, 31f), Con(Hueso, 0.7f));
        }

        private void AnimarPanelCuenta(float tm)
        {
            if (grupoPanel != null) grupoPanel.alpha = Suave(Mathf.Clamp01(tm / 0.35f));
        }

        private void MontarEntradaDiseno(Entrada e)
        {
            e.raiz = Nuevo("Entrada " + e.texto, menuGrupo);
            e.raiz.anchoredPosition = new Vector2(0f, e.y);
            e.grupo = e.raiz.gameObject.AddComponent<CanvasGroup>();
            e.grupo.alpha = 0f;

            if (e.ancho > 0f)
            {
                e.borde = Img("Borde", e.raiz, null, Vector2.zero, new Vector2(e.ancho + 4f, e.alto + 4f), Color.clear);
                e.relleno = Img("Relleno", e.raiz, null, Vector2.zero, new Vector2(e.ancho, e.alto), Color.clear);
            }

            if (e.esCampo)
            {
                e.rotulo = Txt("Rotulo", e.raiz, fuenteNegrita, 15, Apagado, new Vector2(-e.ancho * 0.5f + 2f, e.alto * 0.5f + 17f), new Vector2(e.ancho, 24f));
                e.rotulo.rectTransform.pivot = new Vector2(0f, 0.5f);
                e.rotulo.alignment = TextAnchor.MiddleLeft;
                e.rotulo.text = Espaciado(e.texto.ToUpperInvariant());

                e.ui = Txt("Texto", e.raiz, fuenteNegrita, e.tam, Hueso, Vector2.zero, new Vector2(e.ancho - 36f, e.alto));
                e.ui.alignment = TextAnchor.MiddleLeft;
            }
            else if (e.boton)
            {
                e.ui = Txt("Texto", e.raiz, fuenteNegrita, e.tam, Hueso, new Vector2(0f, 1f), new Vector2(e.ancho, e.alto));
                e.ui.text = Espaciado(e.texto.ToUpperInvariant());
            }
            else
            {
                e.ui = Txt("Texto", e.raiz, fuenteMenu, e.tam, Apagado, Vector2.zero, new Vector2(AnchoPanel - 80f, 36f));
            }
        }

        private void AnimarEntradaDiseno(Entrada e, float a, bool elegido, float dt)
        {
            e.raiz.anchoredPosition = new Vector2(0f, e.y - (1f - a) * 18f);
            e.grupo.alpha = a;
            float k = 1f - Mathf.Exp(-dt * 14f);

            if (e.esCampo)
            {
                e.borde.color = Color.Lerp(e.borde.color, elegido ? Con(Cian, 0.9f) : new Color(0.55f, 0.72f, 0.78f, 0.3f), k);
                e.relleno.color = Color.Lerp(e.relleno.color, elegido ? new Color(0.03f, 0.11f, 0.14f, 0.95f) : new Color(0.015f, 0.05f, 0.07f, 0.9f), k);
                e.rotulo.color = Color.Lerp(e.rotulo.color, elegido ? Con(Cian, 1f) : Con(Apagado, 0.75f), k);
                e.ui.color = Hueso;
                e.ui.text = Etiqueta(e);
            }
            else if (e.boton)
            {
                e.borde.color = Color.Lerp(e.borde.color, Con(Cian, elegido ? 0.95f : 0.5f), k);
                e.relleno.color = Color.Lerp(e.relleno.color, Con(new Color(0.1f, 0.55f, 0.62f), elegido ? 0.55f : 0.22f), k);
                e.ui.color = elegido ? Hueso : new Color(0.8f, 0.93f, 0.96f, 1f);
            }
            else
            {
                e.ui.text = e.texto;
                e.ui.color = elegido ? Hueso : Con(Apagado, 0.8f);
                float esc = Mathf.Lerp(e.ui.rectTransform.localScale.x, elegido ? 1.05f : 1f, dt * 12f);
                e.ui.rectTransform.localScale = Vector3.one * esc;
            }
        }

        /// <summary>Separa las letras para los rótulos en mayúsculas ("CORREO" → "C O R R E O").</summary>
        private static string Espaciado(string s)
        {
            var sb = new System.Text.StringBuilder(s.Length * 2);
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0) sb.Append(s[i - 1] == ' ' || s[i] == ' ' ? "" : " ");
                sb.Append(s[i] == ' ' ? "   " : s[i].ToString());
            }
            return sb.ToString();
        }

        private bool CampoActivo => introLista && pagina.Count > 0 && sel < pagina.Count && pagina[sel].esCampo;

        private void AlEscribir(char c)
        {
            if (!CampoActivo || ocupado || char.IsControl(c)) return;
            var e = pagina[sel];
            if (e.contenido.Length >= e.maximo) return;
            if (e.texto == "Correo" && c == ' ') return;
            e.contenido += c;
        }

        /// <summary>Borrar (con repetición al mantener) y pegar con Ctrl+V en el campo seleccionado.</summary>
        private void EditarCampo(Keyboard k)
        {
            if (k == null || !CampoActivo) return;
            var e = pagina[sel];

            if (k.backspaceKey.isPressed && e.contenido.Length > 0)
            {
                bool primero = k.backspaceKey.wasPressedThisFrame;
                repeticionBorrar -= Time.unscaledDeltaTime;
                if (primero || repeticionBorrar <= 0f)
                {
                    e.contenido = e.contenido.Substring(0, e.contenido.Length - 1);
                    repeticionBorrar = primero ? 0.45f : 0.05f;
                }
            }

            bool ctrl = k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
            if (ctrl && k.vKey.wasPressedThisFrame)
            {
                string pegado = (GUIUtility.systemCopyBuffer ?? "").Replace("\n", "").Replace("\r", "").Trim();
                e.contenido = (e.contenido + pegado).Length > e.maximo ? (e.contenido + pegado).Substring(0, e.maximo) : e.contenido + pegado;
            }
        }

        private static bool EnterPulsado()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            return (k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                   || (g != null && g.buttonSouth.wasPressedThisFrame);
        }
    }
}
