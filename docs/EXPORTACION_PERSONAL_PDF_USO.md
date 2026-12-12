# Exportación PDF de Personal y Formación

Actualización: 28/10/2026. Modelos de consulta 1.0.

## Dónde se utiliza

Los botones están en **Personal y Formación**, sin añadir otra entrada al menú lateral. Descargan un PDF real; para imprimirlo, abra el archivo en su visor PDF e imprima desde allí.

| PDF | Ubicación y alcance |
| --- | --- |
| Listado de Personal filtrado | Pestaña Plantilla de Personal. Respeta la búsqueda de Personal y «Mostrar personal de baja». No aplica los filtros de otras pestañas. |
| Expediente completo | Dentro de la ficha individual. Incluye datos de la persona, formaciones, estados resumen de competencia, evaluaciones y autorizaciones. |
| Formación | En cada participación formativa de la ficha. Incluye actividad, resultado, fecha real de finalización y referencia al certificado si consta. |
| Evaluación | En cada evaluación de competencia de la ficha. Incluye fechas, resultado, evaluador registrado, métodos, hallazgos, acciones y evidencia. |
| Autorización | En cada autorización de la ficha. Incluye alcance, otorgante registrado, fechas, restricciones y eventual revocación. |
| Actividad y participantes | En la fila de la actividad formativa. Incluye definición de la actividad y todas sus participaciones registradas, también anuladas o de personas de baja. |
| Catálogo de competencias, plantillas y métodos de evaluación | Pestaña Catálogo de Competencias. Definiciones seleccionadas, todas las versiones de sus plantillas y, en otra sección, el catálogo general de métodos de evaluación; no son métodos analíticos. |
| Catálogo de autorizaciones | Pestaña Catálogo de Autorizaciones. Definiciones, alcance, validez configurada y competencias requeridas; no personas autorizadas. |
| Catálogo de tipos de formación | Pestaña Actividades de Formación. Tipos disponibles en el selector de las actividades; no es el plan anual ni el listado de actividades realizadas. |

El expediente completo incluye los históricos anulados y revocados, aunque la vista habitual de las tarjetas no muestre todos ellos. No aplica el límite de filas visible en pantalla. Imprimir una actividad no convierte la asistencia en competencia o autorización.

Ejemplo: abra una persona, descargue su expediente y contraste una formación con su certificado. Si la evaluación está vencida, el PDF conserva el resultado registrado y añade la advertencia; no la renueva ni modifica su fecha. Para consultar una actividad colectiva, utilice su PDF específico, no el de una sola persona.

## Opciones de los catálogos

En cada una de las tres pestañas anteriores aparece un botón de PDF del catálogo y **«Incluir entradas inactivas en el PDF del catálogo»**, desmarcada por defecto. Esa opción solo afecta a la descarga, no altera las tablas visibles ni reutiliza la búsqueda o «Mostrar personal de baja» de la plantilla de Personal. La descarga incluye todas las definiciones de ese catálogo que cumplan la selección, sin recorte por las filas de la pantalla. El filtro aplicado queda en el PDF y en auditoría.

En competencias se incluyen siempre todas las versiones de plantilla de cada competencia seleccionada, también inactivas/obsoletas o con efecto futuro, claramente advertidas. No se incluyen las plantillas de competencias excluidas por el filtro. La sección de métodos de evaluación es un catálogo general independiente y respeta la selección de inactivos: no significa que todos esos métodos sean obligatorios o se hayan utilizado en cada competencia. La rúbrica se presenta como texto JSON almacenado, sin generar una evaluación ni interpretarla como una decisión nueva.

En autorizaciones se mantienen todas las competencias requeridas vinculadas, aunque estén inactivas. Se advierte la inactividad y las incoherencias entre el indicador «Requiere competencia» y sus vínculos, sin eliminarlos ni corregirlos automáticamente. Un plazo configurado ausente no se convierte en autorización indefinida. Si el catálogo está vacío o la selección no encuentra entradas, el PDF lo indica expresamente.

Los catálogos muestran las identidades de autor/aprobador que constan, sin reconstruir una firma. El modelo de plantilla no almacena una fecha de aprobación separada: no se inventa a partir de su fecha de efecto. Los tipos de formación tampoco tienen campos propios de versión, autor o fecha de aprobación, y el PDF explicita ese límite. La versión 1.0 de la cabecera corresponde a la plantilla de exportación, no a la aprobación institucional del catálogo.

Ejemplo: para comprobar una autorización de adquisición en citometría, abra su catálogo y descargue el PDF. Si incluye una competencia retirada, aparecerá con la advertencia de inactividad incluso con el selector de inactivos desmarcado, porque sigue siendo un requisito vinculado. Para revisar también las definiciones retiradas de autorización, marque la opción y descargue otra copia. No cambia ninguna concesión individual.

## Fechas, estados y fuentes

- Una fecha ausente se muestra como «No consta». Se ha eliminado también de la consulta web la sustitución de una finalización de formación desconocida por la fecha de hoy. No se modifican las fechas almacenadas.
- Se diferencia el estado registrado de las advertencias temporales: vencimiento, inicio futuro, ausencia de fin de validez, perfil/cuenta o catálogo inactivos cuando corresponde. No se recalculan ni reescriben estados o cualificaciones al exportar.
- Los nombres de personas, definiciones de catálogos, requisitos y plantillas son los consultados al emitir. No se presentan como nombres, firmas o rúbricas congeladas en el momento histórico de la actuación.
- Las identidades antiguas que referencian perfil o cuenta se resuelven con ese alcance; una identidad ausente o ambigua se advierte, no se inventa un firmante.
- Las evidencias existentes se vinculan por ID de documento, no por una versión histórica fijada al registrar. Con permiso de lectura e impresión de Documentos se añaden código, título, estado y metadatos de la versión actual, indicando expresamente este límite. Sin ambos permisos, solo se mantiene el ID ya registrado en Personal.
- No se leen ni fusionan los archivos anexos, no se comprueban sus bytes ni firmas y no se acredita que la versión actual sea la que sustentó una decisión antigua. Si se necesita esa garantía, debe conservarse la evidencia histórica correspondiente en el circuito aprobado del centro.

## Seguridad y trazabilidad

La exportación requiere cuenta activa, no bloqueada y permisos actuales de **lectura e impresión de Personal**. Ocultar o mostrar el botón no sustituye el control en servidor. Se comprueban nuevamente los permisos tras generar el PDF, antes de registrar y entregar el archivo; si se revocan durante el proceso, se bloquea la entrega. Los metadatos de Documentos tienen su comprobación adicional.

Los tres PDF de catálogo no consultan documentos ni expedientes nominales y no necesitan permisos de Documentos. Sí pueden contener el nombre de autor/aprobador registrado y del emisor de la consulta, bajo el permiso de Personal.

El alcance sigue siendo el permiso global del módulo Personal: esta fase no introduce aislamiento por persona o expediente. Configure el acceso con criterio restrictivo, porque el documento puede contener datos profesionales y personales. Proteja también los archivos una vez descargados y su custodia, envío y conservación.

Se consulta una instantánea consistente y se registra `EXPORT_STAFF_PDF` en auditoría, con solicitante, tipo de informe, origen/filtros y huellas SHA-256 de la instantánea y del archivo PDF final. La auditoría utiliza la protección existente de QMS; estas huellas no son una firma digital del PDF. Un fallo al registrar la auditoría impide devolver el archivo. La posterior transferencia del navegador no confirma por sí misma que el usuario lo haya guardado o impreso.

Los modelos incluyen identificación, versión del modelo, identificador de emisión, fecha UTC, numeración de páginas y huella del contenido. Los nombres de archivo usan identificadores, no nombres personales.

## Encaje documental y límites

La cabecera del expediente referencia REG-CIT-PER-001-01 como orientación de encaje. Los otros códigos `QMS-PER-*` son modelos internos de exportación, no nuevos códigos REG institucionales. El laboratorio debe validar equivalencia, contenido, permisos, firma aceptada y conservación antes de declararlos registros oficiales.

Son copias de consulta, **no nuevas aprobaciones ni autorizaciones clínicas**. No sustituyen la matriz maestra REG-CIT-PER-001-09, no certifican I-09 ni cobertura de tareas, no habilitan actividad por el rol informático y no generan una copia aprobada inmutable custodiada automáticamente.

Los catálogos de competencias (con plantillas y métodos de evaluación), tipos de formación y autorizaciones ya tienen exportación independiente de consulta. Los códigos internos `QMS-PER-CAT-*` no crean nuevos REG obligatorios. No se amplía en esta fase su circuito de aprobación ni se completa retrospectivamente evidencia ausente; la salida no es una versión maestra aprobada/inmutable ni sustituye el control documental institucional de esos catálogos.

## Verificación técnica de esta fase

No requiere migración, nuevos permisos ni cambios de claves. Las pruebas usan SQLite aislado y personas de simulacro; no se crean formaciones, evaluaciones o autorizaciones ficticias en la base real. La comparación con la copia previa conserva las 109 tablas, incluida la historia de migraciones, y sus registros.

La fecha de finalización del DTO compartido ahora admite ausencia (`DateTime?`). Se ha adaptado la vista web y el diálogo consumidor de escritorio; los consumidores deben recompilarse juntos. La compilación C# del cliente x64 alcanza la fase de copia, pero la compilación completa del cliente de escritorio se detiene con MSB3030 por ausencia de `obj/x64/Debug/net8.0-windows10.0.19041.0/apphost.exe`. No se da por validado su empaquetado. Esto no impide la compilación y ejecución del proyecto web verificado en esta fase.
