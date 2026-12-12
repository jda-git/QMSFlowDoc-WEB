# PDF de revisión por dirección

Actualización: 28/10/2026. Plantilla interna `QMS-RD`, modelo de consulta 1.0. No sustituye el acta institucional aprobada, su circuito de firma/custodia o la validación del laboratorio frente a sus PNT, ni certifica conformidad ISO 15189.

## Dónde se utiliza

En **Mejora Continua**, ruta `/improvement`, pestaña **Revisión dirección**:

- **PDF del listado de revisiones** descarga todas las revisiones guardadas.
- **Acta PDF** en una fila descarga la revisión individual completa.

La nueva salida es PDF real, descargado directamente desde memoria. Ya no se generan nuevos HTML/Word para este informe. Los archivos antiguos no se borran ni se convierten automáticamente; conservan su control de descarga de exports históricos.

Se requiere cuenta activa/no bloqueada, lectura e impresión vigentes de **Quality**. Los roles se resuelven desde la base y se revalidan antes de entregar bytes. La aparición del botón no sustituye ese control. La copia consulta de nuevo los datos guardados, no las modificaciones del formulario que todavía no se hayan guardado ni una copia antigua de la tabla.

## Listado de revisiones

Orden por fecha registrada descendente e ID, sin límite de filas ni exclusión por aprobación/seguimiento. Incluye ID, fecha, participantes declarados, resumen, responsable y plazo de acciones, existencia de texto de seguimiento (sin llamarlo cierre), aprobación almacenada y referencia del acta.

Agenda, entradas, decisiones, oportunidades, acciones, eficacia y notas completas se conservan en el acta individual. Una lista vacía se identifica expresamente y no acredita que el laboratorio haya cumplido la periodicidad o cobertura de sus revisiones.

Ejemplo: imprimir el índice de revisiones registradas para preparar una auditoría. El listado no verifica la asistencia de cada participante ni que las reuniones se celebraran realmente.

## Contenido del acta individual

Se imprimen todos los campos funcionales disponibles en `ManagementReview`:

1. ID, fecha, participantes y agenda guardados.
2. Entradas: seguimiento de acciones anteriores, cambios que afectan al SGC, necesidades de recursos, revisión de indicadores de calidad y desempeño de proveedores externos.
3. Salidas: resumen, decisiones/conclusiones y oportunidades de mejora.
4. Acciones acordadas, responsable, plazo y texto de seguimiento/revisión de eficacia.
5. Nombre, fecha y notas de aprobación, y referencia documental del acta.

Los campos que no constan se identifican; una fecha sin informar no se imprime como `01/01/0001`. Las fechas de origen se conservan sin conversión ni zona inferida; la captura/emisión se identifica en UTC. Los participantes, responsables y aprobador son textos guardados: no se convierten en firmas, identidades autenticadas o acreditación de asistencia.

Ejemplo: una revisión recoge necesidad de formación, reasignación de recursos, el resultado de revisar indicadores y el plan acordado. El PDF conserva estos textos y su responsable/plazo aunque el estado actual de los indicadores o del personal haya cambiado desde la reunión.

## No se incorpora el panel actual como evidencia histórica

La exportación no consulta indicadores, riesgos, auditorías, proveedores ni otros datos primarios para rellenar las entradas del acta. Tampoco copia las cifras actuales del panel de Mejora Continua ni reconstruye una situación pasada. Solo imprime lo que está guardado en esa revisión.

El botón ya existente que permite usar entradas ISO en la agenda pertenece al circuito de edición: revise y guarde el contenido que corresponda antes de imprimir. El PDF no lo ejecuta ni verifica automáticamente la exactitud de los datos que se hayan pegado o redactado en el acta.

Ejemplo: si una revisión de octubre guarda un análisis de indicadores de septiembre, una descarga posterior no sustituye ese texto por los resultados de diciembre. No debe confundirse esa conservación del texto con una validación de su fuente primaria o integridad histórica.

## Acciones, eficacia y aprobación: límites del modelo

`Actions` es texto libre y el modelo no contiene una lista de acciones individualizadas con sus estados, fechas de cierre o fechas/actores específicos de verificación de eficacia. La copia no inventa esos campos ni asigna un cierre a partir de un texto no vacío.

Un texto de eficacia no acredita por sí mismo ejecución, resultado favorable, verificación independiente o cierre formal. La fecha de aprobación del acta no se presenta como fecha de cierre de sus acciones. El nombre/fecha/notas de aprobación son los almacenados, no una nueva firma digital ni una aprobación efectuada al exportar.

El modelo no fija una versión inmutable de todos los datos aprobada en esa fecha y el PDF no comprueba si se han editado después. Validar ese circuito y, si procede, estructurar/versionar las acciones y aprobaciones sigue pendiente fuera de esta fase. La visualización/edición/aprobación anterior de la pantalla no se reescribe con esta entrega.

## Referencia al documento del acta

El ID de documento pertenece a la revisión y se conserva. Para consultar e imprimir código, título, estado y papelera actuales hace falta además lectura e impresión vigentes de **Documents**. Sin ambos se omiten metadatos sin consultar existencia o contenido. Si no hay referencia o no se localiza con permiso, se indica sin sustituirla ni inferir eliminación.

Un documento obsoleto o en papelera se identifica sin reactivarlo. La referencia es al catálogo actual, no a una versión histórica ligada a la reunión: no se abre el archivo, verifica su firma ni fusiona su contenido con la copia generada. Si se revoca Documents durante la generación y la copia incluye metadatos de ese catálogo, no se entrega el archivo.

Ejemplo: vincular el documento institucional del acta para facilitar su localización. Que el documento figure como aprobado no convierte automáticamente todos los textos actuales de la revisión en una versión firmada de ese archivo.

## Trazabilidad, permisos y custodia

La lectura se captura en una instantánea transaccional sin modificar el origen. Antes de devolver bytes se vuelven a comprobar permisos/cuenta y se guarda el evento HMAC `EXPORT_MANAGEMENT_REVIEW_PDF`, con emisor, emisión, origen, captura y huellas SHA-256 de instantánea/PDF final. Fallo de auditoría, bloqueo de cuenta o revocación de permisos necesarios impiden la descarga.

No se incluye auditoría global en el PDF ni información de otras revisiones dentro del acta individual. El acceso sigue siendo por módulo, no por expediente. Los textos pueden contener datos personales o clínicos: valide destinatarios, finalidad, almacenamiento, retención y destrucción. El PDF no está cifrado, firmado digitalmente ni archivado automáticamente como copia inmutable.

El listado y las actas se cargan/exportan completos en memoria, sin recorte fijo de 500 registros. No se añaden paginación de servidor ni trabajos en segundo plano para grandes volúmenes. Los códigos `QMS-RD` son internos y no se adjudican códigos REG de los PNT sin validación institucional.

## Verificación y pendientes

Pruebas de permisos, conservación de origen, fallo/revocación, todos los campos, no incorporación de datos vivos, referencias, ausencias, textos largos y más de 500 revisiones, con SQLite aislado. No se crean revisiones, participantes o documentos ficticios en la base real. Resultados finales, revisión visual y comparación de base/arranque en `ACTUALIZACION_PNT_GEN.md`.

Pendientes: validación institucional de contenidos/periodicidad y modelos, circuito de edición/aprobación/versionado, seguimiento estructurado de acciones si se requiere, fuentes primarias de las entradas y custodia definitiva. Imprimir no celebra, aprueba, cierra ni altera una revisión o sus decisiones.
