# Cobertura de INACAP
Corte de consulta: 2 de diciembre de 2026.

- Directorio institucional de admisión: 68 fichas publicadas, 68 incluidas; 63 nombres distintos porque hay fichas distintas para algunas modalidades. Se detectó al menos un enlace PDF de malla en 61 fichas. Las 7 restantes conservan el enlace a su ficha. El detalle completo con nombres, URL, etiquetas y enlaces detectados está en catalogo/carreras-inacap.json. Fuente: https://widgets.inacap.cl/widgetsportalcarreras/template.php desde https://portal.inacap.cl/carreras.
- Oferta 2026: 1.164 de 1.164 filas de IP INACAP con estado «Vigente con estudiantes nuevos» en la planilla SIES del 05/06/2026; 66 nombres de carrera y 29 etiquetas de sede. La unidad es código único de oferta. Quedan fuera 1.151 ofertas del IP y 630 de Universidad Tecnológica de Chile INACAP sin admisión nueva en ese corte. La nómina institucional vigente y el corte histórico SIES tienen fechas y unidades diferentes. Fuente: https://www.mifuturo.cl/wp-content/uploads/2026/06/Oferta_Academica_2026_SIES_05_06_2026_WEB_E.xlsx
- Ramos incorporados: IP INACAP Analista Programador, 23 posiciones en cuatro semestres; IP INACAP Ingeniería en Informática, 47 en ocho semestres; CFT INACAP Analista Programador histórico, cinco asignaturas del primer semestre. Cada versión en planes.json conserva su propia fuente. Los primeros dos planes comparten el tramo articulado según el documento de matrícula 2027. En total hay 75 posiciones en tres versiones, sin multiplicación por sede.
- La transcripción de ramos, prerrequisitos y alternativas para todo el directorio sigue parcial. Un enlace PDF no acredita que los ramos estén cargados. Para resolver cada pendiente, abrir la URL de su ficha en el JSON, verificar la malla, su período, jornada y sede, y cotejar cada semestre antes de agregar esa versión a planes.json. No se asignaron equivalencias automáticas entre fichas 2027 y ofertas 2026.
- Solo se localizó la edición V3 del 18/11. No fue posible conciliar el informe del 26/11 registro por registro.

## Ampliación del catálogo
Se añadieron 30 combinaciones de institución y carrera que reúnen 290 ofertas vigentes en cinco instituciones, usando la misma planilla SIES 2026 y filtrando pregrado con estudiantes nuevos. La selección prioriza familias con alta matrícula de primer año según el informe SIES 2025, páginas 22–23. Los registros adicionales identifican oferta, sede y jornada. Las asignaturas personales quedan en la agenda del estudiante y no forman parte de una malla oficial.
Fuente de matrícula: https://mifuturo.cl/wp-content/uploads/2025/07/Informe_Matricula_2025_SIES.pdf

## Mallas disponibles para selección por semestre

Se incorporaron 215 entradas de la Universidad de Chile. Derecho tiene 65 ramos o bloques en 10 semestres. Psicología tiene 48 en 10 semestres. Ingeniería Civil en Computación tiene 52 en 11 semestres del plan 2019. Enfermería tiene 50 en los primeros ocho semestres del decreto de 2026. La fuente publica las prácticas de noveno y décimo en conjunto, por lo que quedan pendientes de asignación por semestre. Si una malla repite un bloque electivo con el mismo nombre en el mismo semestre, se muestra una entrada para ese bloque.

Fuentes oficiales: [Derecho](https://derecho.uchile.cl/carreras/4997/derecho), [Psicología](https://facso.uchile.cl/pregrado/carreras/psicologia), [Ingeniería Civil en Computación](https://fau.uchile.cl/carreras/4971/ingenieria-civil-en-computacion) y [Enfermería](https://facso.uchile.cl/carreras/5010/enfermeria).

El catálogo incluye 290 entradas curriculares en siete versiones de plan. Para las demás fichas, la interfaz permite guardar la carrera y muestra que los ramos están pendientes de carga.
