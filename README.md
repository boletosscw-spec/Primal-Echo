# Primal Echo: El mundo despertó

Videojuego 2D de plataformas y acción en pixel art, hecho en **Unity 6 (6000.0.38f1)**, con jugabilidad estilo Hollow Knight. Kael explora un mundo donde NÉMESIS, una IA, decidió eliminar a la humanidad para salvar la Tierra.

## Abrir el proyecto
1. Instala Unity **6000.0.38f1** con Unity Hub.
2. Unity Hub → *Add project from disk* → selecciona esta carpeta.
3. Abre `Assets/Escenas/Menu/Menu_Inicio.unity` y pulsa Play.

## Carpetas del proyecto

- **Escenas** en Assets/Escenas. El menú abre el Tutorial, que lleva al Valle del Eco y luego a la Base Tecnológica.
- **Plantillas y herramientas** en Assets/Editor/Niveles. Las plantillas del generador y de URP están en su subcarpeta Plantillas.
- **Arte, audio y recursos** en Assets/Arte, Assets/Audio y Assets/Resources. Las carpetas Kael y Jefes reúnen sus recursos de juego.
- **Diseño de niveles** en Assets/Niveles/Mapas y Assets/Niveles/Capas_Pintadas. Las paletas están en Assets/Tiles y los generadores en Tools/niveles.
- **Configuración** en Assets/Configuracion comprende controles, renderizado 2D y el material físico de Kael.
- **Código del juego** en `Assets/Scripts`, con `Kael`, `Enemigos`, `Jefes` e `Interfaz`. Esta última reúne `Menu_Principal` y `En_Partida`.
- **Material de diseño y promoción** en `Docs/Referencias_Visuales` y `Docs/Promocion`. Los respaldos locales están en `Respaldos`.

## Niveles
- **Nivel 1 · Valle del Eco** y **Nivel 2 · Base Tecnológica**: los mapas de los tres niveles están en `Assets/Niveles/Mapas`.
- En **Primal Echo → Niveles** están los comandos para abrir y construir los niveles actuales desde sus mapas JSON.
- Leyenda y reglas de diseño en `Assets/Niveles/LEEME_Niveles.md`.

## Cinemática del Valle del Eco

La secuencia de Kael en el risco forma parte del Nivel 1. Sus imágenes están en Assets/Arte/Valle_del_Eco/Cinematica.

## Controles
| Acción | Teclado | Control Xbox |
| --- | --- | --- |
| Moverse | A/D o flechas | Stick / cruceta |
| Saltar / doble salto | Espacio | A |
| Lanza (arriba o abajo para dirigir) | J / Z / clic izq. | X |
| Impulso en tierra o en el aire | Shift / C | RB / RT |
| Carrera tras el impulso en tierra | Mantén Shift / C y avanza | Mantén RB / RT y avanza |
| Deslizarse por una pared | En caída, mantén la dirección hacia la pared | En caída, inclina el stick hacia la pared |
| Saltar desde una pared | Espacio junto a la pared | A junto a la pared |
| Picado diagonal con lanza | En el aire, abajo + izquierda o derecha + J | En el aire, stick en diagonal hacia abajo + X |
| Arco (una flecha) | K / X / clic der. | Y |
| Fijar apuntado (8 direcciones) | Ctrl | LT |
| Bloquear | L / F | LB |

Un ataque de lanza hacia abajo rebota al golpear a un enemigo o unas espinas. El rebote recupera el impulso aéreo y el doble salto.

Las secuencias de estos movimientos están en la carpeta `Assets/Resources/Kael/Movimiento` y usan los sprites de Kael.
