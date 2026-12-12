# Exportación PDF de quejas y reclamaciones

Actualización: 28/10/2026. Plantilla interna de consulta 1.0. El laboratorio debe validar contenido, modelo, permisos y custodia frente a sus PNT; la exportación no certifica conformidad ISO 15189.

## Ubicación y permisos

Abra **No Conformidades**, ruta `/quality`, y seleccione la pestaña **Quejas y Reclamaciones**. Los botones requieren lectura e impresión vigentes del módulo **Quality**, con una cuenta activa y no bloqueada. No se añaden nuevas rutas ni permisos; no se modifica el circuito de validación, investigación, resolución, cierre o eliminación de la queja.

### Listado filtrado

1. Escriba la búsqueda en **Buscar quejas**. Se buscan coincidencias en fuente/reclamante y descripción, sin distinguir mayúsculas/minúsculas, igual que en la pantalla.
2. Pulse **PDF del listado de quejas filtrado**.
3. Se descarga un PDF con ID, fecha, fuente/reclamante, categoría, estado y descripción de los registros seleccionados. Se excluye papelera, sin límite de filas; orden por fecha descendente e ID como desempate.

La consulta se realiza de nuevo en la base, no sobre una copia antigua de la tabla del navegador. Puede incorporar cambios guardados por otros usuarios desde la carga de la pantalla. El listado contiene texto sensible: no es un resumen anonimizado.

Ejemplo: buscar `citometría` para revisar las quejas cuya descripción o fuente utilice ese término. Esto no acredita que todas las quejas de ese ámbito estén clasificadas con esa palabra.

### Expediente completo

1. Abra la queja desde su fila o botón de detalle.
2. Pulse **PDF del expediente de queja**.

Incluye los campos disponibles en la base:

- Identificación, fecha, fuente, tipo de reclamante, categoría, estado y fundamentación declarada.
- Fecha y método de recepción e impacto clínico declarado.
- Referencia a NC como ID, sin consultar ni añadir la NC ni su auditoría.
- Descripción, resultado de investigación, medida correctiva en texto libre y evidencia/comunicación de resolución registrada.
- Fecha, verificador declarado en texto libre y notas de eficacia.
- Cierre, actor de cierre y datos de papelera/eliminación lógica, si constan.
- Todas las acciones estructuradas actualmente almacenadas para esa queja, incluidos todos sus estados, sin recorte de filas.

La medida correctiva en texto libre y las acciones estructuradas son campos distintos. La ausencia de acciones estructuradas se indica expresamente; no implica que el campo de medida correctiva esté vacío o que no se hayan tomado medidas fuera de QMS.

Los nombres resueltos desde cuentas se identifican como actuales, no históricos. El verificador de eficacia de la queja es texto libre: no se presenta como una identidad autenticada ni se presume independencia. Las referencias a correos, archivos u otros documentos no se abren, comprueban ni fusionan; un texto de comunicación no prueba por sí mismo su envío o recepción.

Ejemplo: imprimir un expediente cerrado por demora de respuesta para revisar la investigación, comunicación y seguimiento conservados, sin que la impresión vuelva a cerrar ni aprobar el caso.

### Ficha individual de una acción

Si la queja contiene acciones estructuradas, el detalle muestra **Ficha PDF de una acción estructurada**. Seleccione expresamente una y pulse **Descargar acción**.

La ficha contiene ID, queja de origen, tipo, descripción, estado, responsable, vencimiento y fecha de finalización. El contexto del padre es mínimo: ID, fecha, estado y papelera. No incluye el reclamante, descripción completa, investigación ni acciones hermanas. El servidor comprueba que la acción pertenece a la queja solicitada; cambiar o cerrar la queja limpia la selección.

El modelo de acción no guarda fecha de alta, identidad/fecha específica de verificación, ejecutor ni eliminación lógica. El estado `VERIFIED` no permite inventar esos datos; el responsable asignado no se presenta como ejecutor o verificador. No se reconstruyen acciones que se hayan eliminado físicamente. Los códigos internos de estado se conservan para contrastarlos con el origen.

## Auditoría, conservación y límites

El expediente o la ficha individual solo incluyen extracto de auditoría si el emisor dispone además de lectura e impresión vigentes de **Audit**. En caso contrario, se omite con una nota, sin consultar el historial para imprimirlo ni revelar su recuento. El listado general no incluye auditoría.

El extracto solo reúne eventos `Complaint` de la queja y `ComplaintAction` de sus acciones; en la ficha individual únicamente los de la acción seleccionada. Incluye los eventos disponibles sin recorte de 80 filas, en orden por fecha e ID, sin instantáneas JSON antes/después, contenido de NC relacionadas ni auditoría global. No reconstruye ni verifica la secuencia criptográfica. Los nombres de evento se muestran tal como se registraron, no como nuevas firmas verificadas. La exportación actual se audita después de capturar la instantánea y no está dentro de ella.

Los permisos, roles y situación de cuenta se comprueban antes de la consulta y de nuevo después de generar el PDF. Si se revoca Quality o, cuando corresponde, Audit, no se entrega el archivo. Debe guardarse el evento HMAC `EXPORT_COMPLAINT_PDF` antes de devolver los bytes; un fallo impide la entrega. El evento identifica modelo, origen, filtros, emisión y huellas SHA-256 de la instantánea y del PDF final.

Se conserva el acceso por módulo existente, no se crean ACL por expediente. El PDF contiene datos legibles, sin cifrado ni firma digital, y no se archiva automáticamente como copia inmutable. Valide quién imprime, con qué finalidad, dónde se almacena y cómo se controla su retención/destrucción. Evite incluir datos identificativos de pacientes que no sean necesarios.

Las fechas se muestran como están almacenadas, sin inferir zona; la emisión se etiqueta UTC. Ausencias y fechas sin informar se explicitan. Los indicadores booleanos/estados pueden proceder de valores por defecto y no constituyen una revisión nueva. Imprimir no valida, resuelve, cierra ni verifica la queja. Los códigos `QMS-QUEJA-*` son internos y no sustituyen códigos REG aprobados por el centro.

La vista de historial previa de la pantalla y los formularios de edición mantienen su implementación: esta fase no amplía sus campos, no revisa sus controles de acceso ni introduce un nuevo circuito de verificación independiente. Que un campo exista y pueda imprimirse no significa que el formulario actual permita editarlo.

## Verificación de la entrega

Las pruebas de permisos, ámbito, privacidad de fichas individuales, fallos de auditoría, conservación de origen, filtros, ausencias, papelera, historia extensa y textos largos se ejecutan en SQLite aislado. No se crean quejas, acciones o usuarios ficticios en la base real. Los resultados finales, revisión visual y comparación de base/arranque se documentan en `ACTUALIZACION_PNT_GEN.md`.

No requiere cambios de esquema ni migraciones. Pendientes fuera de este bloque: edición estructurada de los campos que aún no ofrece el formulario, trazabilidad específica de ejecución/verificación de acciones, custodia inmutable y validación institucional del circuito y modelo.
