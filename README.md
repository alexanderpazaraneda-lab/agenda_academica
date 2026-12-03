# EntreRamos

Agenda académica para Windows y navegador con clases, actividades, mallas y avisos. El cliente nativo usa WinForms y los dos clientes se conectan a la misma API de Flask, Waitress y SQLite.

## Abrir y demostrar

1. Para Windows con .NET Framework 4.8, descarga [el ZIP de EntreRamos](https://github.com/richardfloresb13-commits/agenda_academica/releases/download/windows-2026.12.03/EntreRamos-Windows-Alwaysdata.zip), extráelo y abre `Academia.exe`. El [ejecutable del repositorio](Academia.exe) y la [versión web](https://alexanderpaz.alwaysdata.net/entreramos/) usan la misma base de datos en Alwaysdata. En el ejecutable, **Servidor** permite cambiar la dirección si hace falta.
2. Accede con RUT y contraseña. La cuenta determina la pantalla inicial. En **Mi malla**, puedes buscar la carrera y revisar los ramos por semestre.
3. En **Nueva actividad**, elige un ramo y la fecha y hora de entrega. Con **Activar aviso**, selecciona la fecha y hora en que quieres recibirlo, según la hora de Santiago. En **Avisos** puedes abrir la actividad, marcarla como leída y activar el sonido.
4. Abre otro navegador con la cuenta de administrador. En **Alumnos**, busca a los dos homónimos de la demo, abre la ficha por carrera, revisa su malla y registra un bloqueo con motivo. En la sesión abierta del alumno, abre una página protegida para comprobar el cierre del acceso. Al desbloquear, el alumno vuelve a entrar con una nueva sesión.

La demo se restaura en una base separada con sus credenciales privadas. El ZIP del proyecto incluye un catálogo inicial apto para una instalación limpia. [Inicio rápido de la API](Servidor/Agenda-Academica-Servidor/README.md)

En **Calendario**, selecciona un día para ver las clases semanales y las actividades que vencen en esa fecha. Las fechas con actividades llevan una banderita.

## Permisos y operación

| Perfil | Acceso |
|---|---|
| Estudiante y docente | Consultan su malla, gestionan su agenda y reciben sus propios avisos. |
| Tutor académico | Consulta el contenido académico de agendas asignadas. La bandeja de avisos pertenece a su destinatario. |
| Coordinación académica | Gestiona solicitudes de revisión de mallas. |
| Administrador | Consulta fichas y mallas de alumnos, controla acceso, revisa motivos y gestiona invitaciones. |

El navegador recupera los avisos vencidos al volver a entrar. En Windows, EntreRamos sigue en el área de notificaciones al cerrar su ventana con una sesión de alumno o docente. **Salir de EntreRamos** finaliza el proceso. En ambos clientes el sonido se activa desde **Avisos**.

- [Guía de instalación, actualización y recuperación](Servidor/Agenda-Academica-Servidor/GUIA_SERVIDOR.md)
- [Pruebas, fuentes de diseño y resultados](Servidor/Agenda-Academica-Servidor/PRUEBAS.md)
- [Cobertura curricular y fuentes oficiales](Servidor/Agenda-Academica-Servidor/COBERTURA.md)
- [Ficha en móvil](docs/ficha-360.png) · [Alumnos en escritorio](docs/alumnos-escritorio.png) · [Aviso en móvil](docs/aviso-360.png)

Para compilar el cliente, ejecuta `.\Fuentes\Compilar.ps1` desde PowerShell. Agrega `-Publicado` para preconfigurar la dirección de Alwaysdata en el ejecutable. Para probar el servidor, ejecuta `python -m unittest -v test_servidor` desde su carpeta con el entorno de Python activado.
