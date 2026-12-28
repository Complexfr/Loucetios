<p align="center"><img src="assets/logo.png" width="140" alt="Logotipo de Loucetios"></p>

<p align="center"><a href="README.md">Français</a> · <a href="README.en.md">English</a> · <b>Español</b></p>

# Loucetios

Loucetios es un programa gratuito para Windows que busca los mejores ajustes de DCS World para su PC. Analiza el hardware, las opciones del juego y los archivos instalados, y propone una configuración adaptada. No se cambia nada hasta que usted lo pide.

Nunca escribe en la carpeta de instalación de DCS, para seguir siendo compatible con la verificación de integridad.

![Inicio de Loucetios](docs/es/accueil.png)

*Capturas hechas con un PC y vuelos de ejemplo. Las cifras mostradas no son una mejora prometida.*

## Índice

- [Estado del proyecto](#estado-del-proyecto)
- [Qué analiza Loucetios](#qué-analiza-loucetios)
- [Funciones](#funciones)
- [Uso](#uso)
- [Autoprueba](#autoprueba)
- [Verificación de integridad](#verificación-de-integridad)
- [Límites](#límites)
- [Privacidad](#privacidad)
- [Preguntas frecuentes](#preguntas-frecuentes)
- [Compilar](#compilar)

## Estado del proyecto

La versión actual es la 0.6.1. El [registro de cambios](CHANGELOG.md) (en francés) enumera los cambios de cada versión.

Loucetios sigue en pruebas. La mejora real no se ha medido en un conjunto de PC, y el paso de la verificación de integridad aún no se ha probado en un servidor que la exija. Por ahora no se publica ningún ejecutable aquí: hay que [compilar el programa](#compilar).

| Configuración | Compatibilidad |
|---|---|
| Sistema | Windows 10 y 11, 64 bits |
| DCS World | Versión de Eagle Dynamics o de Steam |
| Pantalla | Monitor o VR |
| Idiomas | Francés, inglés, chino simplificado, hindi, español y árabe |
| Instalación | Ninguna, un solo ejecutable |
| Permisos de administrador | Nunca se piden |

## Qué analiza Loucetios

- **El PC:** procesador, tarjeta gráfica y su controlador, memoria RAM y de vídeo, pantallas, disco de DCS, alimentación, archivo de paginación y OpenXR.
- **DCS:** ubicación, versión, opciones actuales, `autoexec.cfg`, cachés de shaders y registro del juego.
- **Los añadidos:** mods y scripts de exportación, como los de Tacview o SRS.

Con esos datos estima un nivel de tarjeta gráfica y de procesador, y elige los ajustes según la resolución de su pantalla y su objetivo de imágenes por segundo. Cada propuesta muestra el valor actual, el valor recomendado, el impacto esperado y el motivo. Las fuentes de las reglas están en [SOURCES.md](SOURCES.md) (en francés).

![Ajustes propuestos](docs/es/reglages.png)

## Funciones

| Página | Qué permite |
|---|---|
| Inicio | Elegir un perfil (Rendimiento, Equilibrado o Calidad), pantalla o VR, y un objetivo de imágenes por segundo |
| Ajustes de DCS | Ver cada ajuste propuesto y desmarcar los que quiera conservar |
| Autoprueba | Buscar automáticamente las mejores opciones dentro de DCS |
| Mediciones | Medir los vuelos, compararlos y encontrar el componente que limita |
| Modo vuelo | Cerrar los programas elegidos, iniciar DCS y después restablecerlo todo |
| Mis presets | Guardar, aplicar y compartir tantas configuraciones como quiera |
| Scripts y mods | Medir el coste de los scripts de exportación, pausarlos y leer el análisis del registro |
| PC y Windows | Ver consejos para el PC, ajustar Windows y exportar un informe |
| Mantenimiento | Limpiar, guardar una copia de los controles e iniciar la reparación oficial de DCS |

## Uso

1. Cierre DCS.
2. Ejecute `Loucetios.exe`. El programa no está firmado: Windows puede mostrar «Windows protegió su PC».
3. En Inicio, elija Rendimiento, Equilibrado o Calidad, y después pantalla o VR.
4. Haga clic en «Optimizar DCS». En la página «Ajustes de DCS» puede desmarcar lo que quiera conservar.
5. «Deshacer el último cambio» restablece los valores anteriores.

El perfil Rendimiento nunca propone un valor más costoso que el suyo.

### Autoprueba

La página «Autoprueba» busca sola las mejores opciones gráficas. Calcule entre 20 y 40 minutos sin tocar el PC.

1. Loucetios inicia DCS y abre una escena corta en el mapa gratuito Caucasus: una ciudad, un aeródromo y nubes.
2. Mide sus opciones actuales y después cambia un ajuste cada vez. La escena se vuelve a cargar entre dos pruebas y DCS sigue abierto.
3. Conserva los ajustes cuyo efecto supera el 2 % y la variación normal de las mediciones, y luego comprueba el conjunto.
4. Cierra DCS, restablece sus opciones originales y aplica el resultado. «Deshacer el último cambio» lo anula.

![Final de una batería completa, aquí con un DCS simulado](docs/es/autotest.png)

La **batería completa** hace la misma búsqueda con mucha carga. Calcule entre 1 h y 1 h 30.

| Carga | Contenido |
|---|---|
| Escena tranquila | La escena de la autoprueba |
| 131 unidades | 96 vehículos, 4 barcos y 31 aviones |
| 361 unidades | 288 vehículos, 10 barcos y 63 aviones. Aquí se eligen las opciones |
| 811 unidades | 680 vehículos, 20 barcos y 111 aviones |

Los vehículos de ambos bandos se disparan en el aeródromo de Senaki. Todas las unidades son inmortales, para que la carga sea la misma de una prueba a otra. Cada carga se mide antes y después. Si DCS no soporta 811 unidades, la batería continúa sin ese nivel.

Condiciones: DCS cerrado al empezar, mapa Caucasus instalado e inicio de sesión automático en DCS. La prueba se hace en pantalla, no en VR. No cubre los ajustes que DCS solo lee al arrancar, como la resolución o las texturas, ni los de la cabina.

La autoprueba corta nunca sube un ajuste: una escena tranquila no muestra lo que cuesta en multijugador. La batería completa puede hacerlo con el perfil Calidad o Equilibrado, si el coste se mide con 361 unidades y el objetivo se mantiene con 811.

La autoprueba corta ha funcionado en DCS en un solo PC. La batería completa solo se ha comprobado con un DCS simulado.

### Presets

La página «Mis presets» guarda sus opciones gráficas, de cabina y de VR con un nombre, sin límite de cantidad. Puede aplicarlos, renombrarlos, eliminarlos y compartirlos. Un preset importado no cambia la resolución de su pantalla. Los ajustes fuera del menú de DCS y los de Tacview no se incluyen.

### Medir un vuelo

1. En la página «Mediciones», active la medición.
2. Deje Loucetios abierto y vuele al menos un minuto.
3. Vuelva a la página y actualícela.

Loucetios muestra las imágenes por segundo, el 1 % más bajo, los tirones y el componente que limita. La búsqueda guiada cambia un solo ajuste entre dos vuelos y lo conserva si mejora al menos un 3 %.

![Mediciones de un vuelo](docs/es/mesures.png)

La página «Scripts y mods» mide el coste de cada script de exportación y permite pausarlo.

### Modo vuelo

Loucetios pide a los programas que usted marca que se cierren, pone Windows en «Máximo rendimiento», inicia DCS y después lo restablece todo. Nunca se fuerza el cierre de ningún programa.

### Ajustes fuera del menú de DCS

El perfil Rendimiento propone dos, escritos en `autoexec.cfg`. Nunca vienen marcados, porque su mejora no se ha medido:

- objetos visibles hasta 60 km en lugar de 80;
- sin grabación de repeticiones.

## Verificación de integridad

Loucetios nunca escribe en la carpeta de instalación de DCS. Solo modifica estos elementos de `Saved Games\DCS`:

- `Config\options.lua`, el archivo que escribe el propio menú Opciones de DCS;
- `Config\autoexec.cfg`, solo si marca un ajuste fuera del menú. Sus propias líneas se conservan;
- `Scripts\Hooks\loucetios_mesure.lua`, solo mientras la medición está activa;
- `Scripts\Hooks\loucetios_autotest.lua`, las misiones `Missions\loucetios_autotest*.miz` y dos archivos en `Logs`, solo durante la autoprueba;
- `Scripts\Loucetios` y un bloque de tres líneas al principio de `Scripts\Export.lua`, solo si mide o pausa scripts. Las demás líneas no cambian;
- `Config\Input`, `Config\View` y `Scripts\Export.lua`, solo cuando restaura una copia de seguridad;
- registros, repeticiones y mediciones antiguos, enviados a la Papelera si los marca;
- `fxo` y `metashaders2`, las cachés de shaders, solo si pide vaciarlas. DCS las vuelve a crear.

Los valores propuestos se comparan con los que acepta su versión de DCS (`optionsDb.lua`, solo lectura).

La reparación de DCS inicia la herramienta oficial de Eagle Dynamics, o la de Steam. Es esa herramienta la que modifica entonces la instalación.

## Ajustes de Windows

Loucetios nunca pide permisos de administrador. Tras su confirmación, puede cambiar el modo de energía, el Modo de juego, la grabación en segundo plano y la tarjeta gráfica que usa DCS. Los valores anteriores se pueden restablecer desde la misma página.

## Límites

- Los niveles de tarjeta gráfica y de procesador de Inicio se estiman a partir de su nombre. Solo las páginas «Mediciones» y «Autoprueba» contienen mediciones.
- La temperatura del procesador no se lee: para eso hace falta un controlador del sistema.
- Loucetios no cambia los núcleos que usa DCS, que ya los reparte por sí mismo.
- La resolución del visor de VR no se detecta.

## Privacidad

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

Loucetios no se conecta a Internet. Las mediciones se quedan en su PC.

## Code signing policy

La firma aún no está activa. Está prevista la solicitud a SignPath Foundation. Cuando se acepte, esta sección incluirá su mención obligatoria y la lista de funciones.

## Preguntas frecuentes

**¿Cuántas imágenes por segundo voy a ganar?**
Depende del PC, de la misión y de los ajustes de partida. La página «Mediciones» compara sus propios vuelos, antes y después.

**¿Puedo volver atrás?**
Sí. Loucetios guarda una copia de sus opciones antes de cada cambio, y «Deshacer el último cambio» las restablece.

**¿Por qué Windows o mi antivirus muestra una alerta?**
El programa aún no está firmado, así que un antivirus puede señalarlo por error. En caso de duda, no lo abra: lea el código y compílelo usted mismo.

**¿Hay que cerrar DCS?**
Sí, para aplicar ajustes. DCS reescribe sus opciones al cerrarse y borraría los cambios.

**¿El launcher de DCS conserva los ajustes?**
Sí. Reescribe `options.lua` al abrirse, pero antes lee sus valores. Aplique los ajustes cuando esté cerrado.

**¿Cómo informo de un problema?**
Abra una [issue](https://github.com/Complexfr/Loucetios/issues). Puede adjuntar el informe de la página «PC y Windows», después de revisarlo.

## Archivos

- Copias de seguridad: `%LOCALAPPDATA%\Loucetios\sauvegardes`
- Presets: `%LOCALAPPDATA%\Loucetios\presets`
- Idioma elegido: `%LOCALAPPDATA%\Loucetios\langue.txt`
- Otros datos de Loucetios: `%LOCALAPPDATA%\Loucetios`
- Informe sin ventana: `Loucetios.exe --rapport informe.txt`

## Desinstalar

1. Desactive la medición y reactive los scripts pausados.
2. Deshaga los ajustes de Windows si lo desea.
3. Elimine `Loucetios.exe` y la carpeta `%LOCALAPPDATA%\Loucetios`.

## Compilar

Con el SDK de .NET 8 o posterior:

    dotnet build Loucetios.csproj -c Release

Pruebas, con una copia de sus archivos de DCS:

    dotnet run --project tests -- options.lua optionsDb.lua
    lua5.1 tests/sonde.lua
    lua5.1 tests/autotest.lua

Sin archivos de DCS:

    python3 tests/langues.py
    dotnet run --project captures -- images

## Traducir

Cada idioma es un archivo de la carpeta `langues`: una línea en francés, su traducción debajo y una línea vacía. `tests/langues.py` señala los textos que faltan. Las traducciones aún no han sido revisadas por jugadores nativos: las correcciones son bienvenidas.

## Licencia

MIT. La escena de la autoprueba procede de [DCS Graphics Optimizer](https://github.com/Fox3Luck/DCS-Graphics-Optimizer), también con licencia MIT; las escenas con mucha carga se derivan de ella con `missions/generer.py`: véase [missions/LICENCE.txt](missions/LICENCE.txt). Loucetios es un proyecto independiente, sin relación con Eagle Dynamics.
