# Agenda Académica

Aplicación web independiente derivada de Agenda Académica V3. El servidor usa Python 3.12, Flask, Waitress y SQLite. Esta arquitectura conserva el esquema y las relaciones del prototipo del 18/11/2026. El navegador y la API usan el mismo origen. El directorio local de admisión funciona sin consultar INACAP en cada visita.

## Inicio rápido en Windows
Extrae todos los archivos. En PowerShell abre la carpeta que contiene este README. Instala Python 3.12 si hace falta.

~~~powershell
py -3.12 -m venv .venv
.\.venv\Scripts\python -m pip install -r requirements.txt
.\.venv\Scripts\python gestionar.py migrar
.\.venv\Scripts\python gestionar.py catalogo
.\.venv\Scripts\python gestionar.py demo
.\.venv\Scripts\python gestionar.py servir
~~~

Abre http://127.0.0.1:8765. El TXT de esa instalación queda en privado/USUARIOS_DEMO.txt. Entra con Antonia y Bruno para comparar entregas individuales. En **Mi plan → Ver todas las carreras** abre el directorio de INACAP. El buscador por sede usa la oferta SIES 2026. En **Horario** se registran las clases recurrentes y en **Calendario** se consultan las entregas del mes.

## Usar las credenciales privadas entregadas
En una carpeta recién extraída, crea el entorno e instala los requisitos. Antes de migrar o crear una base, ejecuta el comando siguiente con la ruta del respaldo privado. Usa el TXT que acompaña a ese respaldo. Las credenciales generadas por otra instalación son diferentes.

~~~powershell
.\.venv\Scripts\python gestionar.py restaurar C:\ruta\privada\agenda-demo.sqlite3
.\.venv\Scripts\python gestionar.py servir
~~~

## Verificación
Ejecuta `python -m unittest -v test_servidor` dentro del entorno. Las pruebas crean una base temporal. Consulta GUIA_SERVIDOR.md, COBERTURA.md y PRUEBAS.md para el alcance y los pasos de operación. El estado de matrícula de las cuentas demo es simulado.

## Administración y registro
Abre la agenda con la cuenta **Administrador Demo** del TXT privado y entra en **Personas**. Puedes generar una invitación vinculada a un RUT por 24 horas. Pulsa **Invitar estudiante**. Desde la pantalla de acceso el estudiante elige **Crear cuenta de estudiante**. Su solicitud queda pendiente hasta que Administración pulsa **Activar**. En Personas puedes buscar usuarios, cambiar su perfil y activar o desactivar el acceso. Al desactivar una cuenta se cierran sus sesiones. Para producción, crea un administrador explícitamente con `python gestionar.py administrador`; una cuenta normal de catálogo solo revisa mallas.

## Acceso por perfil
Abre /login e ingresa con tu RUT y contraseña. La agenda abre la pantalla correspondiente a tu cuenta. Administrador gestiona cuentas y seguridad. Coordinación académica revisa solicitudes del catálogo curricular. Docente gestiona su propia agenda. Las cuentas de estudiante y consulta mantienen sus permisos académicos. El servidor determina el perfil tras validar las credenciales.




## Crear una cuenta de estudiante
Abre /registro, completa tu RUT, nombre, correo y contraseña. El registro libre abre Mi plan para elegir institución y carrera. El código es opcional. Si hay una invitación vigente para el RUT, el registro queda pendiente hasta que Administración active la cuenta, incluso si dejas el código vacío. El RUT se comprueba por formato y módulo 11. La inscripción libre no certifica identidad ni matrícula institucional.
En Mi plan elige institución, carrera, malla y semestre. Los ramos disponibles aparecen marcados y puedes ajustar la selección antes de guardarla. En los planes con malla pendiente puedes guardar la carrera. El catálogo adicional incluye una selección de carreras SIES 2026 de Universidad de Chile, UC, Universidad de Concepción, Duoc UC y AIEP.
Para iniciar un servidor limpio con el archivo distribuido, configura AGENDA_DB con un destino nuevo y ejecuta `python gestionar.py restaurar RUTA/Web-Academia-Catalogo.sqlite3`. Después crea el primer administrador local.
