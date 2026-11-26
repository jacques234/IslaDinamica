# Backlog — Isla Dinámica

Estado actual: cápsula flotante + clima (Open-Meteo) + reproductor de medios (SMTC) + flash de notificaciones con filtro por app.

## Pendiente

### Notificaciones de Windows
- [x] Reflejar toasts del sistema en la isla (~4 s, estilo iPhone)
- [x] Filtro por aplicación (ajustes)
- [ ] Historial breve y descartar
- [ ] Acciones del toast (botones)

### HUD de sistema
- [x] Clima en la pastilla (Open-Meteo + ubicación PC/IP)
- [ ] Volumen del sistema (y, si cabe, por app)
- [ ] Brillo
- [ ] Batería / estado de carga

### Productividad
- [ ] Historial de portapapeles
- [ ] Notas rápidas
- [ ] Temporizador / Pomodoro

### App
- [x] Instalador Inno Setup (self-contained)
- [x] Detección de nuevas versiones vía GitHub Releases
- [x] CPU / RAM / disco al expandir + borde por carga alta
- [x] Icono en bandeja del sistema + desinstalador desde menú
- [ ] Arranque con Windows (ya opcional en el instalador; falta toggle en app)
- [ ] Ventana de ajustes general (posición, tamaño, módulos activos)
- [ ] Más módulos enchufables a la cápsula
- [ ] Publicar repo + primer release en GitHub

## Hecho
- [x] Overlay WPF siempre encima, sin foco ni barra de tareas
- [x] Animación expandir / colapsar (hover y pin con clic)
- [x] Sesión de medios: título, artista, anterior / pausa / siguiente
- [x] Clic transparente fuera de la pastilla
- [x] Una sola instancia
- [x] Notificaciones con permiso de Windows, poll fallback y preferencias locales
- [x] Clima en reposo vía Open-Meteo
