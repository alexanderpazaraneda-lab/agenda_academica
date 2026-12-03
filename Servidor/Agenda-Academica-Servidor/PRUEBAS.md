# Pruebas de EntreRamos

## Entrega publicada el 3 de diciembre de 2026

| Comprobación | Resultado observado |
|---|---|
| Publicación | La página de inicio, el formulario de acceso, los recursos estáticos y `/entreramos/health` respondieron por HTTPS. La subruta redirigió HTTP a HTTPS. |
| Cuenta y permisos | Se inició sesión con una cuenta administrativa y otra de estudiante. La cuenta de estudiante recibió 403 al solicitar la lista administrativa. Una ruta inexistente devolvió 404. |
| Datos compartidos | El cliente Windows leyó una actividad que había sido creada desde la web. Una sesión web independiente leyó después la edición guardada desde Windows. |
| Agenda de presentación | Durante la prueba se cargaron 23 ramos, se agregaron tres clases semanales y se guardó una actividad con aviso. |
| Descarga | Se descargaron el ZIP público y `Academia.exe` de la rama principal de GitHub. Ambos incluían el mismo ejecutable probado, que arrancó con la URL de Alwaysdata sin archivos de configuración anexos. |
| API local | Pasaron las 22 pruebas de `test_servidor` con base temporal. |

Para repetir la comprobación, consulta [el estado de la API publicada](https://alexanderpaz.alwaysdata.net/entreramos/health) y [descarga el ZIP de Windows](https://github.com/richardfloresb13-commits/agenda_academica/releases/tag/windows-2026.12.03). Guarda una actividad desde un cliente, cierra su sesión y entra desde el otro con la misma cuenta. Comprueba el título, el ramo y la fecha guardada.

Para ejecutar las pruebas automatizadas, activa el entorno virtual en esta carpeta y ejecuta `python -m unittest -v test_servidor`. La suite crea sus propios datos de ensayo.

## Recorridos de ensayo local

| Recorrido | Resultado |
|---|---|
| Acceso y alcance | Pruebas API para cuentas de estudiante, tutor y administrador. Acceso cruzado a agendas, exportaciones y avisos restringido. |
| Dos navegadores | Chrome y Edge independientes. Dos alumnas homónimas aparecen con identificadores parciales y distintas carreras. Se abrió la ficha correcta, se bloqueó la sesión activa, se rechazó un acceso nuevo y se recuperó el historial al desbloquear. Se conservaron los filtros al volver. |
| Avisos | Se programó desde el formulario, se recargó la página y se avanzó un reloj inyectado solo en el servicio de ensayo. Una sola de dos pestañas mostró el aviso. La otra leyó el estado común. Un aviso vencido con la sesión cerrada se recuperó al regresar. Pruebas API verificaron la reprogramación, la cancelación y los títulos académicos. |
| Renovación demo | Datos aislados. Antes había 4 alumnos, 15 actividades y 4 ramos. La primera y segunda renovación produjeron 6 alumnos, 5 actividades, 5 avisos y 41 ramos. Dos alumnos por carrera. Integridad y relaciones correctas. Prueba de rollback ante un fallo inyectado y rechazo de producción antes de escribir. |
| Interfaz | Chrome a 360 px y Edge a 360 y a 1.360 px. Ingreso con Enter, búsqueda con Enter y apertura de un semestre con teclado. La ficha móvil ocupa el ancho del contenido. |

## Mallas de los alumnos demo

- Universidad de Chile, Derecho, plan de formación publicado, semestres 1 y 5.
- Universidad de Chile, Psicología, plan de formación publicado, semestres 2 y 4.
- Universidad de Chile, Enfermería, Decreto 2026, semestres 3 y 6.

La [cobertura](COBERTURA.md) enlaza las publicaciones institucionales y describe la carga parcial de Enfermería. Se usaron los planes institucionales publicados para cada carrera. El alcance de sede o modalidad depende de lo indicado por esa publicación.

Capturas del ensayo. [Malla móvil](https://github.com/richardfloresb13-commits/agenda_academica/blob/main/docs/malla-360.png) · [Ficha móvil](https://github.com/richardfloresb13-commits/agenda_academica/blob/main/docs/ficha-360.png) · [Alumnos en escritorio](https://github.com/richardfloresb13-commits/agenda_academica/blob/main/docs/alumnos-escritorio.png) · [Aviso](https://github.com/richardfloresb13-commits/agenda_academica/blob/main/docs/aviso-360.png)

## Arranque y cliente nativo

Se extrajo el ZIP en una carpeta vacía. Se creó un entorno virtual con Python 3.12.16 y se instalaron las dependencias de `requirements.txt`. Desde la API extraída se ejecutaron `migrar`, `catalogo`, `demo`, `auditar` y `servir`. La comprobación HTTP verificó salud, ingreso, malla de alumno y lista administrativa.

Se compiló Academia.exe con el compilador de .NET Framework y se probó el ejecutable de la distribución. Windows confirmó el evento de notificación con la ventana oculta usando el reloj controlado del ensayo. Se comprobó el control de activación de sonido. La audibilidad depende del equipo y el canal de Windows.

La restauración se verificó en una copia local. Para el sitio publicado se verificó la configuración Python WSGI de Alwaysdata. La guía describe Docker como opción de instalación independiente.

## Transiciones de acceso

En Windows se probó varias veces el cambio entre inicio, registro y vuelta al inicio con ventanas de 1.100 × 780 y 640 × 500. El RUT se conserva entre formularios, las contraseñas se limpian y Enter ejecuta la acción de la pantalla actual. Se comprobaron el mensaje de campo requerido, la confirmación de contraseña y el alta de un alumno en una base aislada.

En Chrome se probaron 360, 760 y 1.366 píxeles de ancho, teclado, historial atrás y adelante, un error HTTP sin JSON y el registro de un alumno nuevo. Los formularios permanecieron utilizables después del error.

## Redibujo y respuesta de Windows

Con un servidor de ensayo que agregó 1,05 segundos a cada lectura, se comprobó que el clic de inicio devolvió el control en 22 ms y dos cambios seguidos de pantalla en 2 ms. La última sección elegida permaneció visible aunque llegara después la respuesta de otra sección. El indicador de carga conservó su posición en el encabezado. Se probó la tarjeta de aviso dentro de Academia y su cierre, con una sola ventana nativa. También se verificó en Chrome que un sondeo de avisos sin cambios mantenga los elementos del panel.

[Acceso y contorno](https://github.com/richardfloresb13-commits/agenda_academica/blob/main/docs/inicio-windows.png) · [Pantalla Hoy](https://github.com/richardfloresb13-commits/agenda_academica/blob/main/docs/hoy-escritorio.png)

## Regresión al abrir el calendario

Se reprodujo el recorrido Actividades → Nueva actividad → Calendario con el formulario desplazado. La versión anterior exponía los controles del calendario mientras todavía se estaban distribuyendo. La compilación corregida completó la distribución antes del repintado y restauró el desplazamiento al inicio del calendario. También se comprobaron el registro, el foco del RUT al volver al inicio y los cambios rápidos entre Calendario, Mi malla, Horario y Avisos.

## Transición entre secciones

Al quedar lista la nueva sección, una línea azul bajo el título se dibuja en 240 ms. Se observaron estados intermedios y se verificó que el título y la cuadrícula conservaran su posición. Cambiar de mes deja el acento fijo. La animación respeta el ajuste correspondiente de Windows.

## Horarios de ejemplo

La carga de horarios agregó 41 clases a los seis alumnos de ensayo, con un bloque por ramo del semestre y sin cruces. Una segunda ejecución agregó cero. Se comprobó que el tutor recibe el horario de la agenda compartida, que el docente conserva su clase previa y que el cliente Windows muestra las seis clases de Enfermería de la cuenta ensayada. La prueba de servidor comprobó que volver a cargar horarios conserva una clase editada.

## Tema claro de Windows

Se verificaron el acceso, el registro, Hoy, Calendario y Horario con el tema claro. Los paneles se dibujan con degradados translúcidos, los campos de acceso destacan el foco y el horario alterna el fondo de sus filas. En una ventana de 640 × 500 se comprobó que el inicio de sesión conserva los dos botones a la vista. El cambio al tema oscuro y de regreso mantuvo la sesión y el horario de seis clases, y guardó la preferencia.

## Clases en el calendario

Se agregó una clase de sábado desde Horario en una copia de ensayo. La clase apareció todos los sábados y su nombre y hora quedaron visibles al seleccionar la fecha. Entre esos sábados, la banderita apareció en el día al que se asignó una actividad. Se verificaron ambos casos en Chrome y en Windows. En Chrome se verificaron también el uso por teclado y el ancho de 360 px.

## Bloqueo de acceso y RUT

Se comprobaron el reinicio del contador tras un acceso válido, el bloqueo de 15 minutos tras cinco fallos, el vencimiento, la revocación de sesiones y la reactivación anticipada por Administración. La cuenta administradora inició sesión por RUT y pudo reactivar a un estudiante. El bloqueo automático también se comprobó con una cuenta docente.

En la copia local se verificó el inicio con RUT y contraseña de las diez cuentas, incluidos los RUT con puntos. La actualización de identificadores conservó los permisos, las contraseñas y las agendas existentes.

## Repintado y navegación de la interfaz

En Windows a 120 DPI (125 %) se alternaron los temas y se repintó solo una parte de cada botón del inicio, incluido el botón deshabilitado. Se comprobó el contraste de los bordes y que ambos botones de inicio y las dos opciones de la cabecera caben en una ventana de 640 × 500. Se recorrieron el registro, el acceso y las pantallas principales de los cinco perfiles. En Chrome se comprobaron el nuevo inicio al cambiar de cuenta y el calendario a 360 px.

## Fecha y hora del aviso

En Windows y Chrome se creó una actividad con un aviso en una fecha y hora distinta de la entrega. Al editarla, el formulario mantuvo la hora guardada. La prueba de servidor también comprobó que mover la entrega y reabrir la actividad conserva la hora del aviso, y que se rechazan una fecha pasada y un aviso posterior a la entrega. Pasaron las 22 pruebas de la API.

## Verificación del paquete de EntreRamos

Se extrajo el paquete de entrega y se arrancó la API con el catálogo inicial y con una copia de la base de la presentación. En la copia se verificaron los cinco perfiles, el acceso a agendas asignadas, la creación de una clase y una actividad con aviso, y las exportaciones CSV, ICS y JSON. Se restauró un respaldo en una base nueva y se comprobó que conservaba la clase, la actividad y la hora del aviso. Pasaron las 22 pruebas desde el servidor extraído y el ejecutable de Windows inició sesión con el nombre EntreRamos.

## Bordes de los botones en tema claro

Se reprodujeron las líneas negras y los rectángulos alrededor de los cuatro botones en el ejecutable anterior. La compilación corregida se abrió en Windows y los cuatro botones se vieron con sus esquinas limpias. Una prueba de las regiones de ventana de Win32 confirmó que el recorte y el relleno opaco se conservan en Servidor, inicio de sesión y registro, tras alternar el tema tres veces y cambiar el tamaño de la ventana a 96 y 120 DPI.
