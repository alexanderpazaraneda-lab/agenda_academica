# API de EntreRamos

La [API publicada](https://alexanderpaz.alwaysdata.net/entreramos/health) sirve a EntreRamos para Windows y al navegador. En producción, las rutas llevan el prefijo `/entreramos`. `GET /health` es público y devuelve HTTP 200 con `{"estado":"disponible"}` cuando el esquema SQLite está actualizado.

El ingreso se hace con `POST /api/login` y JSON con `rut` y `password`. Conserva la cookie de sesión devuelta por el servidor para las siguientes solicitudes. Los POST requieren JSON, la cabecera `X-Agenda-Request: agenda` y un `Origin` que coincida con el esquema y el host, por ejemplo `https://alexanderpaz.alwaysdata.net`. En producción, la cookie `entreramos_session` requiere HTTPS y queda limitada a la subruta del sitio.

| Función | GET bajo `/api/` | POST bajo `/api/` |
|---|---|---|
| Identidad y sesión | `session` | `login`, `register`, `logout` |
| Catálogo y malla | `carreras`, `ofertas`, `planes`, `malla`, `plan`, `reviews` | `perfil`, `enroll`, `subject`, `review`, `resolve` |
| Agenda, clases y archivos | `agenda`, `shares`, `export.csv`, `backup`, `ics` | `change`, `slot`, `import` |
| Avisos | `avisos`, `aviso-hora` | `avisos/claim`, `avisos/read` |
| Administración | `admin`, `alumnos`, `alumno` | `admin`, `alumno` |

`login` y `register` reciben peticiones sin sesión. En el sitio publicado, el registro requiere invitación y activación administrativa. Las demás operaciones comprueban la sesión y los permisos correspondientes. La API devuelve 404 para una ruta desconocida, 405 si el método usado no corresponde y 401 si falta una sesión válida.

## Arranque local con datos de ensayo

Requiere Python 3.12. Ejecuta los siguientes comandos desde PowerShell, en esta carpeta de la API.

~~~powershell
py -3.12 -m venv .venv
./.venv/Scripts/python.exe -m pip install -r requirements.txt
$env:AGENDA_ENV = 'demo'
$env:AGENDA_DB = Join-Path $PWD 'privado/agenda-demo.sqlite3'
$env:PUBLIC_URL = 'http://127.0.0.1:8765'
$env:BIND = '127.0.0.1'
$env:PORT = '8765'
./.venv/Scripts/python.exe gestionar.py migrar
./.venv/Scripts/python.exe gestionar.py catalogo
./.venv/Scripts/python.exe gestionar.py demo
./.venv/Scripts/python.exe gestionar.py servir
~~~

Entra desde [el navegador local](http://127.0.0.1:8765/login) o configura esa dirección en **Servidor** en el cliente de desarrollo de Windows. El comando `demo` crea las cuentas de ensayo y escribe `USUARIOS_DEMO.txt` en la carpeta privada de datos.

Si ya recibiste una copia de ensayo, configura `AGENDA_DB` con un archivo de destino inexistente, ejecuta `gestionar.py restaurar RUTA/Agenda-demo.sqlite3` y luego `gestionar.py servir`. Usa el TXT privado que corresponde a esa copia.

### Renovar alumnos en una copia demo

Con `AGENDA_ENV=demo` y `AGENDA_DB` apuntando explícitamente a la copia demo, ejecuta lo siguiente después de cargar el catálogo. La vista previa enumera las cuentas sintéticas detectadas y sus dependencias.

~~~powershell
./.venv/Scripts/python.exe gestionar.py renovar-demo
./.venv/Scripts/python.exe gestionar.py renovar-demo --aplicar --respaldo ./privado/previo.sqlite3 --credenciales ./privado/alumnos-renovados.txt
./.venv/Scripts/python.exe gestionar.py auditar
~~~

El comando renueva seis alumnos y genera contraseñas nuevas. Conserva las cuentas de administrador, docente, tutor y coordinación. Sus credenciales siguen en el TXT privado original. Cada ejecución requiere rutas nuevas de respaldo y de TXT. El aviso próximo se calcula para dos minutos de reloj después del minuto de ejecución. Para repetir la demostración después, programa un nuevo aviso desde **Nueva actividad**.

### Completar horarios en una demo existente

Con `AGENDA_ENV=demo` y `AGENDA_DB` apuntando a la demo, ejecuta `python gestionar.py horarios-demo`. El comando agrega un bloque de ejemplo de lunes a viernes por cada ramo inscrito del semestre que aún no tenga clase. Conserva los horarios existentes y las credenciales. `renovar-demo` incluye esta carga cuando crea los seis alumnos.

- [Despliegue en Alwaysdata, respaldo y operación](GUIA_SERVIDOR.md)
- [Pruebas de aceptación](PRUEBAS.md)
