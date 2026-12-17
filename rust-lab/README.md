# Isla Lab 0.3 · Reproductor experimental para Windows x64

La cápsula funciona independientemente de Isla.exe. Haz clic derecho para salir.

- Pulsa el reloj o los anillos para expandir y pulsa la cabecera para contraer. Arrastra esas mismas zonas para mover la isla entre monitores. Se guarda la posición en `%LOCALAPPDATA%\DDIslandLab\position.txt`. La prueba de consumo ignora la posición guardada y no escribe en ese archivo.
- Usa el último icono del reproductor para alternar entre Rendimiento y Reproductores. Puedes seleccionar una sesión o dejar que Windows la elija automáticamente. La lista se actualiza al abrirla y muestra dos sesiones por página. Si desaparece la sesión seleccionada, se recupera el modo automático. Mezclador y Salida de audio abren la configuración de Windows.
- La sesión actual se consulta cada 1,5 segundos. La isla muestra título, artista y portada JPEG o PNG cuando están disponibles. Los botones anterior, reproducir o pausar y siguiente usan la sesión elegida. Solo el modo automático admite las teclas multimedia globales como alternativa.
- Arrastra la onda para cambiar de posición en reproductores compatibles. El cursor indica el tiempo de la pista y las barras reflejan el nivel reciente de la salida de audio del sistema. Pulsa la duración para alternar con el tiempo restante.
- Pasa el puntero sobre el altavoz para desplegar el volumen. Pulsa el altavoz para silenciar, arrastra la barra o usa la rueda en la vista ampliada.
- CPU y RAM se actualizan cada tres segundos. El panel ampliado añade la GPU y muestra hasta 20 muestras de cada métrica. El historial empieza al expandir y se descarta al contraer. La GPU muestra la ocupación del motor con mayor uso, agrupando los procesos del mismo motor. Una raya indica que aún no hay datos o que Windows no ofrece el contador.

El prototipo usa Win32, GDI, WinRT, PDH y Core Audio. No instala servicios ni reemplaza la versión estable. Todavía faltan los perfiles, otros widgets y la ocultación inteligente.

## Compilación y pruebas

Desde esta carpeta, con Rust estable y un enlazador para Windows x64.

~~~powershell
cargo test --locked
cargo build --release --locked
.\target\release\isla-lab.exe --expanded
~~~

Para probar el renderizado sin metadatos y con una pista ficticia, establece ISLA_LAB_PREVIEW en la ruta de un PNG de prueba antes de ejecutar cargo test. Se sobrescribirá ese archivo. Si también defines ISLA_MENU_PREVIEW, se renderiza el selector de sesiones. ISLA_GPU_TEST habilita las comprobaciones locales de contadores y sesiones de Windows sin cambiar el audio.

## Comparación local

Cierra el prototipo con clic derecho, deja una instancia de Isla abierta y ejecuta en PowerShell.

~~~powershell
.\compare.ps1 -Expanded
~~~

Omite -Expanded para probar la cápsula compacta. El script inicia el prototipo, espera dos segundos y toma 30 muestras de ambos procesos. El prototipo se cierra automáticamente tras 35 segundos. Usa -Binary si el ejecutable está en otra carpeta.

La CPU se calcula sobre todos los procesadores lógicos. La memoria residente incluye páginas compartidas. El script no cambia la vista de la aplicación estable ni el estado de reproducción. Registra esas condiciones para comparar ejecuciones. Las aplicaciones tienen funciones distintas y la prueba no aísla el efecto del lenguaje.
