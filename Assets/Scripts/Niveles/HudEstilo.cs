using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PrimalEcho
{
    // Estilo común de todas las pantallas del juego (pausa, nivel completado, game over, nombres de jefes).
    // Usa la misma fuente de píxeles del HUD y el mismo panel holográfico de los carteles y diálogos,
    // para que todos los textos se vean iguales.
    public static class HudEstilo
    {
        public static readonly Color Cyan = HoloText.Cyan, Naranja = HoloText.Orange, Verde = HoloText.Green,
            Texto = HoloText.Body, Apagado = new Color(.55f, .68f, .66f), Rojo = new Color(.95f, .35f, .25f),
            Relleno = HoloText.Fill;

        // ── Zona visible del juego ──
        // La cámara Pixel Perfect mantiene la proporción 16:9: si la ventana es más ancha o más alta, deja franjas
        // negras a los lados. Los textos y paneles se dibujan dentro de la imagen del juego, no sobre las franjas.
        private static int areaFrame = -1;
        private static Rect area;

        /// <summary>Rectángulo (en coordenadas de OnGUI) donde se ve el juego.</summary>
        public static Rect Area
        {
            get
            {
                if (areaFrame == Time.frameCount) return area;
                areaFrame = Time.frameCount;
                area = new Rect(0, 0, Screen.width, Screen.height);
                var cam = Camera.main;
                if (cam != null && cam.TryGetComponent(out PixelPerfectCamera ppc) && ppc.enabled
                    && ppc.cropFrame != PixelPerfectCamera.CropFrame.None && ppc.refResolutionX > 0 && ppc.refResolutionY > 0)
                {
                    float s = Mathf.Min((float)Screen.width / ppc.refResolutionX, (float)Screen.height / ppc.refResolutionY);
                    float w = ppc.cropFrame == PixelPerfectCamera.CropFrame.Letterbox ? Screen.width : Mathf.Round(ppc.refResolutionX * s);
                    float h = ppc.cropFrame == PixelPerfectCamera.CropFrame.Pillarbox ? Screen.height : Mathf.Round(ppc.refResolutionY * s);
                    area = new Rect(Mathf.Round((Screen.width - w) / 2f), Mathf.Round((Screen.height - h) / 2f), w, h);
                }
                return area;
            }
        }
        public static float AnchoPantalla => Area.width;
        public static float AltoPantalla => Area.height;

        /// <summary>Llamar al inicio de OnGUI: mueve el origen a la esquina de la zona visible del juego.</summary>
        public static void EmpezarGUI()
        {
            Rect a = Area;
            GUI.matrix = Matrix4x4.Translate(new Vector3(a.x, a.y, 0f));
        }

        /// <summary>Un píxel del arte = Ui píxeles de pantalla (igual que el HUD).</summary>
        public static int Ui => HoloText.Scale;

        public static float Ancho(string texto, int escala) => PixelHudFont.Measure(texto, escala);
        public static float Alto(int escala) => 8 * escala;

        public static void Caja(Rect r, Color color, float alpha)
        {
            Color old = GUI.color;
            GUI.color = new Color(color.r, color.g, color.b, color.a * alpha);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>Oscurece toda la pantalla.</summary>
        public static void Oscurecer(float alpha)
        {
            EmpezarGUI();
            Caja(new Rect(0, 0, AnchoPantalla, AltoPantalla), new Color(.01f, .03f, .05f, .78f), alpha);
        }

        /// <summary>Panel holográfico (fondo oscuro, borde de color y esquinas naranjas), igual al de los carteles.</summary>
        public static void Panel(Rect r, int ui, float alpha, Color borde)
        {
            r = new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height));
            float a = alpha * (.95f + .05f * Mathf.Sin(Time.unscaledTime * 17f));
            Caja(r, Relleno, a);
            Caja(new Rect(r.x, r.y, r.width, ui), borde, a);
            Caja(new Rect(r.x, r.yMax - ui, r.width, ui), borde, a);
            Caja(new Rect(r.x, r.y, ui, r.height), borde, a);
            Caja(new Rect(r.xMax - ui, r.y, ui, r.height), borde, a);
            int tick = 3 * ui;
            Caja(new Rect(r.x, r.y, tick, ui), Naranja, a); Caja(new Rect(r.x, r.y, ui, tick), Naranja, a);
            Caja(new Rect(r.xMax - tick, r.yMax - ui, tick, ui), Naranja, a); Caja(new Rect(r.xMax - ui, r.yMax - tick, ui, tick), Naranja, a);
        }

        /// <summary>Texto con la fuente del HUD. escala = Ui para texto normal, 2·Ui o 3·Ui para títulos.</summary>
        public static void Escribir(string texto, float x, float y, int escala, Color color, float alpha = 1f)
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            PixelHudFont.Draw(texto, Mathf.Round(x), Mathf.Round(y), escala, color);
            GUI.color = old;
        }

        /// <summary>Texto centrado en cx.</summary>
        public static void Centrado(string texto, float cx, float y, int escala, Color color, float alpha = 1f) =>
            Escribir(texto, cx - Ancho(texto, escala) / 2f, y, escala, color, alpha);

        /// <summary>Barra de vida de jefe con su nombre encima, con el estilo del HUD.</summary>
        public static void BarraJefe(string nombre, float porcentaje, Color color, float[] marcas = null)
        {
            EmpezarGUI();
            int ui = Ui;
            float width = Mathf.Min(260f * ui, AnchoPantalla * 0.5f), x = (AnchoPantalla - width) / 2f;
            float barH = 5 * ui, y = AltoPantalla - 18 * ui - barH;
            Panel(new Rect(x - 3 * ui, y - 3 * ui, width + 6 * ui, barH + 6 * ui), ui, 1f, Cyan);
            Caja(new Rect(x, y, width, barH), new Color(0f, 0f, 0f, .6f), 1f);
            Caja(new Rect(x, y, width * Mathf.Clamp01(porcentaje), barH), color, 1f);
            if (marcas != null)
                foreach (float u in marcas) Caja(new Rect(x + width * u - ui / 2f, y, ui, barH), new Color(1f, 1f, 1f, .6f), 1f);
            Centrado(nombre, AnchoPantalla / 2f, y - 13 * ui, ui, Texto);
        }
    }

    /// <summary>
    /// Turno de los textos en pantalla: solo uno a la vez y en orden.
    ///  1. Diálogos con NPC, aviso grande de jefe y la pantalla de nivel completado tapan todo lo demás.
    ///  2. Avisos (checkpoint, objetos, Kiro) y pensamientos de Kael se turnan: el que tiene el turno lo renueva
    ///     cada cuadro mientras se ve; los demás esperan en su fila.
    ///  3. La guía del tutorial y los carteles solo se ven cuando no hay nada de lo anterior.
    /// </summary>
    public static class Textos
    {
        private static object dueno;
        private static float renovado = -10f;
        private const float Gracia = 0.25f;

        private static bool Vigente => dueno != null && Time.time - renovado <= Gracia;

        /// <summary>Hay algo que tapa todo (diálogo, aviso de jefe o nivel completado).</summary>
        public static bool Bloqueado => NpcGuardian.HayDialogo || !string.IsNullOrEmpty(BarraEco.AvisoCentral) || LevelGoal.Completado;

        /// <summary>Hay un aviso o pensamiento en pantalla (la guía y los carteles se esconden).</summary>
        public static bool HayTexto => Vigente || Bloqueado;

        /// <summary>Pide (o renueva) el turno. Falso si otro texto lo tiene.</summary>
        public static bool Tomar(object quien)
        {
            if (Bloqueado) return false;
            if (Vigente && dueno != quien) return false;
            dueno = quien; renovado = Time.time;
            return true;
        }

        public static void Soltar(object quien) { if (dueno == quien) dueno = null; }

        /// <summary>Segundos para leer un texto con calma: 2 s base + 0.4 s por palabra (mínimo 3 s).</summary>
        public static float TiempoLectura(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return 0f;
            int palabras = texto.Split(new[] { ' ', '·', '\n' }, System.StringSplitOptions.RemoveEmptyEntries).Length;
            return Mathf.Max(3f, 2f + palabras * 0.4f);
        }
    }
}
