# Evaluación IV de Ingeniería de Software

El informe documenta 21 casos ejecutados con EntreRamos, versión `d0145ac` de `main`. Los 21 resultaron satisfactorios. La matriz incluye la API, la web y la integración del cliente WinForms con la web, con bases SQLite temporales. La suite habitual del servidor también aprobó 22 pruebas.

- [Informe de evaluación en Word](Informe-Evaluacion-IV-EntreRamos.docx)
- [Resultados observados en los 20 casos automatizados](resultados.json)
- [Resultado I04 del guardado en Windows y la lectura en Chrome](caso-I04.json)
- [Comprobaciones del despliegue público y del paquete Windows](resultados-publicacion.json)

## Resultados por tipo

| Tipo | Casos | Satisfactorias | Fallidas | Pendientes | Comprobaciones |
| --- | --- | ---: | ---: | ---: | --- |
| Funcional | F01–F07 | 7 | 0 | 0 | Registro, malla, horario, plazos, avisos, estados y catálogo |
| Integración | I01–I04 | 4 | 0 | 0 | Guardado web y lectura por API, exportación ICS, rutas de la subruta WSGI y sincronización Windows–web |
| Seguridad | S01–S04 | 4 | 0 | 0 | Sesión, fichas, permisos del tutor y umbral de bloqueo |
| Confiabilidad | C01–C02 | 2 | 0 | 0 | Conflictos de edición, reintentos y entrega única de avisos |
| Recuperación | R01–R02 | 2 | 0 | 0 | Restauración de SQLite y rechazo completo de un lote inválido |
| Usabilidad | U01–U02 | 2 | 0 | 0 | Ingreso por teclado y calendario a 360 px |
| **Total** | | **21** | **0** | **0** | |

En Alwaysdata respondieron la página y el punto de salud. La sesión sin autenticación devolvió HTTP 401 y una ruta inexistente devolvió HTTP 404. El ejecutable del release coincidió con el incluido en el repositorio y compiló desde las fuentes. Las verificaciones complementarias de ingreso autenticado y sincronización Windows–web en Alwaysdata quedaron pendientes de una cuenta de presentación autorizada.

## Capturas de ejecución

El Anexo C contiene cinco capturas de una repetición en Chrome. El Anexo D muestra el resultado de I04 en Windows y en la web.

| Caso | Capturas |
| --- | --- |
| I01 | [Actividad guardada](capturas/I01-actividad-guardada.png) |
| U01 | [Mensaje de error de acceso](capturas/U01-error-ingreso.png) y [pantalla Hoy tras corregir la clave](capturas/U01-ingreso-recuperado.png) |
| U02 | [Clase del sábado 5](capturas/U02-calendario-sabado-1.png) y [la misma clase el sábado 12](capturas/U02-calendario-sabado-2.png) |
| I04 | [Actividad guardada en WinForms](capturas/I04-guardado-winforms.png) y [lectura desde Chrome](capturas/I04-lectura-web.png) |

En U01 se cubren los campos de RUT y contraseña. Los archivos tienen fecha, navegador y sumas SHA-256 en el [registro de la repetición](capturas/registro.json) y en el [resultado I04](caso-I04.json).

## Datos de ensayo de F01

`REG-01` es el registro sintético «Prueba Evaluación», con correo `eval4@example.invalid`. [El generador en `verificar.py`](verificar.py) toma una base de RUT fija y calcula su dígito con `dv`. El método `registration` prueba el valor generado y una variante que reemplaza el dígito por `!`. Usa la misma clave temporal para contraseña y confirmación en el formulario de alta.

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

### Repetir I04 en Windows

Se requiere Windows con .NET Framework 4.8 o posterior, además del entorno Python y Playwright preparado arriba. La ejecución registrada usa 4.8.1.

```powershell
& .\.venv\Scripts\python.exe docs/evaluacion-iv/verificar_winforms.py --salida (Join-Path $agendaHerramientas 'caso-I04.json')
```

Abre el ejecutable temporal que indica el comando. El arranque autentica la cuenta sintética contra la API local y abre el formulario original de Academia.exe. En **Nueva actividad**, completa los valores mostrados en la terminal y guarda desde la interfaz. El verificador abre Chrome con otra sesión y comprueba que la web y su API leen una sola actividad con el mismo identificador y datos. El parámetro `--capturas` permite guardar la captura de Chrome. Para incorporar la captura nativa durante el ensayo, guarda en ese mismo directorio `I04-guardado-winforms.png` cuando la lista de Windows muestre la actividad.

La suite habitual del servidor se ejecuta por separado con `python -m unittest -v test_servidor` desde `Servidor/Agenda-Academica-Servidor`, usando el mismo entorno virtual.
