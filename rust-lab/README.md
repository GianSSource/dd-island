# Isla Lab · Rust y Win32

Prototipo independiente para Windows x64. Muestra la hora y el uso de CPU y RAM mediante GDI. La primera lectura de CPU necesita dos muestras separadas por tres segundos. Los tres botones envían las teclas multimedia globales de anterior, reproducir o pausar y siguiente. Clic derecho para salir.

La posición está fija en el monitor principal. No incluye GPU, carátulas, selección de sesión, historial, notificaciones, perfiles ni monitor de IA. No sustituye a Isla.exe.

## Compilar y medir

Con Rust estable y un enlazador de Windows disponible, ejecuta desde esta carpeta en PowerShell.

~~~powershell
cargo test --locked
cargo build --release --locked
.\target\release\isla-lab.exe
~~~

Cierra el prototipo con clic derecho antes de comparar. Deja abierta una instancia de Isla y ejecuta `./compare.ps1`. El script inicia una cápsula de prueba, espera dos segundos, mide ambos procesos durante 30 segundos y espera al cierre automático del prototipo. Admite una ruta alternativa mediante `-Binary`.

La CPU se calcula sobre todos los procesadores lógicos. Una lectura de cero indica que el contador no registró tiempo en ese intervalo. La memoria residente incluye páginas compartidas. Las aplicaciones tienen cargas diferentes y esta prueba no aísla el efecto del lenguaje.
