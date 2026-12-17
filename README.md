# Isla

Cápsula flotante para Windows con reloj, batería o fecha, controles multimedia y temporizador de 25 minutos.

Abre Isla.exe para iniciar. Haz clic para expandir o contraer la isla. El clic derecho permite ocultarla o salir. Para recuperarla, pulsa su icono en el área de notificación.

## Compilación

En Windows de 64 bits con .NET Framework 4.x y WPF, cierra Isla desde su menú y ejecuta en PowerShell desde la carpeta del proyecto:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

El script genera Isla.exe con la interfaz XAML integrada.
