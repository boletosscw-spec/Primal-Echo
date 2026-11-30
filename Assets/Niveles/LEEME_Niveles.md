# Niveles de Primal Echo

En **Primal Echo → Niveles** están los comandos para abrir las escenas y construir los niveles desde los mapas JSON. El constructor lee los catálogos de arte y reutiliza la plantilla de Assets/Editor/Niveles/Plantillas al crear una escena. Assets/Niveles/Capas_Pintadas guarda los prefabs pintados del tutorial y del Valle.

| Nivel | Generador en Tools/niveles | Mapa en Assets/Niveles/Mapas |
| --- | --- | --- |
| Tutorial · Claro del Despertar | nivel0_tutorial.py | Nivel_00_Tutorial.json |
| Valle del Eco | nivel1_valle_del_eco.py | Nivel_01_Valle_del_Eco.json |
| Base Tecnológica | nivel2_base_tecnologica.py | Nivel_02_Base_Tecnologica.json |

El arte de la Base Tecnológica está en Assets/Arte/Base_Tecnologica. Su guía y los créditos de los recursos están en Docs.

## Alcance de Kael (valores actuales de PlayerController)

| Movimiento | Alcance |
| --- | --- |
| Salto | ~2,7 tiles de alto, ~6 de largo |
| Doble salto | ~4,9 de alto, ~9–10 de largo |
| Doble salto + dash | ~11–12 de largo |
| Géiser | ~7–9 de alto, más el doble salto |

El salto en pared no es obligatorio en ninguna parte: es un atajo.
