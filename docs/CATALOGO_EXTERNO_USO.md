# Catálogo controlado de documentos externos

## Ubicación y finalidad

En **Gestor Documental → Catálogo de documentos externos**, ruta `/documents/external`. Es la sección externa de IND-CIT-001 dentro del catálogo de QMS, no otro registro independiente. Las consultas de vigencia, cambios, impacto, designaciones y cierres se documentan en el flujo equivalente REG-CIT-GEN-006-02.

Identifica normas, criterios de acreditación, guías, instrucciones de fabricantes, protocolos y documentación corporativa realmente utilizados por el laboratorio. Distingue la edición adoptada de una nueva edición detectada pendiente de evaluación. Una alerta o una URL disponible no aprueban por sí mismas su uso.

QMS conserva **metadatos, referencias de custodia y decisiones**, no reproduce automáticamente el documento externo ni descarga la URL. El centro comprueba legalidad, licencia, acceso, fuente oficial, archivo, edición y huella. No subir material protegido a un catálogo compartido si la licencia no lo permite ni introducir datos clínicos o de pacientes en estos formularios.

## Permisos

Permiso independiente **Catálogo externo: adopción, vigilancia e impacto (GEN-006)** (`ExternalDocuments`), además de lectura de Documentos.

- Leer: consultar fichas e historial. Por defecto Administración, Calidad, Dirección, Facultativos, Técnicos y Auditores.
- Crear/editar: preparar fichas/ediciones, por defecto Administración, Calidad, Dirección y Facultativos. Técnicos no editan por defecto.
- Aprobar: adoptar, confirmar consultas, designar propietario, retirar/anular y cerrar impacto; por defecto Administración, Calidad y Dirección. Se exige perfil activo en Personal y contraseña actual.
- Imprimir: PDF de ficha/historial e índice filtrado; requiere impresión en Catálogo externo y en Documentos.
- No existe borrado físico ni sobrescritura de decisiones cerradas.

Se comprueban cuenta, roles y permisos actuales en servidor. El laboratorio debe ajustar los decisores a personas competentes y autorizadas. La confirmación no equivale a firma digital cualificada. Adoptar una referencia externa no es aprobar como autor su contenido; el registrador puede ser quien confirme adopción si dispone de la autoridad exigida. Los PNT internos conservan su propio circuito de aprobación independiente.

## Alta y preparación

1. Pulsar **Nueva referencia externa** y asignar un código de catálogo, por ejemplo `EXT-CIT-001`. Es distinto del código del emisor.
2. Registrar emisor, código externo, título, edición/revisión exacta y fecha de emisión. Si el emisor no indica fecha, justificarlo; no inventarla. No se admite duplicar el mismo emisor/código en otra ficha.
3. Indicar fuente oficial HTTPS sin credenciales, ubicación autorizada de la copia, licencia y acceso. La dirección no se descarga ni se ejecuta desde el servidor. La ubicación puede referenciar un repositorio institucional o un documento del Gestor con código y versión si su custodia/licencia lo permiten; no se vuelve a subir el archivo aquí.
4. Indicar fecha real de consulta, propietario con perfil/cuenta activos, aplicabilidad/limitaciones y próxima comprobación. Debe ser futura y no superar un año desde la consulta. Revisar además ante alertas o cambios del emisor; QMS no los detecta automáticamente.
5. Seleccionar versiones actuales aprobadas de los documentos internos afectados. Se conservan código, título, edición, IDs, hash y datos de aprobación. Si no se vincula ninguno, justificar la ausencia y las referencias alternativas recuperables.
6. Evaluar impacto en PNT/paneles, validación/verificación e informes, formación/cartera, riesgos e implantación (actuaciones, responsables y fechas). Si no requiere cambios, justificarlo expresamente en los apartados correspondientes.
7. Referenciar la fuente custodiada: código, edición, repositorio, responsable/fecha de comprobación o custodia y SHA-256 del archivo. Estos campos pueden completarse después en el borrador, pero son obligatorios para adoptar. QMS no accede al repositorio ni valida firma o bytes externos.
8. Explicar el motivo y **Guardar preparación, no adoptar**.

El alta no modifica PNT internos ni convierte la fuente en operativa. La ficha permite ver sus datos, editar la preparación o exportar su PDF. Si una referencia interna quedó sustituida mientras se preparaba, puede quitarse explícitamente del borrador y elegir la versión aplicable; el histórico de fichas anteriores no se cambia.

## Adopción y nuevas ediciones

Abrir **Ver ficha**, comprobar fuente/licencia/aplicabilidad, evaluación y condiciones resueltas. Introducir justificación, marcar la declaración de preparación segura y confirmar con contraseña mediante **Adoptar esta edición**. Se registra fecha real y responsable; no hay adopción retrospectiva ni automática por fecha.

Una edición adoptada no se edita ni se vuelve a adoptar para cambiar su autoría/fecha. Para una edición externa distinta, pulsar **Preparar otra edición sin retirar adoptada**, indicar la nueva revisión exacta, fuente/evidencia y evaluación actualizadas. La anterior sigue adoptada mientras la nueva está en preparación. Una única preparación y una única edición adoptada por ficha; no se reutilizan etiquetas de ediciones anuladas.

Al adoptar la nueva, QMS sustituye ambas condiciones dentro de una transacción: solo una queda adoptada, conservando aprobación, definición, consultas y finalización de la anterior. No se retiran automáticamente PNT internos ni se realizan validaciones, formación o comunicaciones físicas.

No inventar una edición del fabricante para cambiar al responsable local. Utilizar la designación de propietario del apartado siguiente. Emisor/código son identidad de la ficha: una fuente realmente distinta necesita otra referencia, no reemplazar la identidad de un histórico. Una identidad errónea puede corregirse mientras solo exista la preparación inicial, con motivo e historial.

## Cambiar el propietario sin cambiar la fuente

En la edición adoptada, abrir **Designar otro propietario sin cambiar la edición externa**, seleccionar perfil/cuenta activos, explicar motivo y responsabilidades y referenciar evidencia institucional aprobada de la designación. Confirmar con contraseña y autoridad de aprobación.

La decisión conserva propietario anterior, nuevo propietario, motivo, evidencia, responsable y fecha real. No cambia la definición aprobada, edición externa, fuente, fecha de adopción, próxima comprobación ni alertas pendientes. El propietario efectivo aparece en ficha/PDF/índice. No es una consulta de vigencia. Permite resolver un propietario que quedó inactivo mediante otra autoridad actualmente competente/activa, sin reactivar ficticiamente al anterior ni fabricar otra edición.

## Consulta periódica, alerta y evaluación de impacto

Desde la ficha adoptada abrir **Registrar consulta de vigencia, alerta o actualización externa**. Introducir fecha real, fuente oficial efectivamente comprobada, revisión observada, conclusión, evaluación de impacto y evidencia de consulta. Marcar la comprobación personal y confirmar con contraseña.

Resultados disponibles:

- **Misma edición y fuente; vigente/aplicable comprobada**: exige la misma edición y SHA-256 de la fuente custodiada. Fija nueva comprobación futura, como máximo anual desde la consulta; no cambia definición, fuente o aprobación original. Si cambió el archivo o la revisión, no se certifica como sin cambios.
- **Alerta/cambio detectado**: exige plan de evaluación/implantación, responsable activo y plazo no pasado. Conserva la consulta y la edición observada sin adoptarla, sin renovar silenciosamente la próxima comprobación y sin retirar por sí misma la anterior. El responsable valora si debe suspender uso/actividad o activar contingencia ante riesgo; QMS no lo decide automáticamente.
- **Ya no aplicable**: deja constancia de la consulta e impacto y retira esa edición del uso del catálogo. No borra histórico ni retira automáticamente documentos internos.

Las referencias internas originales son históricas y no se enlazan silenciosamente a otra edición. Si después cambian PNT, paneles o métodos, documentar en la revisión las referencias/ediciones nuevas y actuaciones; la preparación de otra edición externa permite seleccionar los enlaces vigentes. La ficha advierte si las referencias iniciales ya no son actuales o tienen vigencia/revisión vencida. La consulta externa no sustituye la revisión, aprobación o validación del PNT interno.

## Seguimiento y cierre del impacto

Las ediciones actuales y preparaciones se muestran por defecto. Las históricas con alertas pendientes también continúan visibles aunque no se marque **Incluir todas las ediciones históricas**. Se avisa de próxima comprobación vencida, número de alertas pendientes y plazos de acciones vencidos. Una consulta posterior sin cambios no resuelve ni borra una alerta anterior.

Para cerrar una actualización, adoptar primero la edición evaluada con la misma etiqueta/huella observadas, o retirar la referencia del uso con decisión documentada. En la consulta pendiente pulsar **Preparar cierre de impacto**: explicar resolución, implantación/eficacia y referenciar evidencia aprobada; confirmar con contraseña. El servidor comprueba la adopción exacta o retirada real, conserva consulta/plan/plazo originales y añade fecha/autor/evidencia de cierre. No se sobrescribe un cierre anterior.

Los responsables ejecutan y evidencian comunicaciones, formación, validaciones, actualización de índice, cartera y retirada de copias. No se generan NC/CAPA ni notificaciones por correo/Telegram automáticamente. El centro debe establecer su vigilancia real y valorar retrasos y riesgos.

## Anulación, retirada y PDF

Una preparación errónea puede anularse con motivo y contraseña por una persona autorizada; la edición queda identificada y no se reutiliza su historia. Una adoptada puede retirarse justificando impacto, comunicación y referencia de evidencia. No hay borrado físico ni rehabilitación de decisiones cerradas.

**PDF ficha, impacto e historial** incluye identificación, fuente y custodia declaradas, versiones internas fijadas, propietario original/actual, adopción, retirada/sustitución, consultas, impacto y cierre. **PDF listado filtrado** exporta las filas visibles con ediciones y alertas. Ambos llevan modelo, identificador/revisión, emisión, paginación, huella de contenido y auditoría de exportación; pueden descargarse e imprimirse. No son copias del manual/norma externos ni acreditan conformidad ISO por sí solos. El índice Word IND-CIT-001 no se modifica automáticamente.

## Ejemplo

Se registra un manual del citómetro con su emisor, código y revisión, fuente oficial, licencia y ubicación institucional. Se vincula el PNT técnico 2.0 y se evalúan configuración, paneles, validación, informes y formación. Calidad adopta la referencia tras comprobar condiciones. Meses después, una alerta del fabricante anuncia otra revisión: se registra consulta, impacto y plan con plazo; la anterior no se sustituye automáticamente. Se prepara la nueva edición, se resuelven validación/formación y se adopta. Finalmente se cierra la alerta original con evidencia de implantación y eficacia; ambas ediciones y decisiones permanecen consultables.

## Instalación y límites de esta fase

Migración aditiva `20261027185717_AddExternalDocumentCatalog`, con tres tablas y permiso independiente. Aplicar offline con copia SQLite consistente, ensayo y comprobación de auditoría. La reversión se bloquea si hay cualquier registro del catálogo, incluso preparaciones, para no perder historia. No ejecutar código antiguo contra la base actualizada.

Antes de uso real, el laboratorio debe validar modelo, catálogo inicial, licencias, responsables, firma aceptada, plazos y circuito de vigilancia/impacto. No se incluyen monitorización web automática, réplica licenciada del archivo, firma digital, integración automática de formación/validación, edición del índice Word ni aislamiento por expediente/documento. El catálogo no sustituye el repositorio oficial de los documentos externos.
