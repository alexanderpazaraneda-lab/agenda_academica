# Cobertura del catálogo académico de EntreRamos

El catálogo de la entrega publicada contiene 1.454 ofertas, 105 registros seleccionables y 290 entradas curriculares en siete versiones de malla. Los registros seleccionables incluyen fichas de admisión y ofertas por institución y carrera. La disponibilidad de ramos se muestra al elegir el plan en **Mi malla**. Las carreras con malla pendiente se pueden guardar en el perfil.

## Ofertas y fichas de admisión

- **Oferta SIES 2026.** Se incluyeron las 1.164 filas del IP INACAP con estado «Vigente con estudiantes nuevos», correspondientes a 66 nombres de carrera y 29 etiquetas de sede. Se añadieron 290 ofertas de 30 combinaciones de institución y carrera de IP AIEP, IP Duoc UC, Pontificia Universidad Católica de Chile, Universidad de Chile y Universidad de Concepción. La selección prioriza familias con alta matrícula de primer año. [Planilla SIES del 5 de junio de 2026](https://www.mifuturo.cl/wp-content/uploads/2026/06/Oferta_Academica_2026_SIES_05_06_2026_WEB_E.xlsx) · [Informe SIES de matrícula 2025, pp. 22–23](https://mifuturo.cl/wp-content/uploads/2025/07/Informe_Matricula_2025_SIES.pdf)
- **Fichas de admisión.** El corte del 2 de diciembre de 2026 registra 68 fichas de INACAP, con 63 nombres de carrera debido a variantes de modalidad. Se encontró al menos un enlace PDF en 61 fichas. Consulta los nombres, las etiquetas y los enlaces en el [directorio importado](catalogo/carreras-inacap.json). [Directorio institucional de carreras](https://portal.inacap.cl/carreras)

Una oferta identifica programa, sede y jornada en su fecha de corte. Una ficha puede enlazar a la malla publicada por la institución. Los ramos que se pueden seleccionar en EntreRamos son los consignados en [planes.json](catalogo/planes.json).

## Mallas con ramos disponibles

| Institución | Carrera y versión | Entradas | Semestres cargados |
|---|---|---:|---|
| IP INACAP | Analista Programador, matrícula 2027 | 23 | 1 al 4 |
| IP INACAP | Ingeniería en Informática, matrícula 2027 | 47 | 1 al 8 |
| CFT INACAP | Analista Programador, otoño 2023 | 5 | 1, carga histórica parcial |
| Universidad de Chile | Derecho, plan de formación publicado | 65 | 1 al 10 |
| Universidad de Chile | Psicología, plan de formación publicado | 48 | 1 al 10 |
| Universidad de Chile | Ingeniería Civil en Computación, malla 2019 | 52 | 1 al 11 |
| Universidad de Chile | Enfermería, decreto 2026 | 50 | 1 al 8 |

Los dos planes de IP INACAP comparten un tramo articulado en la fuente institucional. Enfermería tiene pendientes los semestres noveno y décimo, cuyas prácticas aparecen agrupadas en la publicación. Los bloques electivos con el mismo nombre en un semestre aparecen como una entrada. Los ramos personales pertenecen a la agenda de quien los crea.

Fuentes de las mallas. [Informática IP INACAP](https://repo.inacapmovil.cl/pdf_mallas/TECNOLOGIA-APLICADA/informatica-ciberseguridad-y-telecomunicaciones/ANALISTA-PROGRAMADOR-E-INGENIERIAS-FB5-FB50-1-IEC-IEC-1-IEI-IEI-2-4.pdf) · [Analista Programador CFT](https://www.inacap.cl/web/pdf_mallas/TECNOLOGIAS-APLICADAS/AREA-TECNOLOGIAS-DE-INFORMACION-Y-CIBERSEGURIDAD/B5-B50-12-Informatica_CFT.pdf) · [Derecho](https://derecho.uchile.cl/carreras/4997/derecho) · [Psicología](https://facso.uchile.cl/pregrado/carreras/psicologia) · [Ingeniería Civil en Computación](https://fau.uchile.cl/carreras/4971/ingenieria-civil-en-computacion) · [Enfermería](https://medicina.uchile.cl/carreras/5010/enfermeria)

Para incorporar una malla pendiente, abre la ficha de admisión, verifica el período, sede y modalidad, y coteja los ramos semestre por semestre con la publicación oficial antes de cargar una versión nueva en `planes.json`.
