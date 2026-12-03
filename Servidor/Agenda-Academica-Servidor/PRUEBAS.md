# Ensayo de entrega en Windows

Se extrajo el ZIP en un directorio temporal externo al proyecto. Se ejecutaron Python 3.12.16, Flask 3.1.3, Waitress 3.0.2 y Chrome en modo headless utilizando las dependencias instaladas en el equipo. El navegador se conectó al servicio HTTP real en loopback.

| Comprobación | Resultado observado |
|---|---|
| Compilación | `python -m compileall -q .` y comprobación de sintaxis de app.js correctas. |
| Instalación nueva | `python gestionar.py migrar`, luego `catalogo`, `demo` y `auditar`. Integridad correcta y cero errores de relación. |
| Actualización con datos | Se creó una base temporal con el esquema V3 y un usuario anterior. La migración conservó el usuario y creó su perfil. |
| Restauración privada | `python gestionar.py restaurar <respaldo>` en un destino vacío y auditoría correcta. Las seis credenciales del TXT entregado iniciaron sesión en Chrome. |
| Privacidad y persistencia | Una estudiante creó una actividad desde el navegador. Sobrevivió a la terminación y al arranque de Waitress. El segundo alumno del mismo plan abrió Actividades en una ventana de 390 píxeles y no vio esa actividad. |
| Navegación y catálogo | Recarga directa de /actividades. El directorio mostró 68 fichas y el selector de carrera incluyó al menos los 63 nombres distintos. Cero errores JavaScript no manejados, respuestas 404 o respuestas 5xx observados durante el recorrido. |
| Pruebas de integración | Siete pruebas de unittest. Cubren validación de RUT, permisos, bloqueo, selección de ficha sin ramos, rechazo de un ramo existente de otra malla, recarga de catálogo, historial y papelera, importación inválida sin escrituras parciales y edición concurrente. Dos ediciones simultáneas obtuvieron 200 y 409. Repetir la ganadora conservó una sola revisión nueva. |

Para repetir las siete pruebas, ejecutar `python -m unittest -v test_servidor` desde la carpeta extraída. Para repetir el ensayo de navegador, restaurar el respaldo privado en desarrollo, abrir dos perfiles independientes de Chrome, ingresar con las dos primeras cuentas, crear una actividad, reiniciar Waitress y recargar /actividades en ambos perfiles.

El recorrido automatizado empleó una ventana móvil simulada y dependencias previamente instaladas. Quedan pendientes el dispositivo móvil físico, DevTools interactivo, la instalación de dependencias en el servidor de destino, el consumo de recursos bajo carga y el proxy HTTPS real. Docker no estaba instalado en el equipo de ensayo. La ruta ejecutada fue Waitress en Windows. SMTP no está implementado. La información curricular pendiente se detalla en COBERTURA.md.

La versión con panel de administración añade una octava prueba de integración. Comprueba invitación de un solo uso, registro pendiente, activación, revocación, cambio de perfil, bloqueo y bitácora.
