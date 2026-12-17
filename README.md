# Isla 2.4.1 — Rendimiento

La pestaña Rendimiento muestra tres anillos con el uso del sistema. CPU en verde, RAM en violeta y GPU en azul. Se actualizan cada tres segundos mientras el widget está visible. Una raya indica que Windows no ha proporcionado el dato.

## Minimal Player

- Pasa el cursor sobre el altavoz para desplegar la barra vertical. Arrastra, usa la rueda o enfoca el altavoz y pulsa las flechas arriba y abajo. Pulsa Escape para cerrar la barra. Un clic en el altavoz silencia o reactiva el sonido.
- Pulsa los auriculares para elegir un reproductor, cambiar la salida o abrir el mezclador de Windows.
- Pulsa la duración para alternar entre tiempo total y restante. La onda conserva la búsqueda por clic, arrastre y teclado.
- Haz doble clic en la portada para intentar traer al frente la ventana de la aplicación. Si Windows no permite identificarla o activarla se muestra el selector. En navegadores puede abrirse otra ventana del mismo navegador.
- Los títulos largos se desplazan al abrir la isla y al pasar el cursor. Esta animación se desactiva con el ahorro de energía o las animaciones deshabilitadas.

## Ahorro de energía

En **Panel → General**, activa **Ahorro de energía** para reducir la frecuencia del medidor de audio a unas cinco muestras por segundo. La detección del agente activo pasa de 3 a 9 segundos, los contadores de mensajería de 3 a 6 segundos y el uso de IA de 1 a 3 minutos. La opción se guarda en este equipo y viene desactivada.

El monitor compara las rutas, tamaños y fechas de modificación de los registros recientes para reutilizar los recuentos completos durante el día. La actualización manual vuelve a leer los registros. La caché en memoria guarda métricas y metadatos de archivos.

## Reproductor

La barra muestra el nivel reciente de la salida de Windows mientras se reproduce música. El color indica el progreso de la pista. Pulsa o arrastra para buscar una posición en reproductores compatibles. También puedes usar las flechas con la barra enfocada.

Pulsa el altavoz para silenciar o reactivar el sonido del sistema. La rueda sobre el altavoz o la barra de volumen cambia el nivel en pasos de dos puntos. Los auriculares abren la selección de reproductor y salida, el mezclador y los ajustes de Windows.

El contador de mensajes consulta la lista de procesos una vez por ciclo para todas las aplicaciones compatibles.

## Rendimiento

Con la isla compacta y en silencio, el medidor pasa de 65 a 195 ms entre muestras tras aproximadamente un segundo. Recupera la frecuencia habitual al detectar sonido o al expandir la isla. Sin temporizador activo, el panel de hora y batería se actualiza cada cinco segundos y al cambiar el minuto.

Para medir la instancia de esta carpeta, ejecuta `powershell.exe -NoProfile -File .\measure-isla.ps1 -Seconds 60`. El script toma una muestra por segundo y muestra el porcentaje medio de CPU sobre todos los procesadores lógicos, memoria residente, memoria privada y el máximo de identificadores abiertos observado. No guarda registros.

Para comparar versiones, espera el mismo tiempo tras cada inicio y repite cada prueba con el mismo perfil, dispositivo y estado de reproducción. Mide por separado la cápsula en silencio, con música y con el reproductor expandido.

## AI Monitor

Abre la pestaña de destellos y pulsa el nombre del agente para cambiarlo. En **Panel → AI Monitor** configura presupuestos personales y consulta los últimos siete días. Auto identifica procesos con nombres conocidos y, en terminales o aplicaciones no reconocidas, usa el registro compatible más reciente. La detección de carpetas y ejecutables es orientativa.

- Codex muestra cuotas vigentes y el último porcentaje consumido observado por día desde la instalación. Los registros pueden llegar con retraso.
- Claude Code y Gemini CLI estiman tokens desde los registros de sesión locales compatibles. Se revisan hasta 40 archivos recientes y 32 MB por agente. Se incluyen tokens de caché cuando aparecen. Los importes pueden ser parciales.
- Cursor, GitHub Copilot, OpenCode, Ollama y Antigravity usan totales diarios introducidos manualmente. Las barras circulares de presupuesto muestran los tokens restantes del límite personal diario y móvil de 7 días.
- Los avisos se activan al detectar consumos desde el 75, 90 y 100 %. Los resúmenes se guardan localmente durante un máximo de 31 días. No se exportan con los perfiles.

Iconos de marca de @lobehub/icons-static-svg 1.107.0 bajo [licencia MIT](LICENSE-LobeIcons.txt).

## Indicador de Codex

En la isla ampliada, abre la pestaña de destellos para ver el porcentaje restante de las ventanas de Codex y la fecha y hora local de reinicio (↻). Los tokens son el total acumulado de la última sesión local detectada, no un saldo. En General puedes ocultar el porcentaje de la cápsula. La batería y los avisos de privacidad tienen prioridad.

Isla revisa cada minuto los últimos registros token_count en CODEX_HOME/sessions o .codex/sessions del usuario. No requiere claves ni transmite datos. El botón de actualización vuelve a leer el registro local. La hora del registro indica su antigüedad. La información puede retrasarse, corresponder a la cuenta usada anteriormente en Codex o no estar disponible. Los porcentajes vencidos se ocultan.

## Actividad

En **General**, la detección de juegos utiliza la señal de Direct3D exclusivo de Windows en la pantalla de la isla. Para juegos sin bordes puedes usar también la ocultación en pantalla completa. La chincheta conserva su prioridad sobre la detección de juegos.

En **Avisos** se pueden activar o desactivar los cambios de USB y Wi-Fi, las copias desde la bandeja y los indicadores de micrófono y cámara. Las copias indican envío al portapapeles o aceptación del arrastre por el destino, sin medir el progreso de la transferencia.

Micrófono y cámara están desactivados inicialmente. La detección consulta cada tres segundos las marcas de uso de Windows y el silencio del micrófono predeterminado. No captura audio ni video. Si una misma aplicación usa ambos dispositivos, se indica una posible videollamada. Puede haber falsos positivos, retrasos o aplicaciones no detectadas. El silencio dentro de una aplicación puede diferir del silencio del dispositivo.

## Interfaz

El panel incorpora navegación y selectores con iconos, indicadores animados y controles deslizantes con valores flotantes. En **Apariencia → Color** elige el acento para la navegación, el tema activo y los controles. Los interruptores conservan el azul de activación.

Los iconos vectoriales de navegación, widgets y reproducción provienen de Lucide 0.468.0. Se incluyen en el ejecutable con [su licencia](LICENSE-Lucide.txt).

## Perfiles

En **Panel → Perfiles**, elige Personal, Trabajo, Estudio, Juegos o Multimedia. Personal parte de tu configuración anterior. Cambia los ajustes en Apariencia y General. Cada perfil conserva su tema, color, forma, movimiento, opacidad, desenfoque de portada, borde luminoso, color de portada, expansión al pasar el cursor, miniislas, indicador lateral y ocultación inteligente y en pantalla completa.

El desenfoque usa la portada en el fondo del reproductor ampliado. El valor cero lo desactiva. La ubicación y el tamaño siguen asociados al monitor. La chincheta, los permisos, los modos de concentración y los datos personales se mantienen independientes de los perfiles.

Los atajos globales son opcionales. Con Ctrl + Alt + Mayús, pulsa 1 a 5 para cambiar de perfil, I para mostrar u ocultar la isla y P para abrir Perfiles. Si otro programa tiene reservado algún atajo, Isla libera el conjunto.

Exportar guarda los cinco perfiles en JSON. Importar valida el archivo y pide confirmación antes de sustituirlos. Para conservar los anteriores, expórtalos primero.

## Productividad

Abre **Panel → Productividad** para buscar, copiar, marcar favoritos y administrar hasta 30 notas locales. En el widget Notas, pulsa **+** para crear una nota o **Todas** para volver al panel. Se guardan sin cifrar en el perfil de Windows.

El historial de copias se activa expresamente en cada sesión. Conserva en memoria hasta 30 textos de 8000 caracteres como máximo. Se omiten los formatos de exclusión reconocidos, pero puede incluir información sensible. Desactivar el historial o salir de Isla borra todas las copias de la lista, incluidos sus favoritos. El portapapeles de Windows se mantiene intacto.

## Pantallas

En **Panel → Apariencia → Monitor**, elige una pantalla o arrastra la isla hasta que el cursor cruce al otro monitor. Se conserva una sola isla. Cada pantalla recuerda su anclaje, alineación, posición libre y tamaño. Si la pantalla elegida se desconecta, Isla usa la principal hasta que se reconecte o elijas otra posición. Los perfiles dependen del identificador de pantalla asignado por Windows.

El volumen sigue siendo el del sistema. Mayús + rueda controla el brillo del monitor de la isla si admite DDC/CI. La ocultación se calcula según la ventana activa y la pantalla de la isla.

## Widgets

Arrastra los iconos de las siete pestañas para ordenar los widgets. En Fecha, escribe un evento por día y pulsa Intro. Los días con evento llevan un punto. Notas guarda automáticamente la nota seleccionada. Los eventos y la nota se almacenan sin cifrar en el perfil de Windows.

En Enfoque, pausa el temporizador y pulsa la duración para iniciar una sesión nueva de 5 a 90 minutos. Rendimiento consulta CPU, RAM y el motor de GPU con mayor uso mientras la vista está abierta. Clima envía la ciudad a [Open-Meteo](https://open-meteo.com/) al buscar y muestra la primera coincidencia.

## Multimedia

Desliza horizontalmente sobre la portada o el título para cambiar entre sesiones multimedia de Windows. El selector de salida muestra primero el dispositivo en uso. En los laterales, los controles de reproducción sustituyen a los accesos de Lectura y No molestar mientras hay una sesión multimedia. Ambos modos siguen disponibles en el panel.

Activa **Color de la portada** para teñir el fondo del reproductor. Las barras representan el nivel reciente de la salida de audio del sistema.

En **Letra → Buscar en LRCLIB**, Isla envía el título y el artista a [LRCLIB](https://lrclib.net/docs) solo al pulsar el botón. Se necesita una versión con marcas de tiempo y una posición de reproducción disponible. La letra se descarta al cambiar de canción.

## Movimiento

En **Panel → Apariencia → Animaciones**, elige **No**, **Suave**, **Normal** o **Rápida**. La velocidad normal es la predeterminada. Si Windows tiene desactivadas las animaciones, las transiciones de la isla son inmediatas. El ajuste afecta a la apertura, la forma, los controles, las portadas y los avisos.

Mientras arrastras la isla hacia un lateral, la atracción empieza a 36 unidades de pantalla del borde. Suéltala a 12 unidades o menos para acoplarla. Arrástrala hacia el centro para volver al modo libre.

Cápsula flotante para Windows con reloj, batería o fecha, controles multimedia y temporizador de 25 minutos.

Abre Isla.exe para iniciar. Haz clic para expandir o contraer la isla. El clic derecho permite ocultarla o salir. Para recuperarla, pulsa su icono en el área de notificación.

## Compilación

En Windows de 64 bits con .NET Framework 4.x y WPF, cierra Isla desde su menú y ejecuta en PowerShell desde la carpeta del proyecto:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

El script genera Isla.exe con la interfaz XAML integrada.

## Opciones de escritorio

En Windows 10 1809 o posterior, pasa el cursor sobre la cápsula para abrirla. Al retirarlo se contrae automáticamente. Con clic derecho puedes desactivar esta función, elegir entre tres posiciones superiores, tres tamaños y tres colores, o activar el inicio con Windows para el usuario actual. Las preferencias se guardan en el registro del usuario. Si mueves el ejecutable, desactiva y vuelve a activar el inicio automático desde la nueva ubicación.

La vista ampliada muestra título, artista y portada cuando el reproductor comparte esos datos con Windows. Los botones multimedia siguen funcionando sin metadatos.

Para probar la carga de la interfaz, el temporizador y el acceso al administrador multimedia, ejecuta en PowerShell:

```powershell
(Start-Process .\Isla.exe -ArgumentList '--test' -Wait -PassThru).ExitCode
```

El código 0 indica que la prueba pasó.

## Reproducción y audio

El menú inferior izquierdo permite seguir la sesión que Windows considera activa o elegir una sesión específica. Al desaparecer la sesión elegida, Isla vuelve al modo automático. El avance depende de los datos y permisos del reproductor. Si no permite buscar, la barra queda desactivada. Los colores se adaptan a la portada cuando está disponible.

Las seis barras muestran el historial reciente del nivel de pico de la salida predeterminada, sin guardar audio. El volumen y el menú de salida afectan a Windows en general. Las aplicaciones que tienen una salida fija pueden seguir usando su dispositivo propio. Si el cambio directo no está disponible, usa Ajustes de sonido desde el mismo menú.

La prueba también comprueba las salidas, la lectura del volumen y las sesiones disponibles. Requiere una salida activa y, si hay reproducción, un título accesible. Guarda los recuentos en isla-test.log.

## Avisos de conexión

Isla muestra durante tres segundos los cambios de conexión de Bluetooth clásico y de bajo consumo que informa Windows. En equipos con batería también avisa al conectar o retirar el cargador. Los dispositivos que ya están conectados al abrir Isla no generan avisos.

Haz clic derecho y elige «Probar aviso» para ver una muestra. Desmarca «Avisos de Bluetooth y batería» para silenciarlos. Las transiciones respetan la preferencia de animaciones de Windows.

## Notificaciones de aplicaciones

En el menú de clic derecho abre «Notificaciones de aplicaciones». «Probar con un ejemplo» usa datos ficticios. La integración viene apagada. «Activar avisos de Windows» solicita confirmación y, si hace falta, permiso del sistema para acceder a las notificaciones de todas las aplicaciones.

Mientras esté activa, Isla consulta el centro de notificaciones cada dos segundos, ignora los avisos anteriores al inicio de la escucha y agrupa los que aparecen en una consulta. Solo muestra la aplicación y «Nuevo aviso» salvo que actives «Mostrar también el título». La primera línea puede contener información privada. No se guardan mensajes en disco. Desactivar la función detiene la consulta sin cambiar permisos de Windows.

Las aplicaciones deben enviar sus avisos al centro de notificaciones. Los avisos exclusivamente internos o retirados entre consultas pueden no aparecer, y algunos silenciados por Windows pueden seguir llegando a Isla.
Los avisos muestran el icono que Windows proporciona para la aplicación. Si falta o se agrupan varias aplicaciones, se utiliza el símbolo genérico. La vista previa usa el icono local de WhatsApp o de la Calculadora cuando está disponible.

## Iconos y contadores internos

En **Notificaciones de aplicaciones** puedes elegir una imagen PNG, JPEG o ICO de hasta 4 MB para la última fuente que apareció en Isla. El reemplazo tiene prioridad y se guarda como miniatura en el registro del usuario. «Restaurar icono automático» elimina el reemplazo. Isla consulta el logo de Windows, el ejecutable y los destinos de accesos directos con nombre coincidente. Mantiene una caché temporal en memoria. Las fuentes con el mismo nombre comparten el reemplazo.

**Detectar contadores de mensajería** es opcional. Cada tres segundos compara el contador inicial del título de ventanas de WhatsApp, Telegram, Discord, Slack, Teams y Signal. Reconoce formatos como «(3) Chat» y «[3] Chat». La primera lectura establece la referencia. Solo avisa al aumentar. No guarda los títulos ni consulta conversaciones. Los indicadores de la bandeja, las alertas dibujadas dentro de la app y las ventanas sin contador compatible quedan fuera. Si el mismo evento llega por dos vías, puede aparecer dos veces.

## Extensión opcional para Chrome y Edge

1. En el equipo donde uses Isla, ejecuta una vez desde el proyecto `powershell -NoProfile -ExecutionPolicy Bypass -File .\web-bridge.ps1`. Compila el puente en el perfil del usuario y registra el identificador de esta extensión para ambos navegadores.
2. En Chrome abre `chrome://extensions` o en Edge `edge://extensions`. Activa el modo de desarrollador, selecciona «Cargar descomprimida» y elige la carpeta **web-isla** de este proyecto. Conserva la carpeta en esa ubicación.
3. En Isla abre **Notificaciones de aplicaciones → Recibir avisos de la extensión**. En la pestaña deseada haz clic en la extensión. «ON» confirma la conexión. «!» indica que debes comprobar que Isla esté abierta, la opción activada y el puente instalado.
4. Un segundo clic desactiva la pestaña. Al cerrar la pestaña, cambiar de origen o reiniciar el navegador, vuelve a activarla si lo deseas.

Solo se observan cambios en el contador al principio del título de pestañas activadas. El puente local recibe el dominio, el número y, si está disponible, el favicon del sitio recuperado del navegador. No se envía la ruta de la página ni el título. El favicon corresponde al aviso de la extensión. Un aviso nativo que Windows atribuya al navegador puede conservar su icono. El puente no identifica mensajes sin contador.

Para desvincular el puente registra la baja con `powershell -NoProfile -ExecutionPolicy Bypass -File .\web-bridge.ps1 -Remove`. Elimina la extensión desde el navegador. Los archivos del puente permanecen en `%LOCALAPPDATA%\DDIsland\Bridge`.

Ejecuta `node test-web.cjs` para probar el contador y el aislamiento entre sitios con datos ficticios.
Desde la versión 1.1, abre los detalles de la extensión y elige Opciones de extensiones → Probar conexión para enviar un contador ficticio. Si actualizas desde 1.0, vuelve a ejecutar web-bridge.ps1 y recarga la extensión. El puente admite el mensaje con objeto de Edge y conserva la compatibilidad con el formato anterior.

## No molestar y modo lectura

En la cabecera expandida, la luna activa o desactiva **No molestar**. También puedes elegir **Silenciar durante…** desde el menú de clic derecho durante 15, 30, 60 o 120 minutos. Se silencian los avisos propios de Isla, incluidos Bluetooth, alimentación, aplicaciones y el final del temporizador. Windows y las demás aplicaciones conservan sus propios ajustes de sonido y notificaciones.

El libro activa **Modo lectura** y reduce la isla a un reloj cálido sin ondas ni expansión al pasar el cursor. Haz clic para abrirla y vuelve a pulsar el libro para salir. El menú de clic derecho también permite cambiar ambos modos.

La lectura mantiene el silencio aunque venza el plazo de No molestar. Los dos modos se guardan de forma independiente. El temporizador sigue contando y los avisos omitidos no se reproducen al salir.

### Pantalla cálida

Al activar Lectura, Isla añade un tinte ámbar en las pantallas del escritorio. En el menú de clic derecho, **Pantalla cálida** permite elegir Sin filtro, Suave (25 %), Intermedia (45 %, inicial), Intensa (75 %) o ajustar el deslizador. La intensidad se guarda al cerrar el submenú. El porcentaje indica la fuerza relativa del efecto, no una temperatura calibrada en kelvin. Puede sumarse a la Luz nocturna de Windows y aparecer en capturas de escritorio.

Al salir de Lectura, ocultar Isla o cerrarla se retiran las capas sin modificar la calibración del monitor. Para la prueba visual breve, establece ISLA_TEST_TINT=1 antes de ejecutar Isla.exe --test.

## Panel e historiales

Abre el engranaje de la isla expandida, usa el menú de clic derecho o el icono de la bandeja. El panel reúne General, Apariencia, Enfoque, Avisos e Historial. Los cambios se aplican al momento.

En General, **Ocultar en pantalla completa** está activado inicialmente. La isla se oculta cuando la ventana activa ocupa el monitor de Isla y reaparece al salir. El filtro de lectura y el temporizador permanecen activos. El panel se puede abrir desde la bandeja.

El historial se mantiene en memoria hasta cerrar Isla. **Limpiar** vacía únicamente la lista seleccionada dentro de Isla.

- **Notificaciones** conserva las últimas 50 fuentes y horas de avisos, sin el texto de los mensajes. Incluye avisos recibidos mientras la isla se oculta automáticamente, excepto durante No molestar o Lectura.
- **Navegación** recibe una importación manual de hasta 50 direcciones HTTP o HTTPS de los últimos siete días. Para importar, activa la recepción de la extensión en Avisos. En los detalles de la extensión 1.2 abre Opciones de extensiones → Importar últimas páginas. El navegador pide permiso de historial y la extensión lo retira al terminar. Se omiten direcciones con credenciales, parámetros de consulta y fragmentos. La ruta puede incluir información personal. Cada importación sustituye la lista anterior. Al abrir una dirección desde Isla se usa el navegador predeterminado y la dirección simplificada, que en algunos sitios puede llevar a otra vista.

## Diseño de escritorio

En **Panel de Isla → Apariencia** elige la muesca anclada al borde superior o la cápsula flotante. Ambas muestran una miniportada si el reproductor comparte su imagen. En la vista ampliada, los iconos a ambos lados del transporte permiten elegir el reproductor y la salida de audio.

- **Fecha** muestra una semana. Las flechas avanzan o retroceden siete días. «Hoy» vuelve a la fecha actual. No consulta eventos de cuentas externas.
- **Bandeja** acepta archivos y carpetas del Explorador. También puedes soltarlos sobre la isla contraída. Conserva referencias en memoria hasta cerrar Isla. Pulsa un elemento para copiarlo, copiar su ruta o mostrarlo en el Explorador. Arrástralo a otra ubicación para copiarlo. La × quita la referencia sin borrar el original.
- **Enfoque** conserva el temporizador de 25 minutos.

Al cambiar el volumen principal, aparece brevemente un control vertical en el borde izquierdo. Puedes arrastrarlo o usar la rueda sobre la isla contraída. El indicador se puede desactivar en Apariencia y no se muestra en No molestar, Lectura o durante la ocultación automática. El indicador propio de Windows puede seguir apareciendo.

## Fijación y ocultación inteligente

En **Panel de Isla → General** o con clic derecho puedes activar dos opciones independientes. Ambas vienen desactivadas y conservan tu elección entre sesiones.

- **Fijar isla abierta** mantiene la vista expandida al retirar el cursor o cambiar de aplicación. También puedes usar la chincheta. El modo lectura pausa la fijación hasta que salgas de él.
- **Ocultación inteligente** oculta la isla cuando se superpone a la ventana activa. Para verla temporalmente, mantén el cursor un instante en el borde superior donde estaba la isla y baja hacia ella.

La chincheta tiene prioridad sobre la ocultación inteligente. Al desfijar la isla se recupera automáticamente la preferencia de ocultación anterior. En juegos o videos a pantalla completa tiene prioridad **Ocultar en pantalla completa**. Si la isla está oculta, puedes abrir el panel desde la bandeja del sistema.

## Temas visuales

En **Panel de Isla → Apariencia** elige Clásico, AMOLED (negro puro), Cristal (degradado translúcido con opacidad regulable del 72 al 98 %) o Personal (color de fondo con contraste protegido). Cristal no desenfoca las ventanas del escritorio. Los ajustes se conservan en el perfil del usuario.

El borde luminoso opcional sigue el color de acento y cambia durante los avisos. Lectura suspende el brillo. Desactiva **Color de la portada** si prefieres mantener tu acento aunque cambie la canción.

## Ubicación y miniislas

En **Panel → Apariencia → Ubicación**, elige Arriba, Izq., Der. o Libre. Los anclajes laterales se expanden horizontalmente. Arrastra el reloj para cambiar a Libre y guardar la posición en el área de trabajo del monitor elegido. Un clic abre o cierra la isla. La chincheta mantiene el panel abierto ante la ocultación inteligente.

Activa **Miniislas de actividad** para ver el tiempo restante o la cantidad de archivos junto a la isla compacta. Pulsa cada indicador para abrir Enfoque o Bandeja.

## Actualizar sin dejar iconos en la bandeja

Usa `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\update.ps1` desde el proyecto. El script compila primero, solicita el cierre normal de la copia de esta carpeta y espera hasta diez segundos. Si la copia sigue abierta, cancela la actualización. Si estaba en ejecución, la vuelve a iniciar. Para versiones anteriores sin señal de cierre, selecciona Salir en la bandeja antes de actualizar.

## Volumen y brillo

Sobre la isla compacta o la cabecera abierta, gira la rueda para cambiar el volumen. Mantén Mayús mientras giras para ajustar el brillo del monitor de la isla en pasos de 3 puntos. También puedes arrastrar la barra mientras muestra el sol. El brillo requiere un monitor compatible con DDC/CI. La opción **Volumen y brillo** de Apariencia controla la visibilidad del indicador.

## Avisos de batería y Bluetooth

Con los avisos activos, haz clic derecho en la isla y abre **Probar aviso**. Las cinco vistas previas no se guardan en el historial. Al funcionar con batería, Isla avisa cuando el nivel baja al 20 % o al 10 %. Los modos Lectura y No molestar silencian estos avisos. Si desactivas las animaciones en Windows, los indicadores se muestran estáticos.
