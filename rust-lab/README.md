# Isla Lab 0.2 · Reproductor experimental para Windows x64

La cápsula se abre separada de Isla.exe, centrada en el monitor principal y a 310 píxeles del borde superior para poder probar ambas versiones a la vez. Usa clic derecho para salir.

- Pulsa el reloj o los anillos para expandir. Pulsa la cabecera para contraer. Las dos vistas conservan anterior, reproducir o pausar y siguiente mediante las teclas multimedia globales de Windows.
- El panel lee la sesión multimedia actual de Windows cada 1,5 segundos. Muestra título, artista y portada JPEG o PNG cuando están disponibles. Si no hay portada compatible se utiliza una nota musical.
- Arrastra la onda para cambiar de posición si el reproductor admite la búsqueda. El cursor representa el tiempo de la pista y las barras reflejan los últimos niveles de la salida de audio del sistema. Pulsa la duración para alternar con el tiempo restante.
- Pasa el puntero sobre el altavoz para desplegar el volumen. Pulsa el altavoz para silenciar, arrastra la barra o usa la rueda en la vista ampliada. El último botón abre los ajustes de sonido de Windows.
- CPU y memoria se actualizan cada tres segundos. El primer porcentaje de CPU necesita dos muestras.

El prototipo usa Win32, GDI, WinRT y Core Audio. No instala servicios ni cambia la versión estable. Aún no incluye selección de sesión o dispositivo dentro de la cápsula, GPU, perfiles, widgets adicionales ni posicionamiento configurable.

## Compilación y pruebas

Desde esta carpeta, con Rust estable y un enlazador para Windows x64.

~~~powershell
cargo test --locked
cargo build --release --locked
.\target\release\isla-lab.exe --expanded
~~~

Para probar el renderizado sin metadatos y con una pista ficticia, establece ISLA_LAB_PREVIEW en la ruta de un PNG de prueba antes de ejecutar cargo test. Se sobrescribirá ese archivo.

## Comparación local

Cierra el prototipo con clic derecho, deja una instancia de Isla abierta y ejecuta en PowerShell.

~~~powershell
.\compare.ps1 -Expanded
~~~

Omite -Expanded para probar la cápsula compacta. El script inicia el prototipo, espera dos segundos y toma 30 muestras de ambos procesos. El prototipo se cierra automáticamente tras 35 segundos. Usa -Binary si el ejecutable está en otra carpeta.

La CPU se calcula sobre todos los procesadores lógicos. La memoria residente incluye páginas compartidas. El script no cambia la vista de la aplicación estable ni el estado de reproducción. Registra esas condiciones para comparar ejecuciones. Las aplicaciones tienen funciones distintas y la prueba no aísla el efecto del lenguaje.
