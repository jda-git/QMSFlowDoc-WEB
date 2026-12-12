# PDF de la matriz y las fichas de riesgos

Actualización: 28/10/2026. Plantilla interna de consulta `QMS-RIESGO`, modelo 1.0. No sustituye el PNT de riesgos, su aprobación institucional o la validación del circuito, ni certifica conformidad ISO 15189.

## Ubicación y permisos

En **Mejora Continua**, ruta `/improvement`, pestaña **Riesgos**:

- **PDF de la matriz completa**: todos los riesgos almacenados, incluidos los retirados.
- **Ficha PDF** junto a una fila: expediente individual del riesgo.

En **Control ISO**, **Matriz de riesgos (PDF)** descarga igualmente la matriz completa. Se sustituyen las nuevas exportaciones HTML/Word de riesgos por descarga PDF directa en memoria. No se borran ni convierten los archivos antiguos.

Requiere cuenta activa/no bloqueada y lectura e impresión vigentes de **Quality**. Los botones emplean el mismo permiso de impresión que otros informes de Calidad; el servidor resuelve roles actuales y repite la comprobación antes de entregar el archivo. No se conceden permisos automáticamente ni se crea un módulo independiente de permisos de Riesgos.

La consulta se realiza de nuevo en una instantánea consistente de la base: no imprime las modificaciones sin guardar del formulario, ni necesariamente la copia cargada antes en la tabla. Durante la impresión no se guardan ajustes de matriz ni se modifican riesgos.

## Matriz completa

Incluye título/ID, categoría, estado, probabilidad e impacto iniciales y residuales, puntuaciones/niveles informativos, responsable y propietario nominal/ID guardados, plazo, fecha de eficacia, aprobación/fecha y referencia documental. Los planes, oportunidad, descripción, eficacia y notas completos se consultan en la ficha individual.

Sin recorte de cinco, 80 o 500 filas. Orden por puntuación inicial válida descendente, título e ID; las valoraciones no evaluables quedan al final. No hay filtro por estado: retirar un riesgo no elimina su registro del informe. Una matriz vacía se identifica expresamente y no acredita que el laboratorio carezca de riesgos.

Ejemplo: conservar el registro completo para una revisión de calidad, incluyendo un riesgo retirado tras sustituir un equipo, sin que la impresión lo reactive ni acepte los riesgos restantes.

## Ficha individual

Conserva los campos funcionales del registro:

- Identificación, descripción, categoría, estado, alta y última actualización guardadas.
- Responsable en texto, nombre de propietario guardado e ID de propietario, por separado. No se sustituye un nombre por otro ni se consulta su expediente de Personal para reconstruir una identidad histórica.
- Valoraciones inicial y residual, con componentes y cálculo informativo.
- Mitigación, oportunidad de mejora y plan de acción, sin sustituir un plan por el otro.
- Plazo, texto/fecha de eficacia, nombre/fecha/notas de aprobación.
- Referencia documental, con metadatos únicamente si están autorizados.

Ausencias: `No consta`; fechas sin informar no se presentan como `01/01/0001`. Los nombres/ID y estados son datos declarados, no nuevas firmas verificadas. La existencia de eficacia en texto o del estado `ACCEPTED`/`MITIGATED` no prueba por sí misma ejecución de medidas, eficacia favorable, aceptación formal vigente o verificación independiente. La aprobación guardada no fija una versión inmutable ni la exportación verifica ediciones posteriores.

Ejemplo: un riesgo de fallo del citómetro puede tener probabilidad 4 e impacto 5 (puntuación informativa 20), y residual 2 por 2 (puntuación 4). El documento conserva ambos y los planes registrados. El residual bajo no equivale a que esas medidas estén comprobadas o a que el responsable haya aceptado formalmente el riesgo.

## Criterios actuales, origen y cálculos

Ambos PDF incluyen los criterios utilizados en la consulta. **No se presentan como los criterios históricos de la valoración o aprobación**, porque el modelo actual no vincula una versión de matriz a cada riesgo.

La puntuación informativa es probabilidad por impacto. Solo se calcula con dos valores definidos entre 1 y 5. Un valor fuera de la escala, un componente residual ausente o una valoración parcial se indican como no evaluables: no se convierten en cero ni se completan automáticamente.

Se imprimen los valores guardados de `Improvement.RiskMatrix.LowMax`, `MediumMax`, `HighMax` y los umbrales efectivos tras la misma normalización que utiliza actualmente la lectura de la pantalla:

1. Bajo, limitado entre 1 y 24.
2. Medio, al menos bajo + 1 y limitado entre 2 y 25.
3. Alto, al menos medio + 1 y limitado entre 3 y 25.

Cada clave ausente o no interpretable se identifica y muestra el defecto utilizado (5, 11 o 15 respectivamente). No se escribe ese defecto en la base al imprimir. Los textos de probabilidad, impacto y aceptación residual se distinguen como **guardados actuales** o **por defecto**; un texto guardado vacío se conserva como vacío, no se sustituye en silencio por otro criterio.

Con umbrales coherentes: bajo hasta LowMax, medio hasta MediumMax, alto hasta HighMax, crítico por encima de HighMax. Si la normalización deja umbrales no estrictamente crecientes, el PDF conserva los valores pero **no asigna niveles**. La pantalla anterior puede seguir mostrando etiquetas con su lógica previa; revise la configuración con el administrador. Esta fase no modifica el guardado/normalización de matriz ni corrige automáticamente una configuración incoherente.

Los criterios de aceptación residual se imprimen como texto de criterio, no como una decisión automática aplicable a todos los riesgos. Los niveles calculados con la matriz actual pueden diferir de los utilizados en una decisión antigua: la copia lo advierte y no reinterpreta esa aprobación retroactivamente.

## Evidencia documental y privacidad

El ID de evidencia pertenece al registro de riesgo y se conserva. Para consultar/imprimir código, título, estado y papelera actuales del documento, el emisor debe disponer además de lectura e impresión vigentes de **Documents**. Sin esos permisos se omiten metadatos y no se consulta existencia/contenido. Si falta la referencia se indica; si no se localiza con permiso, no se sustituye ni se infiere eliminación.

Un documento obsoleto o en papelera se identifica sin reactivarlo. La referencia es al catálogo actual, no a una versión histórica: no se lee el archivo, verifica su firma ni fusionan anexos. La revocación de Documents durante la generación bloquea la entrega si el PDF incorpora sus metadatos.

Los textos pueden contener datos personales o clínicos. El acceso continúa siendo por módulo, no por expediente de riesgo; revise destinatarios, finalidad, descargas, retención y destrucción. El PDF no está cifrado, firmado digitalmente ni archivado automáticamente como una copia inmutable. No incluye auditoría global ni datos de otros riesgos dentro de la ficha individual.

## Trazabilidad de la descarga y alcance de la entrega

Antes de devolver bytes debe guardarse el evento HMAC `EXPORT_RISK_PDF`, con emisor, emisión, origen, captura y huellas SHA-256 de instantánea/PDF final. Un fallo de auditoría o una revocación de permisos impide la entrega. Se mantienen los controles existentes de descarga de HTML/Word antiguos; sus archivos no se eliminan ni se verifican retroactivamente como PDF controlados.

Esta fase actualiza los informes: no acepta, mitiga, retira, cierra o aprueba riesgos ni cambia los formularios/circuitos de edición y decisión. Pendientes validación institucional de escalas, criterios y modelos, versionado histórico de criterios ligado a las valoraciones, circuito de aprobación/versionado y custodia definitiva. La carga y exportación son completas en memoria: no hay nueva paginación de servidor ni trabajos de grandes exportaciones en segundo plano.

Las pruebas se realizan en SQLite aislado, sin riesgos/documentos ficticios en la base real. Resultados finales, revisión visual y comprobaciones de base/arranque en `ACTUALIZACION_PNT_GEN.md`.
