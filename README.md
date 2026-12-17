# Isla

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
