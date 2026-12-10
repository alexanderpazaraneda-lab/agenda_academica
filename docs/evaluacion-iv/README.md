# Evaluación IV de Ingeniería de Software

El informe documenta 20 casos ejecutados con EntreRamos, versión `d0145ac` de `main`. Los 20 resultaron satisfactorios. La matriz se ejecutó en la API y la web con una base SQLite temporal. La suite habitual del servidor también aprobó 22 pruebas.

- [Informe de evaluación en Word](Informe-Evaluacion-IV-EntreRamos.docx)
- [Resultados observados en la corrida del 9 de diciembre de 2026](resultados.json)
- [Comprobaciones del despliegue público y del paquete Windows](resultados-publicacion.json)

## Resultados por tipo

| Tipo | Casos | Satisfactorias | Fallidas | Pendientes | Comprobaciones |
| --- | --- | ---: | ---: | ---: | --- |
| Funcional | F01–F07 | 7 | 0 | 0 | Registro, malla, horario, plazos, avisos, estados y catálogo |
| Integración | I01–I03 | 3 | 0 | 0 | Guardado web y lectura por API, exportación ICS y rutas de la subruta WSGI |
| Seguridad | S01–S04 | 4 | 0 | 0 | Sesión, fichas, permisos del tutor y umbral de bloqueo |
| Confiabilidad | C01–C02 | 2 | 0 | 0 | Conflictos de edición, reintentos y entrega única de avisos |
| Recuperación | R01–R02 | 2 | 0 | 0 | Restauración de SQLite y rechazo completo de un lote inválido |
| Usabilidad | U01–U02 | 2 | 0 | 0 | Ingreso por teclado y calendario a 360 px |
| **Total** | | **20** | **0** | **0** | |

En Alwaysdata respondieron la página y el punto de salud. La sesión sin autenticación devolvió HTTP 401 y una ruta inexistente devolvió HTTP 404. El ejecutable del release coincidió con el incluido en el repositorio y compiló desde las fuentes. Las verificaciones complementarias de ingreso autenticado y sincronización Windows–web en Alwaysdata quedaron pendientes de una cuenta de presentación autorizada.

## Capturas de ejecución

El Anexo C del informe contiene cinco capturas de una repetición de pruebas del mismo prototipo en Chrome con una base temporal.

| Caso | Capturas |
| --- | --- |
| I01 | [Actividad guardada](capturas/I01-actividad-guardada.png) |
| U01 | [Mensaje de error de acceso](capturas/U01-error-ingreso.png) y [pantalla Hoy tras corregir la clave](capturas/U01-ingreso-recuperado.png) |
| U02 | [Clase del sábado 5](capturas/U02-calendario-sabado-1.png) y [la misma clase el sábado 12](capturas/U02-calendario-sabado-2.png) |

En U01 se cubren los campos de RUT y contraseña. La fecha, el navegador, las observaciones y las sumas SHA-256 de las imágenes constan en el [registro de la repetición](capturas/registro.json).

## Repetir la matriz

Ejecuta los comandos desde la raíz del repositorio en PowerShell. Se requiere Python 3.12, Node.js con npm y Chrome instalado.

```powershell
py -3.12 -m venv .venv
& .\.venv\Scripts\python.exe -m pip install -r Servidor/Agenda-Academica-Servidor/requirements.txt
$agendaHerramientas = Join-Path $env:TEMP 'entreramos-evaluacion-iv'
npm install --prefix $agendaHerramientas playwright@1.62.1
$env:NODE_PATH = Join-Path $agendaHerramientas 'node_modules'
& .\.venv\Scripts\python.exe docs/evaluacion-iv/verificar.py --version-prototipo d0145ac --salida (Join-Path $agendaHerramientas 'resultados.json') --capturas (Join-Path $agendaHerramientas 'capturas')
```

El verificador crea una base de datos temporal, usa un puerto libre en `127.0.0.1` y controla Chrome con Playwright. Las fechas de los casos se calculan en la zona de Santiago a partir del momento de la ejecución. Los identificadores de los casos coinciden con el informe.

La suite habitual del servidor se ejecuta por separado con `python -m unittest -v test_servidor` desde `Servidor/Agenda-Academica-Servidor`, usando el mismo entorno virtual.
