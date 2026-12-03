# Inicio rápido de la API de EntreRamos

Requiere Python 3.12. Desde PowerShell en la carpeta de la API:

~~~powershell
py -3.12 -m venv .venv
./.venv/Scripts/python.exe -m pip install -r requirements.txt
$env:AGENDA_ENV = 'demo'
$env:AGENDA_DB = Join-Path $PWD 'privado/agenda-demo.sqlite3'
./.venv/Scripts/python.exe gestionar.py migrar
./.venv/Scripts/python.exe gestionar.py catalogo
./.venv/Scripts/python.exe gestionar.py demo
./.venv/Scripts/python.exe gestionar.py servir
~~~

Abre http://127.0.0.1:8765/login. El comando `demo` crea las cuentas base y escribe su TXT en la carpeta privada de datos. Para usar el par de archivos de demostración entregado, ejecuta solo `gestionar.py restaurar RUTA/Agenda-demo.sqlite3` antes de servir, con `AGENDA_DB` apuntando a un archivo inexistente. Usa las credenciales del TXT correspondiente.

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

- [Operación en el servidor del compañero](GUIA_SERVIDOR.md)
- [Pruebas de aceptación](PRUEBAS.md)
