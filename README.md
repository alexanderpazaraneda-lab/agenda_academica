# Agenda Académica

Aplicación de escritorio para Windows que permite organizar clases, entregas y ramos. El cliente usa controles nativos WinForms y se conecta a la API de la institución. El catálogo distribuido contiene 1.454 ofertas de educación superior en Chile.

![Inicio de sesión del cliente Windows](docs/inicio-windows.png)

## Abrir la aplicación

1. Descarga y extrae el repositorio en un equipo Windows con .NET Framework 4.8.
2. Abre [Academia.exe](Academia.exe). En **Servidor**, escribe el origen HTTPS donde está instalada la API y pulsa **Probar y guardar**. Para pruebas en el mismo equipo puedes usar `http://127.0.0.1:8765`.
3. Elige **Crear cuenta de estudiante** o ingresa con tu RUT y contraseña. La aplicación abre la vista correspondiente a tu cuenta. Si el RUT tiene una invitación vigente, Administración debe activar la cuenta después de registrarla. Puedes dejar el código vacío. En **Mi plan**, elige la institución y carrera. Pulsa **Guardar carrera y ramos** para cargar toda la malla disponible. Si hay varias versiones de la malla, elige la que corresponda.

## Qué puede hacer cada perfil

| Perfil | Funciones |
|---|---|
| Estudiante | Elegir carrera y ramos, organizar clases y actividades, consultar el calendario y exportar la agenda. |
| Docente | Gestionar su horario, ramos y actividades. |
| Tutor académico | Consultar las agendas que le hayan asignado. |
| Coordinación académica | Revisar y resolver solicitudes de malla. |
| Administrador | Invitar estudiantes, activar cuentas y asignar perfiles. |

## Instalar el servidor

El código de la API está en [Servidor/Agenda-Academica-Servidor](Servidor/Agenda-Academica-Servidor). El servicio usa Python 3.12, Flask, Waitress y SQLite. El cliente guarda los cambios en el servidor seleccionado.

- [Inicio rápido](Servidor/Agenda-Academica-Servidor/README.md) para preparar el entorno y ejecutar la API localmente.
- [Guía del servidor](Servidor/Agenda-Academica-Servidor/GUIA_SERVIDOR.md) para despliegue, HTTPS, migraciones, respaldo y restauración.
- [Base inicial](Servidor/Catalogo.sqlite3) con el catálogo y sin cuentas. Para una instalación nueva, ejecuta `python gestionar.py restaurar RUTA/Catalogo.sqlite3` con un destino de base inexistente. Luego crea el primer administrador con `python gestionar.py administrador`.
- [Cobertura curricular y fuentes](Servidor/Agenda-Academica-Servidor/COBERTURA.md) para consultar las instituciones, carreras y mallas disponibles.
- [Paquete del servidor](Servidor/Agenda-Academica-Servidor.zip) listo para copiar al equipo que alojará la API.

## Desarrollo y verificación

El código del cliente está en [Fuentes/Academia.cs](Fuentes/Academia.cs). Desde PowerShell en la raíz, ejecuta `.\Fuentes\Compilar.ps1` para generar `Academia.exe`. Para probar la API, activa su entorno de Python, entra en `Servidor/Agenda-Academica-Servidor` y ejecuta `python -m unittest -v test_servidor`. Las pruebas utilizan una base temporal.

En la incorporación al repositorio se compiló el cliente, pasaron las 11 pruebas de la API y se comprobó que los archivos del ZIP coincidían con el código del servidor. Se verificó que la base inicial tiene cero usuarios, sesiones, invitaciones y actividades. El despliegue HTTPS se comprueba en el servidor de destino.

Al modificar una función, actualiza la guía que describe su uso. Si cambian las carreras o mallas, documenta la cobertura y el origen de los datos. Antes de distribuir una versión, regenera los paquetes afectados desde el código probado.

## Interfaz del cliente Windows

El acceso utiliza la tarjeta de dos columnas, el distintivo azul y la tipografía de títulos de la web. La ventana adapta la tarjeta al ancho disponible. El registro agrupa los campos en dos columnas y permite mostrar la contraseña. El tema claro u oscuro se guarda en el perfil local de Windows.

Después de entrar, **Hoy** reúne las clases y próximas entregas. **Actividades** incluye la búsqueda y exportación. **Calendario** abre el mes y permite revisar las actividades de cada día. **Mi plan** reúne ramos, carreras y sedes. Administración dispone de una tabla de personas con búsqueda; Coordinación revisa solicitudes de malla. El diseño nativo se encuentra en [Interfaz.cs](Fuentes/Interfaz.cs).

En **Nueva actividad**, el selector muestra los ramos de la malla disponible y los que ya tienes en la agenda. Al guardar una actividad en un ramo nuevo, también se incorpora ese ramo. [Ver el formulario en tema oscuro](docs/actividad-windows.png).

## Alertas de actividades

En Nueva actividad, elige una fecha y hora de Santiago a partir del próximo minuto. Si dejas vacío el aviso opcional, la alerta usa la hora de entrega. En Windows, puedes minimizar o cerrar la ventana. Academia continúa en el área de notificaciones mientras la sesión esté activa. Pulsa **Salir de Academia** en el icono para terminar el proceso. El navegador muestra el aviso en la pestaña de Academia y puede reproducir el sonido tras una interacción.
