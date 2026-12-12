# PDF de auditorías internas

Actualización: 28/10/2026. Plantillas internas `QMS-AI`, modelo de consulta 1.0. Se trata del programa, los expedientes y los hallazgos de **auditorías internas del laboratorio**, distintos del registro de eventos del sistema situado en `/audit`.

## Ubicación y permisos

Entre en **Mejora Continua**, ruta `/improvement`, pestaña de auditorías internas:

- **PDF del programa seleccionado**: programa de un año guardado o de todos los años.
- **Expediente PDF** en una auditoría: planificación, ejecución/informe, aprobación guardada y todos sus hallazgos estructurados.
- **Hallazgo PDF**: ficha de un hallazgo específico, con contexto mínimo de su auditoría.

En **Control ISO**, el botón de programa PDF indica el año seleccionado o `Todos los años`, y utiliza esa misma selección. No genera un nuevo HTML/Word; el PDF se prepara en memoria y se descarga directamente. Los archivos antiguos no se borran ni convierten en esta fase y conservan el control de descarga existente para exports históricos.

Se requiere una cuenta activa y no bloqueada con lectura e impresión vigentes de **Quality**. No se requiere lectura del registro global Audit, que no se incorpora al informe. Los roles se resuelven desde la base, no de una etiqueta conservada en un circuito antiguo. La autorización se comprueba de nuevo antes de entregar bytes; no basta que el botón aparezca en pantalla.

## Selección del año de programa

El selector utiliza **ProgramYear guardado**, no el año de la fecha programada. La tabla de auditorías y la de hallazgos quedan limitadas a las auditorías de ese programa. La selección no modifica el año del formulario de alta, la fecha programada ni el destino de un hallazgo que se esté editando: si un registro guardado no coincide con el filtro, cambie a su año o a Todos.

Ejemplo: una auditoría del programa 2026 puede estar programada el 05/01/2027. Al escoger 2026 se incluye, y el PDF conserva las dos fechas/años y advierte su diferencia. No la reasigna automáticamente al programa 2027.

`Todos los años` incluye canceladas y años no informados/atípicos (por ejemplo, 0). No se sustituyen por el año actual o el de la fecha. El selector anual ofrece los años guardados entre 1 y 9999; para registros con año atípico utilice Todos y su expediente individual.

La descarga consulta de nuevo la base en una instantánea consistente. Puede incorporar cambios posteriores a la última carga de las tablas. No imprime cambios del formulario que aún no se hayan guardado.

## Programa PDF

Incluye selección/recuento, ID, título, año de programa, fecha programada, estado, alcance, objetivos, criterios, auditor líder, equipo, independencia declarada, finalización, aprobación guardada, referencia del informe y número de hallazgos estructurados de cada auditoría.

Orden por año de programa, fecha programada e ID; sin límite de filas. No se excluyen canceladas. El detalle de checklist, informe, conclusiones, seguimiento, notas y hallazgos se consulta en el expediente. Una selección vacía no acredita que se haya evaluado toda la necesidad de auditorías o la cobertura anual.

## Expediente completo de una auditoría

Conserva los campos funcionales de `AuditPlan`:

- Identificación, año/fecha, estado, alcance, objetivos y criterios.
- Auditor líder, equipo y declaración de independencia, como textos guardados. No se verifican automáticamente competencia, identidad o independencia efectiva.
- Contenido del checklist/puntos verificados. El campo llamado `ChecklistJson` se imprime tal como consta: JSON o texto libre, sin ejecución, validación de esquema ni confirmación de que se hayan realizado sus puntos.
- Resumen/informe, conclusiones, acciones de seguimiento y fecha de finalización.
- Nombre, fecha y notas de aprobación, y referencia documental del informe.
- Todos los hallazgos estructurados vinculados, sin recorte de filas.

Los campos de aprobación no son una nueva firma digital, no fijan una versión inmutable del expediente y no demuestran que no haya habido cambios posteriores. El estado `COMPLETED`, una fecha o el contenido no vacío del checklist no prueban por sí solos ejecución o conformidad de todos sus puntos.

Ejemplo: imprimir una auditoría completada para revisar alcance, criterios, checklist, conclusiones y seguimiento conservados. Un elemento JSON con valor `false` se conserva así; el PDF no lo convierte en comprobado por el hecho de que el expediente tenga estado completado.

## Hallazgos y referencias a NC

Cada hallazgo incluye ID, auditoría de origen, tipo, requisito ISO referenciado, descripción, responsable, plazo, texto de eficacia, ID de NC referenciada y evidencia documental. El requisito ISO es texto declarado; la exportación no valida su interpretación ni la adecuación del hallazgo a la norma.

Los hallazgos se presentan por tipo guardado, plazo e ID, no por una fecha de alta inexistente. El modelo actual no tiene estado de cierre, fecha de alta, fecha/actor específico de cierre/verificación ni eliminación lógica. No se inventan esos datos ni se reconstruyen hallazgos que se hayan eliminado físicamente. Una revisión de eficacia en texto no acredita cierre formal o resultado favorable.

Para un hallazgo clasificado como NC menor/mayor sin referencia, se indica que falta el vínculo; no se crea una NC al imprimir. Si hay un ID, se presenta solo como referencia: **no se consulta existencia, contenido, estado o cierre de la NC**. El PDF no afirma `NC creada` o `resuelta` únicamente porque el campo contenga un ID.

La ficha individual minimiza el contexto: ID, año, fecha y estado de la auditoría de origen. No incorpora título/alcance, checklist, informe, documento del padre ni hallazgos hermanos. El servidor exige que el hallazgo pertenezca a la auditoría solicitada, incluso si se invoca el servicio con un ID distinto al mostrado en la pantalla.

Ejemplo: remitir la ficha de un hallazgo a su responsable, sin adjuntar todo el expediente ni los hallazgos de otros procesos. Revise igualmente los datos sensibles que el propio texto del hallazgo pueda contener.

## Evidencia documental

El ID de referencia se conserva como dato del registro. Para imprimir código, título, estado y papelera actuales se requiere además lectura e impresión vigentes de **Documents**. Sin esos permisos se omiten metadatos y no se consulta existencia/contenido.

- El programa consulta metadatos de los informes de sus auditorías, no de evidencias de hallazgos que no imprime.
- El expediente puede incorporar los metadatos autorizados del informe y de sus hallazgos.
- La ficha individual solo los de la evidencia del hallazgo, no del informe del padre.

Una referencia ausente o no localizada se indica, sin sustituirla ni inferir eliminación. Un documento obsoleto/papelera se identifica sin reactivarlo. Son datos actuales del catálogo, no una versión histórica fijada al expediente. No se abre el archivo, comprueba su firma ni fusionan anexos. Si se revoca Documents durante la generación y el PDF contiene sus metadatos, se bloquea la entrega.

## Trazabilidad y custodia

La copia identifica centro, emisor actual, captura UTC, emisión, modelo, páginas y huellas. Los nombres registrados en el expediente/hallazgo siguen siendo los guardados, no se sustituyen por el emisor. Fechas de origen sin conversión ni zona inferida; ausencias y fechas sin informar explícitas.

Antes de devolver bytes se guarda el evento HMAC `EXPORT_INTERNAL_AUDIT_PDF`, con tipo, origen/año/ámbito, emisión, captura y huellas SHA-256 de instantánea y archivo final. Un fallo al guardar auditoría, una cuenta bloqueada o una revocación de los permisos necesarios impiden la descarga. La impresión no cambia estados, aprobaciones, hallazgos ni NC.

El acceso sigue siendo por módulo, no por expediente. Los PDF contienen datos legibles y no están cifrados, firmados digitalmente ni archivados automáticamente como copias inmutables. Valide destinatarios, finalidad, almacenamiento, retención y destrucción de los textos que contengan información personal o clínica.

## Límites de esta fase

Se actualizan selección y exportaciones, no el circuito de edición, aprobación, independencia de auditores, finalización o creación de NC. Tampoco se amplía el modelo de seguimiento de hallazgos ni se validan los PNT, la cobertura/periodicidad o la ejecución real de auditorías. Sigue siendo necesaria la validación institucional del circuito y de las plantillas y, cuando corresponda, el versionado histórico y la custodia definitiva.

La carga/exportación se realiza en memoria y sin omisiones por un recorte fijo de filas; no se añaden paginación de servidor ni trabajos en segundo plano para volúmenes grandes. No se declara conformidad ISO 15189 automática. Las pruebas utilizan SQLite aislado, sin planes, hallazgos o documentos ficticios en la base real; resultados y comparación de base/arranque en `ACTUALIZACION_PNT_GEN.md`.
