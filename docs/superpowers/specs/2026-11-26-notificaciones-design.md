# Notificaciones en la isla — diseño

## Objetivo

Mostrar toasts de Windows en la cápsula, al estilo iPhone: aparecen unos segundos y la isla vuelve al estado normal. El usuario elige **por aplicación** qué avisos se muestran.

## Comportamiento

1. La primera vez, Windows pide permiso para leer notificaciones. Sin permiso, el módulo no hace nada (la música sigue igual).
2. Cuando llega un toast de una app **activada**, la pastilla se expande sola ~4 segundos con icono/nombre de la app, título y texto.
3. Después se recoge sola y vuelve a mostrar música o hora.
4. Si el usuario pasa el mouse o fija con clic durante el flash, gana la interacción manual (no se fuerza el colapso a mitad del hover).
5. Si hay música y llega un aviso, el aviso gana esos segundos; al terminar, vuelve la música.

## Filtro por app

- Lista de apps que han notificado al menos una vez.
- Interruptor por app (on/off).
- Apps nuevas: **activadas por defecto** (como el iPhone, que muestra todo hasta que filtrás).
- Preferencias en un archivo local JSON.

## Ajustes (mínimo)

- Clic derecho en la isla → “Ajustes de notificaciones…”.
- Ventana simple: permiso (estado + botón para pedir de nuevo / abrir Configuración de Windows) y lista de apps con interruptor.

## Fuera de este corte

- Historial largo de notificaciones
- Acciones de toast (botones de la notificación)
- Reemplazar por completo el Action Center de Windows
