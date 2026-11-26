# Backlog — Isla Dinámica

Estado actual: cápsula flotante + reproductor de medios (SMTC) + flash de notificaciones con filtro por app.

## Pendiente

### Notificaciones de Windows
- [x] Reflejar toasts del sistema en la isla (~4 s, estilo iPhone)
- [x] Filtro por aplicación (ajustes)
- [ ] Historial breve y descartar
- [ ] Acciones del toast (botones)

### HUD de sistema
- [ ] Volumen del sistema (y, si cabe, por app)
- [ ] Brillo
- [ ] Batería / estado de carga

### Productividad
- [ ] Historial de portapapeles
- [ ] Notas rápidas
- [ ] Temporizador / Pomodoro

### App
- [ ] Arranque con Windows
- [ ] Ventana de ajustes general (posición, tamaño, módulos activos)
- [ ] Más módulos enchufables a la cápsula

## Hecho
- [x] Overlay WPF siempre encima, sin foco ni barra de tareas
- [x] Animación expandir / colapsar (hover y pin con clic)
- [x] Sesión de medios: título, artista, anterior / pausa / siguiente
- [x] Clic transparente fuera de la pastilla
- [x] Una sola instancia
- [x] Notificaciones con permiso de Windows, poll fallback y preferencias locales
