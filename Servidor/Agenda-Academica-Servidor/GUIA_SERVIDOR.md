# Despliegue y operación de EntreRamos

## Sitio publicado

EntreRamos está desplegado en Alwaysdata como un sitio Python 3.12 WSGI en la subruta `/entreramos`. La API, sus archivos web y su entorno virtual se alojan en carpetas propias. Windows y navegador escriben en el mismo archivo SQLite del servidor. El archivo permanece en un directorio de datos separado del código de cada entrega.

- [Aplicación web](https://alexanderpaz.alwaysdata.net/entreramos/)
- [Comprobación pública del estado](https://alexanderpaz.alwaysdata.net/entreramos/health)
- [Cliente de Windows publicado en GitHub](https://github.com/richardfloresb13-commits/agenda_academica/releases/tag/windows-2026.12.03)

GitHub aloja el código y el ejecutable. Para actualizar la aplicación web o la API, despliega la nueva versión en el sitio de EntreRamos en Alwaysdata. El cliente de Windows se actualiza descargando una nueva compilación.

## Nueva instalación en Alwaysdata

Usa una carpeta y un sitio propios, con la dirección `cuenta.alwaysdata.net/entreramos` para servir la aplicación en una subruta. El ZIP `Agenda-Academica-Servidor.zip` contiene el código. El siguiente ejemplo parte con ese ZIP en el directorio actual de la sesión SSH.

~~~bash
BASE="$HOME/entreramos"
umask 077
mkdir -p "$BASE/app" "$BASE/data"
unzip -n Agenda-Academica-Servidor.zip -d "$BASE/app"
PYTHON_VERSION=3.12 python -m venv "$BASE/.venv"
"$BASE/.venv/bin/python" -m pip install -r "$BASE/app/requirements.txt"
export AGENDA_ENV=production
export AGENDA_DB="$BASE/data/entreramos.sqlite3"
export PUBLIC_URL=https://cuenta.alwaysdata.net/entreramos
cd "$BASE/app"
../.venv/bin/python gestionar.py migrar
../.venv/bin/python gestionar.py catalogo
../.venv/bin/python gestionar.py administrador
~~~

El comando `administrador` solicita el RUT, el nombre y la contraseña en el servidor. Se ejecuta una vez para preparar el primer acceso administrativo.

| Configuración del sitio en Alwaysdata | Valor del ejemplo |
|---|---|
| Dirección | `cuenta.alwaysdata.net/entreramos` |
| Tipo y versión | Python WSGI, Python 3.12 |
| Aplicación | `entreramos/app/wsgi.py` |
| Directorio de trabajo | `entreramos/app` |
| Virtualenv | `entreramos/.venv` |
| HTTPS | Redirigir HTTP a HTTPS en el sitio de EntreRamos |

Configura también `AGENDA_ENV=production`, `PUBLIC_URL` con la dirección completa en HTTPS y `AGENDA_DB` con la ruta absoluta al archivo SQLite en el panel de Alwaysdata. Comprueba la respuesta de `/entreramos/health`, abre el acceso y entra con la misma cuenta en el navegador y en Windows.

El ejecutable oficial de GitHub ya trae la URL del sitio publicado. En una instalación propia puedes configurar otra dirección desde **Servidor** o distribuir un `servidor-inicial.txt` con la URL junto a una compilación de desarrollo. El cliente publicado conserva sus ajustes por separado del cliente local.

## Instalación alternativa con Docker o Waitress

Para Docker Compose, copia `.env.example` a `.env` e indica el origen HTTPS servido en la raíz y el puerto local del proxy. Ejecuta estos comandos en la carpeta extraída.

~~~bash
docker compose build
docker compose run --rm agenda python gestionar.py migrar
docker compose run --rm agenda python gestionar.py catalogo
docker compose run --rm agenda python gestionar.py administrador
docker compose up -d
docker compose ps
~~~
Mantén el volumen `agenda_datos` al actualizar. Para servir con Waitress sin Docker, usa un entorno virtual, las variables de producción de la sección anterior, `BIND=127.0.0.1` y el `PORT` interno. Configura el supervisor para ejecutar `python gestionar.py servir` con el usuario que tiene acceso a los datos. Ejemplo de proxy Caddy para una instalación servida en la raíz del dominio.

~~~caddy
agenda.example.org {
    reverse_proxy 127.0.0.1:8765
}
~~~
El proxy conserva la cabecera `Host`. La API valida el host y el origen de los POST usando `PUBLIC_URL`. Usa HTTPS en la entrada pública y loopback para Waitress. El límite de intentos agrupa por la IP que ve la API, por lo que varios alumnos podrían compartir un límite detrás de un proxy.

## Respaldo y actualización
1. Conserva la versión de código y genera un archivo de respaldo nuevo con `python gestionar.py respaldo archivo-nuevo.sqlite3`. En Docker, guarda el respaldo bajo `/datos` y extráelo con `docker compose cp`.
2. Ensaya la actualización con una copia de la base. Durante la actualización, detén el sitio de EntreRamos si corresponde migrar el esquema, aplica `migrar` y `catalogo` con el código nuevo y vuelve a iniciar el sitio. Comprueba `/health`, el ingreso y la lectura de una actividad.
3. Para restaurar, configura `AGENDA_DB` con un destino inexistente, ejecuta `python gestionar.py restaurar respaldo.sqlite3` y luego `python gestionar.py auditar`. Cambia el sitio al archivo restaurado tras verificar su contenido.
4. Para revertir una migración incompatible, usa el código previo con su respaldo correspondiente. Conserva la base más reciente para poder recuperar las escrituras hechas después del respaldo.

Para migrar desde V3, usa `restaurar` con el respaldo y un destino nuevo. Las cuentas antiguas sin RUT conservan su ingreso por correo y su hash PBKDF2. Las cuentas nuevas usan Argon2id. El respaldo JSON de actividades sirve para la propia agenda y excluye cuentas y permisos.

## Invitaciones, horario y avisos

En producción, Administración genera una invitación por RUT válida durante 24 horas en **Personas**. El estudiante registra su cuenta y Administración activa el acceso. Para dar de alta estudiantes por consola, `gestionar.py matricular` pide el plan y una referencia de autorización institucional. El RUT y su dígito verificador sirven para identificar la cuenta. La matrícula se verifica mediante el procedimiento de la institución.

Cinco intentos de contraseña incorrecta seguidos bloquean una cuenta durante 15 minutos y cierran sus sesiones. El administrador puede reactivar el acceso antes del vencimiento desde **Alumnos** o **Personas**. Las cuentas administrativas quedan exentas del bloqueo por cuenta. Sigue vigente el límite de intentos por IP.

Usa HTTPS y el mismo valor en `PUBLIC_URL` y en el cliente Windows. SQLite usa WAL y requiere almacenamiento persistente. Las fechas académicas se interpretan en `America/Santiago` y los instantes de los avisos se almacenan en UTC. Mantén sincronizado el reloj del servidor.

El navegador consulta la bandeja mientras la página está abierta y recupera los avisos vencidos al iniciar sesión. Windows puede seguir en el área de notificaciones con una sesión activa. El sonido depende de la preferencia en **Avisos** y de la configuración del equipo. La entrega actual se verificó con Python WSGI en Alwaysdata. [Resultados de las pruebas](PRUEBAS.md)
