# Isla Lab 0.9.0 · Reproductor experimental para Windows x64

La cápsula funciona independientemente de Isla.exe. Abre los ajustes con clic derecho o con el engranaje. Para salir pulsa **Salir de Lab**. Una segunda apertura muestra los ajustes de la primera instancia. Cierra cualquier versión anterior antes de abrir la 0.9.0. Comparten el identificador de instancia.

## Edición híbrida con la interfaz original

Para reproducir la apariencia de Isla 2.4, ejecuta `./build-wpf.ps1 -Verify` desde esta carpeta en Windows x64 con Rust, PowerShell y el entorno de compilación del proyecto original. La salida predeterminada está en `target/isla-wpf`. Mantén juntos `Isla.exe`, `compact.bin`, `Isla-WPF.exe`, `isla_core.dll` y las dos licencias. Cierra la instancia anterior desde la bandeja y abre el `Isla.exe` de esta carpeta.

El arranque experimental de Rust usa una ventana Win32 por capas. Lee de `compact.bin` solo las formas y etiquetas que necesita para componer la hora, fecha o batería. La compilación genera estos recursos a 96 DPI con la vista original. `-Verify` compara la cápsula horizontal de prueba sin portada y permite un nivel de redondeo en bordes translúcidos.

El clic o el paso del cursor abre el reproductor y el clic derecho abre ajustes. WPF toma el control hasta salir, también al volver a contraer la isla. Las notificaciones, atajos y demás integraciones de WPF se activan a partir de ese momento. Los modos fijado, lectura, ocultación inteligente, otros anclajes, monitor explícito, escalas y temas personalizados inician directamente en WPF. Para usar todas las integraciones desde el arranque abre `Isla-WPF.exe`.

La interfaz híbrida precompila las dos vistas XAML con MSBuild. Dibuja por software de forma predeterminada y separa la sombra del contenido animado en fondos opacos. Usa `Isla-WPF.exe --wpf-auto` para permitir que WPF elija el modo de dibujo. Esta opción puede reducir el uso de CPU a cambio de más memoria. Cada proceso elige su propio modo de dibujo.

La edición híbrida comparte el XAML, el código de interfaz y las preferencias de Isla en C#. Usa Rust para el volumen principal, el medidor de audio, la paleta de la portada, la búsqueda de registros recientes de Codex y las métricas de CPU, RAM y GPU. La gestión de sesiones, los widgets y las demás integraciones siguen en C#. El inicio automático utiliza la misma entrada que Isla original. No se importan preferencias o notas desde el prototipo GDI. El binario ligero se sigue compilando con `cargo build --release --bin isla-lab`.

Con `-Verify` se compilan dos ejecutables de comprobación, uno con los servicios originales y otro con Rust. Se compara el contenido binario de 30 PNG a 96 ppp con entradas controladas y animaciones desactivadas. La prueba cubre las ocho secciones de configuración, los ocho widgets y catorce estados adicionales, incluido un PNG decodificado desde memoria. No cubre datos en vivo, todos los niveles de escala ni las transiciones en movimiento. Los ejecutables de comprobación admiten `--measure` para abrir una ventana de rendimiento temporal durante nueve segundos, sin bandeja ni los servicios completos de la aplicación.

La prueba adicional `--scan` compara veinte lecturas forzadas sobre un registro sintético de 2 MiB con el dato válido cerca del final. También comprueba cinco lecturas de Claude Code y Gemini CLI con mensajes repetidos, registros sin identificador y una línea incompleta. Mide asignaciones acumuladas de .NET, sin incluir las de Rust. Para repetir la medición de RAM y CPU usa `./measure-wpf.ps1 -TestDirectory <carpeta-visual>` con la carpeta que imprime `-Verify`. Pasa `-Static` para omitir la onda simulada. Cada variante se ejecuta por separado y se toman diez muestras después de 2,3 segundos de arranque. Las actualizaciones de la onda cuentan llamadas del temporizador, no fotogramas presentados.

En la edición híbrida, Rust también lee los registros locales de Claude Code y Gemini CLI. Solo envía a la interfaz las fechas, los identificadores y los conteos. Se mantienen los límites de 40 archivos y 32 MB por agente. Los documentos JSON de más de 2 MB y las líneas JSONL de más de 2 MiB se omiten y se marcan como lectura parcial. Los datos comprimidos de portadas e iconos se liberan al terminar la decodificación.

## Estilo de Isla

El reproductor y la barra superior reutilizan los trazados de la versión en C# de [Lucide.xml](../Lucide.xml) con su [licencia](../LICENSE-Lucide.txt). El archivo `src/lucide.alpha` contiene las máscaras de cobertura y se incluye en el ejecutable. Para regenerarlo tras editar los iconos ejecuta `./generate-icons.ps1` en PowerShell para Windows con WPF. La aplicación de Rust no requiere WPF al ejecutarse.

## Movimiento y ajustes

La apertura tiene un rebote suave y el cierre dura 220 ms. Los controles del reproductor, las pestañas y las filas de los interruptores se resaltan al pasar el cursor. Si Windows desactiva las animaciones del área cliente, los cambios de tamaño, pestaña e interruptores son inmediatos.

## Panel de herramientas

Los seis botones superiores cambian el panel derecho sin interrumpir el reproductor. El indicador se desliza entre pestañas y utiliza el color elegido para la onda.

- **Rendimiento** muestra CPU, RAM y GPU.
- **Archivos** acepta hasta 24 referencias temporales. Arrastra una fila a una carpeta para solicitar una copia. La equis quita la referencia. Al superar el límite se descarta la más antigua.
- **Notas** muestra las cinco primeras líneas de los primeros 2 KiB de `%LOCALAPPDATA%\DDIslandLab\Notas.txt`. Pulsa **Editar nota** para abrir el editor de Isla. Admite texto UTF-8 de hasta 256 KiB. Guardar comprueba si el archivo cambió desde la apertura. Cancelar pide confirmación si hay cambios. La vista se actualiza cada dos segundos mientras está abierta.
- **Pomodoro** ofrece enfoque de 25 minutos y descansos de 5 o 15. Cambiar de duración reinicia el contador. Funciona con la isla contraída. Al terminar muestra un aviso salvo en modo silencioso.
- **Avisos** conserva en memoria los últimos 40 avisos detectados. Puede omitir avisos simultáneos. Se vacía al pulsar Limpiar, desactivar avisos o salir.
- **Agentes** consulta registros locales al abrir el panel y cada minuto mientras está visible. Para Codex busca eventos de consumo en los últimos 2 MiB de hasta cuatro archivos recientes de sesiones. Muestra los tokens de la sesión encontrada y la cuota restante cuando hay límites vigentes. Las flechas permiten consultar presupuestos y consumos de otros siete agentes registrados por Isla en `HKCU\Software\DDIsland\UsageBook`. Una raya indica falta de datos. Lab no consulta servicios externos.

## Historial de navegación

Abre la campana, selecciona **Navegación** y pulsa **Recibir**. En las opciones de la [extensión Isla](../web-isla) pulsa **Importar últimas páginas** y acepta el permiso temporal. Requiere el puente nativo del proyecto para Chrome o Edge. Si la versión C# ya está escuchando, desactiva su recepción web antes de usar Lab.

La recepción se cierra tras un lote, al cancelar o a los 90 segundos. No se importa automáticamente al abrir la pestaña. La extensión envía hasta 50 páginas de los últimos siete días. Se descartan parámetros y fragmentos. Las rutas pueden contener información personal. Cada lote reemplaza el anterior en memoria. Haz clic en una fila para revisar la URL y confirmar su apertura. **Limpiar** borra solo la lista seleccionada en Isla. Esta integración cubre la importación manual de páginas y deja los avisos de sitios a cargo de Windows.

## Enfoque y estilo

El icono del pájaro en la bandeja abre los ajustes con un clic. El botón derecho permite activar No molestar o Lectura y salir. En **General** se eligen el anclaje, la visibilidad y el inicio con Windows. **Enfoque** incluye los interruptores y cuatro opciones de animación (Ninguna, Lenta, Normal y Rápida). Windows puede desactivar las transiciones.

En **Diseño** se eligen el tema, el color de la onda y el tamaño (85 %, 100 % o 115 %). Clásico usa el fondo original y AMOLED usa negro puro. Cristal combina un degradado con opacidad de 75 %, 90 % o 100 %. Personal abre el selector de Windows al pulsar **Elegir color de fondo**. Isla oscurece los colores brillantes para mantener el contraste. Se conservan las preferencias de las versiones anteriores.

- **No molestar** pausa los avisos de Rust Lab. **Modo lectura** también reduce la vista compacta al reloj y detiene las ondas compactas. Al activar Lectura aparece **Calidez** con tres intensidades y la opción de apagarla. Está apagada por defecto. Una capa naranja temporal cubre el escritorio virtual, deja pasar los clics y se elimina al salir de Lectura o cerrar Lab. No cambia la calibración ni la luz nocturna de Windows. La intensidad elegida se conserva.
- **Avisos de Windows** viene desactivado. Si lo habilitas, Windows puede pedir permiso. Con permiso se consulta cada dos segundos el aviso más reciente y se muestra durante cuatro segundos. Se usa el nombre de la aplicación y su icono si está disponible. El historial conserva solo la hora de detección y el nombre de la aplicación. Si Windows deniega el permiso o no admite esta integración, el panel muestra el estado. Tras salir de No molestar o Lectura, los avisos anteriores quedan descartados.
- El primer color utiliza el tono de la portada cuando existe. Las otras opciones aplican un tono fijo. Las preferencias se guardan en `%LOCALAPPDATA%\DDIslandLab\options.txt`.
- La onda se dibuja directamente en la memoria de la ventana. En reproducción estable al 100 % se actualiza solo la franja de 207 × 28 píxeles entre cambios del reloj de la pista. La ventana se redibuja por completo cuando cambian la sesión, los controles o los datos de rendimiento. Con otras escalas se redibuja y escala el panel completo. Para probar la ruta anterior, inicia el ejecutable con `--direct2d`.

## Uso de la cápsula

- Pulsa la portada, el reloj o los anillos para expandir. Pulsa la cabecera para contraer. Al reproducir, la vista compacta muestra portada, ondas y controles multimedia.
- Arrastra desde esas zonas para mover la isla. Suéltala a 14 píxeles o menos de un borde lateral o superior del área de trabajo para acoplarla. En los laterales, arrastra desde la portada o las ondas. También puedes elegir Libre, Arriba, Izq. o Der. en Ajustes.
- **Fijar abierta** mantiene la isla expandida y suspende la ocultación inteligente. Desfija con la chincheta de la cabecera o desde Ajustes. La ocultación inteligente es opcional y actúa cuando la ventana activa tapa la isla. Acerca el puntero a su ubicación para recuperarla.
- **Iniciar con Windows** está desactivado inicialmente. Si lo activas, se registra la ruta del ejecutable actual como DDIslandRustLab en la clave Run del usuario. Desactívalo antes de mover o borrar el archivo. La preferencia de inicio es independiente de la versión estable.
- La posición y preferencias de visibilidad se guardan en `%LOCALAPPDATA%\DDIslandLab`. En modo --bench se ignoran esos archivos, no se modifican las preferencias de inicio y se permite una instancia de prueba independiente.
- Usa el último icono del reproductor para alternar entre Rendimiento y Reproductores. Puedes seleccionar una sesión o dejar que Windows la elija automáticamente. La lista se actualiza al abrirla y muestra dos sesiones por página. Si desaparece la sesión seleccionada, se recupera el modo automático. Mezclador y Salida de audio abren la configuración de Windows.
- La sesión actual se consulta cada 1,5 segundos. La isla muestra título, artista y portada JPEG o PNG cuando están disponibles. Los botones anterior, reproducir o pausar y siguiente usan la sesión elegida. Solo el modo automático admite las teclas multimedia globales como alternativa.
- Arrastra la onda para cambiar de posición en reproductores compatibles. El cursor indica el tiempo de la pista y las barras reflejan el nivel reciente de la salida de audio del sistema. Pulsa la duración para alternar con el tiempo restante.
- Pasa el puntero sobre el altavoz para desplegar el volumen. Pulsa el altavoz para silenciar, arrastra la barra o usa la rueda en la vista ampliada.
- CPU y RAM se actualizan cada tres segundos. El panel ampliado añade la GPU y muestra hasta 20 muestras de cada métrica. El historial empieza al expandir y se descarta al contraer. La GPU muestra la ocupación del motor con mayor uso, agrupando los procesos del mismo motor. Una raya indica que aún no hay datos o que Windows no ofrece el contador.

El prototipo usa Win32, GDI, WinRT, PDH y Core Audio. No instala servicios ni reemplaza la versión estable. Todavía faltan los perfiles y otros widgets de la versión estable.

## Compilación y pruebas

Desde esta carpeta, con Rust estable y un enlazador para Windows x64.

~~~powershell
cargo test --locked
cargo build --release --locked
.\target\release\isla-lab.exe --expanded
~~~

Para probar el renderizado sin metadatos y con una pista ficticia, establece ISLA_LAB_PREVIEW en la ruta de un PNG de prueba antes de ejecutar cargo test. Se sobrescribirá ese archivo. Si también defines ISLA_MENU_PREVIEW, se renderiza el selector de sesiones. ISLA_VIEW admite compact, side, settings, style, notice, reading y example (requiere Calculadora de Windows) para mostrar distintas vistas. ISLA_GPU_TEST habilita las comprobaciones locales de contadores y sesiones de Windows sin cambiar el audio.

## Comparación local

Cierra el prototipo con clic derecho, deja una instancia de Isla abierta y ejecuta en PowerShell.

~~~powershell
.\compare.ps1 -Expanded
~~~

Omite -Expanded para probar la cápsula compacta. El script inicia el prototipo, espera dos segundos y toma 30 muestras de ambos procesos. El prototipo se cierra automáticamente tras 35 segundos. Usa -Binary si el ejecutable está en otra carpeta.

La CPU se calcula sobre todos los procesadores lógicos. La memoria residente incluye páginas compartidas. El script no cambia la vista de la aplicación estable ni el estado de reproducción. Registra esas condiciones para comparar ejecuciones. Las aplicaciones tienen funciones distintas y la prueba no aísla el efecto del lenguaje.

### Comparación del dibujo

Desde rust-lab ejecuta `./compare-renderers.ps1 -Baseline C:\ruta\isla-lab-0.5.exe`. Usa -Binary para indicar la ruta de la compilación nueva y -Compact para medir la cápsula. Se abren tres instancias de prueba simultáneas con preferencias temporales, sin bandeja ni notificaciones. No interactúes con las ventanas durante los 35 segundos de la prueba. La salida compara el ejecutable anterior, el nuevo con Direct2D solicitado y el nuevo con el dibujo predeterminado. Los porcentajes de CPU se normalizan por el número de procesadores lógicos. Las cifras dependen del hardware, del estado de reproducción y de la carga del sistema.
