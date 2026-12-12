# Exportación PDF de No Conformidades y CAPA

Actualización: 28/10/2026. Modelo interno de consulta 1.0. No constituye una certificación ISO 15189 ni reemplaza la validación del circuito y los modelos por el laboratorio.

## Dónde se utiliza

En **No Conformidades**, ruta `/quality`, pestaña de no conformidades. Los botones requieren los permisos vigentes de lectura e impresión de **Quality**. No se crean permisos o menús nuevos ni se modifica el circuito de cierre, finalización, verificación o eliminación lógica.

### Listado filtrado

1. Introduzca la búsqueda por título u origen y seleccione estado y gravedad.
2. Pulse **PDF del listado filtrado**.
3. Se descarga un PDF con la selección consultada de nuevo en la base, sin límite de filas y excluyendo la papelera. El orden es fecha de detección descendente e ID como desempate.

Se incluyen ID, título, fecha de detección, vencimiento, origen, estado, gravedad e indicador de impacto declarado. No contiene la descripción completa ni las CAPA o auditoría de cada expediente. Al no usar la caché de la pantalla, puede incorporar cambios guardados por otros usuarios desde la última carga.

Ejemplo: buscar `citometría`, estado `En Acción` y gravedad `Alta` para revisar las NC pendientes de actuación de ese ámbito. El filtro es por texto; no acredita que todas las NC de citometría estén clasificadas con ese término.

### Expediente de una no conformidad

1. Abra una fila del listado.
2. Pulse **PDF del expediente y CAPA**.

Incluye identificación y situación actuales, detección, descripción, contención, análisis de causa, vencimiento, cierre y papelera; todas las CAPA vinculadas, incluidas canceladas y eliminadas lógicamente. No restaura ni reactiva estos registros. Los datos ausentes se identifican como `No consta`.

Las CAPA se presentan por ID, sin inventar una fecha de alta que el modelo no guarda. Se conservan responsable, finalización, actor de finalización/cierre, eficacia y notas almacenadas, estado e información de eliminación lógica. Los nombres resueltos desde cuentas actuales se identifican expresamente como actuales.

### Una CAPA concreta

- Pulse **PDF** junto a una CAPA visible dentro del expediente.
- Para una CAPA histórica, pulse **Seleccionar CAPA para PDF (incluye históricas)**, elija expresamente el registro y pulse **Descargar CAPA**.

El selector se limpia al cambiar o cerrar el expediente. El servidor comprueba que la CAPA pertenece a la NC solicitada. La ficha individual incluye solo un contexto mínimo de la NC, no su descripción completa ni otras CAPA. Esta pantalla no ofrece un catálogo de CAPA sin NC de origen; no se reasignan automáticamente las acciones huérfanas.

Ejemplo: conservar la evidencia de una acción cancelada antes de crear su sustituta, sin que la impresión vuelva a considerarla vigente.

## Auditoría y seguridad

El expediente y la CAPA individual incorporan un extracto de eventos relacionados únicamente si el emisor dispone también de lectura e impresión vigentes de **Audit**. Sin ambos permisos se emite la ficha básica con una nota de omisión, sin consultar los eventos ni revelar su recuento. El listado general no incorpora auditoría.

El extracto se restringe a `Nonconformity` de esa NC y/o `CapaAction` de las acciones incluidas; en una ficha individual solo a esa CAPA. Incluye los eventos disponibles, sin el recorte de 80 de la vista existente. No incluye instantáneas JSON antes/después, auditoría ajena ni hashes internos. Las fechas/ID determinan el orden de presentación; este orden no equivale a reconstrucción o verificación de la secuencia criptográfica. La propia exportación se registra después de capturar la instantánea y, por ello, no aparece dentro de ella.

Se comprueban cuenta activa, bloqueo y permisos actuales antes de capturar y después de generar el PDF. Si se revoca un permiso necesario durante la generación o falla el registro de auditoría, no se entrega el archivo. La exportación registra `EXPORT_QUALITY_PDF`, tipo, origen, filtros, ID de emisión y huellas SHA-256 de la instantánea y del archivo final, con el mecanismo de auditoría HMAC existente.

Se conserva el alcance de acceso por módulo: no se añade una nueva ACL por expediente. Quien imprime puede obtener todo el texto libre permitido por su módulo. Revise información clínica/personal, destinatarios, lugar de descarga, retención y destrucción de las copias. Este PDF no está cifrado ni firmado digitalmente y no se archiva como copia inmutable automáticamente.

## Límites que no deben confundirse con cumplimiento

- Imprimir no aprueba, cierra, verifica eficacia ni genera una nueva firma.
- `ImpactPatient` es un indicador declarado, no una evaluación clínica nueva ni prueba de ausencia de daño.
- El modelo actual de CAPA no tiene campos separados para fecha e identidad del verificador. No se deducen de los campos de finalización. Las notas de eficacia y los eventos de verificación son evidencias distintas; no se presume independencia.
- El origen y las referencias libres no son vínculos documentales comprobados. No se abren archivos, fusionan anexos ni fijan versiones históricas del gestor documental.
- Las fechas del registro se presentan como están almacenadas, sin inferir zona; la emisión se identifica en UTC.
- La vista de historial ya existente en la página mantiene su implementación previa. Las restricciones específicas del extracto PDF no deben interpretarse como una revisión de todos los accesos de esa vista.
- Los códigos `QMS-NC-*` identifican plantillas internas; no se adjudican códigos REG de los PNT sin validación documental del centro.

## Comprobaciones de esta entrega

Compilación correcta, sin cambios del modelo EF ni migraciones. Treinta pruebas específicas de permisos, revocación, bloqueo, auditoría, filtros, ámbitos, conservación del origen y selección histórica; SQLite aislado, sin datos ficticios en la base real. Tres PDF de simulacro revisados visualmente, ocho páginas sin texto fuera de márgenes. Las pruebas de regresión y la comprobación final de base/arranque se registran en `ACTUALIZACION_PNT_GEN.md`.

La exportación detallada de quejas/reclamaciones se documenta en `EXPORTACION_QUEJAS_PDF_USO.md`. Siguen pendientes la ampliación del modelo de verificación CAPA y la validación institucional de modelos, custodia y circuito.
