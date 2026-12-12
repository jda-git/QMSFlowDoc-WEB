# PDF de indicadores de calidad

Actualización: 28/10/2026. Plantillas internas de consulta `QMS-IND`, modelo 1.0. No certifican conformidad ISO 15189 ni sustituyen la validación del laboratorio frente a sus PNT.

## Ubicación y permisos

En **Mejora Continua**, ruta `/improvement`, pestaña **Indicadores**:

- **PDF del listado filtrado** descarga la selección de la tabla.
- **Informe PDF** de una fila descarga la ficha completa del indicador seleccionado.

En la pestaña de informes, **Todos los indicadores (PDF)** descarga el listado completo, sin aplicar los filtros de la pestaña Indicadores.

Las descargas requieren cuenta activa/no bloqueada y lectura e impresión vigentes del módulo **Quality**. Se resuelven los roles actuales desde la base y se comprueban de nuevo antes de entregar el archivo. No se modifican permisos guardados ni se añade un permiso nuevo de Indicadores. La exportación no utiliza los valores del formulario sin guardar ni una copia antigua de la lista: vuelve a consultar la base en una instantánea consistente.

## Seleccionar los registros

La tabla y el PDF filtrado comparten los criterios:

1. **Buscar indicador por nombre, área o periodo**: coincidencia parcial sin distinguir mayúsculas/minúsculas.
2. **Periodo registrado**: texto exacto, sin distinguir mayúsculas/minúsculas. No se interpreta como fecha. `2026-T3`, `septiembre de 2026` y `2026-09` no son periodos equivalentes automáticamente.
3. **Cumplimiento almacenado**: todos, cumple declarado o no cumple declarado. Se utiliza el booleano guardado, no una nueva evaluación aritmética.

Orden: fecha de alta descendente, nombre e ID como desempate. Sin recorte de cinco, 80 o 500 registros. Si no hay coincidencias, se emite un listado que lo indica. No se suman ni promedian valores de distintos indicadores, unidades o periodos, ni se inventa una serie temporal.

Ejemplo: buscar `citometría`, escoger `2026-T3` y `No cumple declarado` para revisar los indicadores introducidos bajo esa denominación. No encontrar filas no acredita que todos los procesos del laboratorio hayan sido medidos.

## Contenido del listado y de la ficha

El listado incluye ID, nombre, área, periodo, alta, objetivo, regla, resultado, unidad, cumplimiento guardado, tendencia declarada, comparación informativa, responsable/plazo, seguimiento informativo, aprobación registrada y referencia documental. El detalle de análisis, plan de acción, revisión de eficacia y notas de aprobación se conserva en la **ficha individual**.

La ficha imprime todos los campos funcionales de `QualityIndicator` sin introducir valores ausentes: identificación, medida, análisis, acción, responsable, plazo, eficacia/fecha, referencia y aprobación/fecha/notas. Se mantienen los decimales almacenados, sin redondearlos a dos cifras; se usa punto como separador decimal en el PDF para conservar una representación inequívoca.

Ausencias: `No consta`; una fecha por defecto sin informar no se presenta como una fecha real. Los nombres de responsable y aprobación son texto declarado, no se resuelven como identidad autenticada ni se convierten en nuevas firmas. La tendencia es la introducida por el usuario, no un análisis estadístico calculado sobre otros periodos.

## Cumplimiento y seguimiento: qué se calcula y qué no

El PDF distingue:

- **Cumplimiento almacenado**: el valor guardado en QMS.
- **Comparación aritmética informativa**: `Maximo` significa resultado menor o igual al objetivo; `Minimo`, mayor o igual; `Igual`, igualdad decimal exacta. Una regla distinta o vacía se considera no evaluable, sin aplicar por defecto una regla de máximo.
- **Coincide con cumplimiento almacenado**: identifica discrepancias sin corregirlas automáticamente.

Ejemplo: objetivo máximo de 5 días, resultado de 7 días y cumplimiento guardado `Sí`. La copia muestra los tres valores y señala que la comparación no coincide. No cambia el booleano, reabre un caso ni emite una nueva decisión de aprobación.

El seguimiento utiliza los datos guardados y el día local del servidor en la captura:

- Cumple declarado no implica que cualquier acción asociada esté cerrada.
- Texto de eficacia sin fecha, o fecha sin texto, se identifica como seguimiento incompleto.
- Texto y fecha de eficacia no acreditan por sí mismos resultado favorable, cierre formal o verificación independiente.
- Sin eficacia registrada, se indica si el plazo es anterior al día de captura. El día del propio vencimiento no se considera vencido por esta consulta.

El módulo actual registra valores manuales por indicador/periodo: esta exportación no obtiene numeradores/denominadores, no valida la fuente primaria, no calcula tasas desde NC, IQC, EQA, Equipamiento u otros módulos y no implementa automáticamente el indicador I-09 de los PNT. El encaje institucional de definiciones, fórmulas, responsables, frecuencias y criterios sigue siendo necesario.

## Referencia al Gestor Documental

Sin evidencia vinculada se indica expresamente. Si existe un ID:

- Siempre se conserva la referencia ID que pertenece al indicador.
- Código, título, estado y papelera actuales del documento solo se consultan e imprimen con lectura e impresión vigentes de **Documents**. Sin esos permisos se omiten metadatos, sin consultar existencia o contenido.
- Con permiso, un documento no localizado se indica como tal, sin sustituirlo ni inferir su eliminación. Un documento obsoleto o en papelera se identifica sin reactivarlo.
- La referencia es al catálogo actual, no a una versión histórica congelada. No se lee el archivo, fusionan anexos, verifica su firma ni se adjudica al indicador el estado de aprobación del documento.

Si se revoca Documents durante la generación y la copia contiene metadatos de ese catálogo, la entrega se bloquea. Los permisos de Documents no son necesarios para imprimir la ficha básica con el ID como referencia.

## Aprobación, trazabilidad y custodia

Los campos de aprobación son los almacenados: el PDF no aprueba ni cierra. El modelo no fija una versión inmutable del indicador aprobada en esa fecha, y la exportación no comprueba si hubo ediciones posteriores. No debe utilizarse la presencia de fecha/nombre para afirmar que una versión determinada de todos los datos quedó firmada.

La exportación genera el evento HMAC `EXPORT_INDICATOR_PDF` antes de entregar bytes. Registra emisor, emisión, origen/filtros, captura y huellas SHA-256 de instantánea y archivo final. Un fallo al guardar auditoría o una revocación de permisos impide la descarga. No se incluye auditoría global ni se modifica el registro de origen al imprimirlo.

Las copias se generan en memoria y se descargan directamente, sin guardar nuevos HTML/Word en el servidor. No están cifradas, firmadas digitalmente ni archivadas automáticamente como documentos inmutables. El contenido libre puede contener datos personales/clínicos: valide destinatarios, finalidad, ubicación de descarga, retención y destrucción. El acceso continúa siendo por módulo, no por indicador/expediente.

## Informes antiguos de Mejora Continua

Los HTML/Word ya existentes no se borran ni migran en esta fase. Su descarga por `/api/exports` exige ahora lectura e impresión Quality, cuenta activa/no bloqueada y roles actuales; ya no basta lectura. Se conserva la validación de nombre/ruta y extensiones permitidas, y se registra el usuario ID/nombre actual de la descarga. Si el perfil deja de descargar informes antiguos, revise expresamente su permiso de impresión, no conceda una excepción global por rol.

Ese controlador atiende también informes antiguos de otros apartados de Mejora Continua. No convierte su contenido en registros PDF controlados, no verifica la huella original de cada archivo ni reconstruye sus versiones, y no añade un catálogo/ACL individual de exports. La generación antigua de los otros apartados conserva su implementación hasta la fase correspondiente.

## Alcance de esta fase

Se actualizan selección, exportaciones y controles de descarga, no los formularios/circuitos de alta, edición o aprobación del indicador. No se invalidan aprobaciones existentes ni se alteran históricos. Pendientes: validación institucional del modelo y cálculo de cada indicador, versiones aprobadas inmutables, denominadores/fuentes primarias estructurados si se requieren, permisos del circuito de edición/aprobación y custodia definitiva.

La carga/exportación completa se realiza en memoria. La ausencia de un límite de filas evita omisiones silenciosas, pero no añade trabajos en segundo plano ni paginación de servidor: valide el rendimiento con el volumen real.

Las pruebas de permisos, conservación, reglas, precisión, referencias, seguimiento, filtros y descargas antiguas se ejecutan en SQLite aislado, sin indicadores ficticios en la base real. Resultados finales, revisión visual y comprobación de base/arranque en `ACTUALIZACION_PNT_GEN.md`.
