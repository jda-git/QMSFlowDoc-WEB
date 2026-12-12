# Participación y evaluabilidad de las rondas EQA

Versión técnica 1.0-evaluabilidad-rondas, 30/10/2026. Registro local para conciliar A de I-05, no aprobación institucional de IND-CIT-EVAL-001 ni autorización clínica.

## Acceso y propósito

EQA/PEEC → Participación y evaluabilidad, ruta /eqa/round-reviews. También desde el componente A del inventario I-05. No duplica el menú lateral ni sustituye la ficha original de la ronda.

Cada ronda puede tener un expediente con borradores, aprobaciones y retiradas administrativas conservados. La decisión es independiente del resultado: no participación no equivale a no evaluable, y ninguna de ellas se transforma en satisfactoria. Las causas ofrecidas son operativas genéricas, con Otra y justificación libre; no son un catálogo normativo ya aprobado.

## Consulta por recepción

Seleccione el año de RECEPCIÓN real. Year se muestra solo como referencia y no asigna la cohorte. La tabla incluye, además, todas las rondas sin fecha real, cualquiera que sea su Year, para permitir conciliarlas. Una ronda Year 2025 recibida en junio de 2026 pertenece a recepciones 2026. Una ronda sin fecha no se convierte en recibida porque tenga Year 2026.

Se muestran aparte recepciones futuras, fechas ausentes, no recepción justificada y papelera/padres ausentes. El administrador puede consultar e imprimir historia archivada, pero no editar una ronda en papelera desde este registro.

La consulta usa datos y estado de fuentes actuales, con corte local Europe/Madrid y captura UTC; no reconstruye la situación al 31 de diciembre de otro año.

## Registrar y aprobar

1. Pulse Ver registro. Consulte estado, resultado, fechas y revisión previa de la ronda.
2. Verifique si se participó. La ausencia de RealSubmissionDate no es prueba de no participación. Si se participó sin fecha registrada, aporte evidencia primaria y valore regularizar el origen.
3. Clasifique la recepción como evaluable o no evaluable. Documente criterios y evaluación, no solo una etiqueta.
4. Para no participación, introduzca causa y justificación separadas de las de no evaluabilidad. Registre seguimiento/referencia NC-CAPA o una valoración de por qué no se precisan medidas. No se crea una CAPA automáticamente.
5. Seleccione evidencia del Gestor Documental fijada a una versión actual, aprobada y en vigor: informe EQA, comunicación del proveedor o expediente de incidencia/evaluación, por ejemplo. Puede ser un PDF aprobado y custodiado allí.
6. Confirme haber contrastado evidencia y coherencia; guarde borrador con motivo. El guardado no aprueba, no cambia la ronda y no reemplaza una revisión anterior.
7. Revise el borrador guardado y confirme con su contraseña actual y motivo/conclusión de aprobación. Los cambios sin guardar bloquean el botón. Si la ronda cambió desde el guardado, deberá contrastarla y guardar otra revisión antes de aprobar.
8. Una nueva aprobación sustituye la anterior para la consulta actual, sin borrarla. Si cambian resultado, fechas relevantes, identidad/criterios de programa o evidencia fijada, la revisión anterior deja de aplicarse al cálculo, pero permanece visible con sus fuentes originales.

## Restricciones para no ocultar resultados

- Un resultado SATISFACTORY, ACCEPTABLE, ACCEPTABLE_WITH_OBSERVATIONS o UNSATISFACTORY no puede excluirse como no evaluable desde esta pantalla. Investigue y, si realmente hay un error de origen, regularice el circuito primario con evidencia y auditoría, sin reescribir esta historia.
- La no evaluabilidad requiere conclusión NOT_EVALUABLE o cancelación documentada en la ronda original, además de causa, justificación y evidencia. No se deriva de un comentario.
- No participación contradice una fecha de envío real o una conclusión satisfactoria: se bloquea hasta investigar la fuente.
- Una no participación que el proveedor evalúa como UNSATISFACTORY puede seguir siendo EVALUABLE: queda en el denominador y como no satisfactoria, conservando la causa y seguimiento.
- Una recepción futura no puede aprobarse antes de ocurrir. Los resultados pendientes/incoherentes no se convierten en fallos.

## Rondas sin recepción

Regularice la fecha real si el material se recibió: no la invente ni la deduzca de Year, fecha de informe o evaluación. Si realmente nunca se recibió, puede revisar no participación por material no recibido, manteniendo evaluabilidad Sin clasificación de recepción. Para cancelación del proveedor sin recepción se exige también estado CANCELLED y causa de cancelación. Estas decisiones necesitan evidencia y seguimiento.

Una no recepción justificada queda fuera de todas las cohortes recibidas, no como no evaluable/satisfactoria del año. Si existe resultado evaluado sin recepción, esa excepción no permite ocultarlo: debe resolverse la fecha/fuente. Si después se añade una recepción, la revisión de no recepción deja de ser aplicable y se requiere nueva valoración.

## Recuento local

Denominador local: recibidas del año clasificadas EVALUABLE con revisión actual. Se conservan en el denominador aunque aún falte evaluación.

Numerador local: las anteriores con estado/evaluación computables y una de las tres categorías satisfactorias confirmadas por el laboratorio. Se conserva la conclusión original. UNSATISFACTORY computables y no participación son recuentos separados; no evaluables justificadas no cuentan como satisfactorias.

El porcentaje solo se muestra cuando todas las recibidas tienen revisión aplicable, todas las evaluables tienen resultado computable, no quedan recepciones ausentes sin resolver ni recibidas en papelera/padre ausente o archivadas sin fecha, y el denominador es distinto de cero. Si falta cualquiera: No calculable. Se evita tanto tratar pendientes como fallos como ocultarlos para obtener un porcentaje favorable.

El bloqueo por fechas ausentes es global porque no pueden adscribirse con certeza a un año. La tabla permite verlas todas para conciliarlas. La papelera no se usa para mejorar el resultado: debe restaurarse o resolverse en el circuito primario aplicable.

No demuestra que todas las rondas del laboratorio estén registradas ni que la programación/proveedor sean completos. No cierra I-05 institucional, no activa metas y no combina A con cobertura B. El resumen operativo antiguo y la proporción observada del inventario mantienen su alcance y no aplican estas decisiones automáticamente.

## Historia, permisos y PDF

Lectura: EQA, Calidad y Documentos. No exige acceso a Métodos. Guardado: edición EQA; aprobación: edición y aprobación EQA más contraseña. No se impone una segunda persona distinta automáticamente. Retirada por error: administrador actual, contraseña y motivo; conserva todo y no reactiva una aprobación anterior. Los permisos y estado de cuenta se consultan de nuevo.

Las entradas son inmutables en persistencia y se contrastan con auditoría HMAC de clave externa. La manipulación o desaparición de entradas impide consultar/exportar como válido. La aprobación contrasta los bytes de evidencia contra su huella; las consultas posteriores verifican metadatos, no todos los bytes externos continuamente. Se conserva la versión original para trazabilidad.

PDF por ronda: emisor, centro, fechas y resultado de origen, revisión aplicable, decisión aprobada y borrador si existe, causas, evaluación, seguimiento e historia íntegra. Las aprobaciones previas muestran el resultado y fechas fijados originalmente, no se sustituyen por los actuales. Identifica código/versión documental y huellas. Los bytes finales se auditan antes de entregar; revocación de permisos, cambio de expediente o fallo de auditoría bloquean la entrega. No es firma digital, PDF cifrado ni custodia definitiva.

## Ejemplos

- Participó, resultado ACCEPTABLE_WITH_OBSERVATIONS y evaluación computable: revisión EVALUABLE, causa no participación No procede, causa no evaluabilidad No procede; referencia al informe evaluado. Cuenta satisfactoria si la revisión sigue aplicable.
- Material recibido pero sin participación por avería, con penalización UNSATISFACTORY del proveedor: No participó, causa técnica y seguimiento; EVALUABLE si corresponde según criterios contrastados. No se excluye para mejorar la tasa.
- Material recibido no apto, con NOT_EVALUABLE de origen: participación según lo sucedido, no evaluable con causa material y justificación, referencia al informe/comunicación y valoración de seguimiento. Se muestra aparte.
- Material nunca recibido: No participó, material no recibido, Sin clasificación de recepción y evidencia del proveedor; no pertenece a un año de recepción por el mero Year.
