# Instalación y operación

Confirma sistema operativo, CPU, Python 3.12 o Docker con Compose, espacio, permisos, dominio, TLS, proxy y puerto libre. El servicio usa un único archivo SQLite con WAL en disco local persistente. Permite un archivo externo mediante AGENDA_DB. No se ha implementado un adaptador PostgreSQL/MariaDB. Usa una única instancia del servicio con esta configuración.

## Docker, instalación limpia
Copia .env.example a .env e indica el origen HTTPS y el puerto local del proxy. Desde la carpeta extraída:
~~~
docker compose build
docker compose run --rm agenda python gestionar.py migrar
docker compose run --rm agenda python gestionar.py catalogo
docker compose run --rm agenda python gestionar.py administrador
docker compose up -d
docker compose ps
~~~
El volumen agenda_datos permanece en las actualizaciones. Evita eliminarlo. No inicialices cuentas de demostración en producción. El administrador local gestiona invitaciones, cuentas y perfiles. La migración al esquema 7 conserva las cuentas y añade el vencimiento del bloqueo temporal. El comando `administrador` crea una cuenta con privilegios explícitos que inicia sesión con su RUT. El operador autorizado puede crear estudiantes con `python gestionar.py matricular`. Debe verificar la matrícula fuera del sistema e ingresar su referencia. El DV por sí solo no verifica matrícula.

## Sin Docker
Usa los comandos del README con un entorno virtual. Para producción establece AGENDA_ENV=production, PUBLIC_URL con el origen HTTPS definitivo, AGENDA_DB con ruta absoluta en disco persistente, BIND=127.0.0.1 y PORT con el puerto interno. Ejecuta migrar y catalogo, crea un administrador y configura el supervisor del sistema para lanzar el Python del entorno con gestionar.py servir, desde la carpeta del código, bajo una cuenta de servicio con permisos sobre los datos. Waitress sirve las peticiones. El puerto y el origen se ajustan al arrancar.

## Proxy
Ejemplo Caddyfile (reemplaza dominio y puerto):
~~~
agenda.example.org {
    reverse_proxy 127.0.0.1:8765
}
~~~
El proxy conserva Host. La aplicación valida el host y los POST con cabecera de aplicación y Origin contra PUBLIC_URL. Usa HTTPS hasta el proxy y mantiene el servicio interno en loopback. No requiere confiar en X-Forwarded-For. El límite de intentos agrupa por la IP que ve el servidor; tras un proxy puede agrupar alumnos. Verifica esa política antes de exponer el servicio. El flujo SMTP de recuperación no está implementado.

## Alwaysdata en una subruta

Extrae el ZIP del servidor en una carpeta propia como `~/entreramos/app`. Crea un entorno con `PYTHON_VERSION=3.12 python -m venv ~/entreramos/.venv` e instala `requirements.txt` con el Python de ese entorno. Guarda la base SQLite en `~/entreramos/data`, fuera de la carpeta que se reemplaza al actualizar.

En Alwaysdata agrega un sitio **Python WSGI** con Python 3.12. Si compartes dominio con otro sitio, asigna una dirección específica como `cuenta.alwaysdata.net/entreramos`. Usa `entreramos/app/wsgi.py` como aplicación, `entreramos/app` como directorio de trabajo y `entreramos/.venv` como virtualenv. Activa la redirección a HTTPS en ese sitio.

Define `AGENDA_ENV=production`, `AGENDA_DB=/home/cuenta/entreramos/data/entreramos.sqlite3` y `PUBLIC_URL=https://cuenta.alwaysdata.net/entreramos` para el sitio. Usa el mismo entorno al ejecutar `gestionar.py migrar`, `gestionar.py catalogo` y `gestionar.py administrador` por SSH. Comprueba `/entreramos/health` y el inicio de sesión desde ambas aplicaciones.

En el ZIP de Windows, coloca `servidor-inicial.txt` junto a `Academia.exe` con el valor de `PUBLIC_URL`. El ejecutable guarda los ajustes de esta entrega por separado de la instalación local.

## Respaldo y actualización
1. Conserva versión de código y respaldo con `python gestionar.py respaldo archivo-nuevo.sqlite3`. En Docker indica una ruta bajo /datos y extrae el archivo con docker compose cp.
2. Ensaya la actualización en un directorio o volumen separado. Detén el servicio durante la migración, inicia la nueva versión y ejecuta migrar una vez y luego catalogo. Comprueba /health, acceso y una actividad antes de habilitar tráfico.
3. La restauración exige un destino inexistente. Configura AGENDA_DB con una ruta nueva, ejecuta `python gestionar.py restaurar respaldo.sqlite3`, luego `python gestionar.py auditar`. Cambia el servicio al archivo restaurado tras verificar su contenido.
4. Al revertir una migración incompatible, vuelve al código previo y a la base respaldada correspondiente. Las escrituras posteriores al respaldo no estarán en esa copia. Conserva la base actual y pide confirmación al operador antes del cambio.

Para migrar V3, respalda su base y usa restaurar en el destino nuevo. Los usuarios previos conservan su acceso por correo y el hash PBKDF2 anterior. Las cuentas nuevas usan Argon2id. La asignación de matrículas y equivalencias históricas requiere revisión. No importes cuentas ni permisos desde JSON del navegador.
## Invitaciones, horario y avisos

En producción, el registro requiere una invitación por RUT y la activación posterior de Administración. Antes de invitar, comprueba la matrícula por el procedimiento de la institución. Las cuentas sintéticas de demo carecen de acceso en producción.

Cinco intentos de contraseña incorrecta seguidos bloquean una cuenta durante 15 minutos y cierran sus sesiones. El administrador puede reactivar el acceso antes del vencimiento desde **Alumnos** o **Personas**. Las cuentas administrativas quedan exentas del bloqueo por cuenta. Sigue vigente el límite de intentos por IP.

Usa orígenes HTTPS y el mismo valor en `PUBLIC_URL` y en el cliente Windows. Persiste SQLite en disco local y conserva el respaldo previo a la migración. Las fechas académicas se interpretan en America/Santiago y los avisos se almacenan como instantes UTC. Mantén sincronizado el reloj del servidor.

El canal web consulta la bandeja mientras la aplicación está abierta y recupera los avisos vencidos al iniciar sesión. El cliente Windows puede seguir en el área de notificaciones con la sesión activa. El sonido depende de la activación por el usuario y la configuración del equipo. Este canal funciona con Waitress y SQLite. El despliegue, HTTPS, Docker y la operación en el servidor del compañero se verifican allí.
