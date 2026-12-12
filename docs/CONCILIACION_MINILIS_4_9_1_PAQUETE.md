# Paquete MiniLIS 4.9.1.0: conciliación técnica para QMS

31/10/2026. Examen de estructura y evidencias aportadas; no importación, aprobación institucional ni certificación del origen.

## Intervalo, versiones y conservación

El usuario confirma que las fechas se eligen al descargar: **intervalo desde-hasta arbitrario, no necesariamente mes natural**. El ejemplo declara 30/09/2026 a 31/10/2026. Deben conservarse ambos extremos tal como se declaran y el instante de generación, sin renombrarlo simplemente «octubre». Falta confirmar el criterio exacto de inclusión en el MiniLIS: campo de pertenencia, extremos inclusivos/exclusivos, zona horaria y corte de casos abiertos. No deducirlo de la mera etiqueta visual.

Se aportaron primero índice+resumen y después un paquete completo generado más tarde. No mezclar el PDF del primer envío con el manifiesto del segundo, aunque tengan el mismo nombre lógico y contenido visible. El sufijo local «(1)» es una renombración del archivo recibido, no una edición normativa. Las diez huellas del segundo índice coinciden con los diez archivos correspondientes. Esto comprueba coherencia de bytes con ese manifiesto, no autoría, firma, inmutabilidad externa ni aprobación.

Índice completo examinado: SHA-256 `A203B6F14EA54FAB2B16A77FD2FAF81A75B3D16341D0D167356AD13182E4ACE9`. No se copian los originales al repositorio ni se crean registros reales de prueba.

## Contenido y límites

| Archivo lógico | Aportación | Límite para QMS |
| --- | --- | --- |
| 00_INDICE.pdf | Periodo, generación local/UTC, versión del MiniLIS y manifiesto SHA-256. | La declaración de ausencia de identificadores debe comprobarse: no basta la etiqueta. No es firma digital ni aprobación. |
| 01_ACTIVIDAD.pdf | Actividad por tipo de muestra, panel/versión y servicio. | Granularidades diferentes; paneles no equivalen a muestras/estudios. La categoría de servicio desconocido debe conservarse, no descartarse. |
| 02_INDICADORES.pdf | Resumen de rechazo/salvedad/incidencia, TAT, actividad y reapertura. | Sigue siendo un resumen, que remite a F-1 para desglose/nota metodológica. No inventar el detalle ausente ni convertir «Sin datos» en cero. |
| 03_RECEPCION.pdf | Rechazos y salvedades con motivo y clave de muestra. | No contiene necesariamente todos los estados/códigos ni demuestra que categorías no se solapen. Claves de muestra siguen siendo datos seudonimizables, no anonimato garantizado. |
| 04_TRAZABILIDAD.csv | Una fila por clave de muestra observada, fechas de recepción/registro/adquisición/validación, paneles, actores y diferido. | No contiene por sí solo causas preanalíticas, objetivos TAT, urgencia, repetición/evaluabilidad ni la cadena FCS/análisis/informe íntegra. Fechas con cabecera Utc pero sin sufijo de zona: tratar como UTC declarado solo tras validar el contrato. |
| 05_VALIDACIONES.pdf | Recuentos de validaciones y reaperturas. | Cero validaciones con cero reaperturas no acredita tasa 0%: puede faltar denominador. No aporta universo de comunicaciones críticas ni impacto de rectificación. |
| 06_PANELES.pdf | Paneles/versiones, vigencia declarada, PNT y tubos. | Incluye al menos una entrada etiquetada borrador bajo el título de paneles vigentes y referencias PNT ausentes. No crear/aprobar métodos ni inferir vigencia de todas las filas desde el título. |
| 07_ACCESOS.csv | Eventos de accesos/acciones con entidad y contexto. | Contiene textos libres con identificadores clínicos a pesar de la declaración del índice; no importar ni publicar en bruto. No es un denominador de trazadores clínicos ni prueba de integridad criptográfica. |
| 08_COPIAS.pdf | Recuento de copias registradas por MiniLIS en el periodo. | Cero no demuestra por sí solo ausencia de todas las copias externas ni restaurabilidad/RTO/RPO. No sustituye registros de continuidad QMS. |
| 09_USUARIOS.pdf | Estado actual de usuarios/roles, explícitamente no historial de altas/bajas. | No reconstruye permisos ni cobertura de competencias en el periodo; no sincronizar roles ni conceder competencias QMS desde esta lista. |
| 10_CONTINGENCIA.pdf | Bloques reservados y registros diferidos del periodo. | Cero no equivale a disponibilidad completa, prueba de recuperación, simulacro satisfactorio o población completa de interrupciones. |

## Conciliaciones realizadas sobre el ejemplo

El CSV de trazabilidad tiene siete filas, siete claves distintas, cinco con adquisición y ninguna con validación. Sus doce relaciones muestra-panel concuerdan con los recuentos de actividad y con los totales del resumen. No se infiere por ello que panel sea la unidad «estudio» requerida ni se certifica que la población institucional esté completa.

Las proporciones del resumen conservan sus numeradores y denominadores. No sumar salvedad e incidencia como si fueran categorías excluyentes; se necesita relación/criterio por muestra. TAT total y analítico sin completados no son duración cero. Mediana y P90 son estadísticas distintas de la media; preservar unidad horas, método declarado de P90, redondeo y población. No reconstruir tiempos exactos desde valores redondeados.

El CSV de accesos tiene 291 eventos y seis columnas. La búsqueda estructural detecta siete contextos con marca de historia clínica. No se reproducen valores, identidades ni textos clínicos en este documento. El campo EntidadId también requiere revisión de minimización; borrar solo nombres visibles no garantiza anonimato.

## Qué puede apoyar por indicador

| Indicador | Evidencia disponible | Aún necesario |
| --- | --- | --- |
| I-01 | Proporciones resumidas, motivo de recepción y universo técnico de muestras observado. | Criterio completo de pertenencia/recepción, elegibilidad, causas/impacto y solapamientos; extracción estructurada minimizada para deduplicar de forma verificable. |
| I-02 | Hitos de trazabilidad y TAT por etapa, completados/abiertos separados. | Objetivos/versión de ANX-CIT-010, prestación/urgencia y reloj, informe elegible/versionado, corte/pendientes vencidos, nota metodológica íntegra. |
| I-03 | Actividad muestra/panel y versiones. | Unidad estudio y relaciones de repetición, planificación, causas y no evaluabilidad. No inferirlo de número de paneles/tubos/eventos. |
| I-06 | Cadena parcial de hitos y eventos; versión de panel como apoyo. | Selección de trazadores por riesgo, etapas FCS/análisis/informe, lotes/versiones/recuperación aplicables y evaluación explícita por trazador. |
| I-07 | Recuentos de validación/reapertura y eventos como apoyo a investigación. | Comunicaciones requeridas y tiempos, rectificaciones prevenibles/impacto, universos y componentes separados. Reapertura no equivale automáticamente a rectificación con impacto. |
| I-12 | Servicio solicitante como contexto de actividad. | Consultas, feedback/reclamaciones por canal/tipo, respuesta/cierre, pendientes, temas, mejoras y efecto. Actividad por servicio no mide satisfacción. |

## Siguiente implementación prevista

1. Recepción por paquete y periodo desde-hasta, con original inalterado, manifiesto y versiones separados. Evitar duplicar el mismo paquete y detectar periodos solapados sin sumar porcentajes, medianas o P90. No eliminar automáticamente otra captura por compartir periodo.
2. Verificación acotada de nombres/bytes/huellas contra el manifiesto, sin ejecutar nada incluido en documentos ni seguir rutas arbitrarias. Límite de tamaño/páginas/filas y sin extraer a rutas aportadas por el archivo.
3. Vista previa de correspondencias, estado disponible/sin datos/no aplicable, numerador/denominador/unidad y población por componente. Rechazar incoherencias; no activar indicadores al cargar un PDF.
4. Minimización previa de trazabilidad/accesos. No incorporar el CSV de accesos actual en bruto al gestor documental o a un export público bajo una etiqueta «sin identificadores». Resolverlo en el exportador MiniLIS o mediante un procedimiento explícito de minimización antes de custodia en QMS. No modificar aquí los originales recibidos.
5. Referencias a documentos controlados y confirmación humana de conciliación de fuente/población/periodo. La huella de manifiesto no reemplaza firma/aprobación ni custodia externa.
6. Mantener circuitos propios de QMS para competencias, métodos, documentos, equipos/reactivos, NC/CAPA, EQA y ambiente. El paquete no autoriza sincronizar o aprobar esos registros.

Actualización de programación: incorporada recepción técnica `MLIS-REC-1.0`, con vista previa/recibo agregado de huellas y brechas, sin conservar originales, filas ni identificadores de origen. Añadida revisión de aportación por componente/indicador `MLIS-COMP-1.0` desde cada recibo: cifras/estados y unidades originales, contrato/evidencia actuales por código (sin afirmar equivalencia semántica), pendientes y PDF auditado. No se ha programado aún el circuito de importación/aceptación por indicador ni cargado observaciones clínicas del paquete en la base real. Guías `RECEPCION_MINILIS_USO.md` y `REVISION_COMPONENTES_MINILIS_USO.md`. Los límites de este análisis y la aceptación reservada al laboratorio se mantienen.
