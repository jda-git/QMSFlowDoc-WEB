# QA técnica: revisión documental del inventario CAPA

Fecha: 30/10/2026. Módulo 1.0-revision-inventario; concordancia técnica 1.10.

## Alcance implementado

- Ruta autenticada `/quality/capa-coverage`, accesible desde Seguimiento CAPA, sin duplicar entrada lateral.
- Historial independiente por periodo de fechas civiles y opción de archivo. Cada revisión conserva fuente actual, originales y estado operativo separados, identificadores, títulos, marcas de revisión, relaciones, huellas y textos de seguimiento al capturar.
- Referencia del maestro, ámbito/fuentes, recuentos declarados, diferencias, responsable/seguimiento, comprobaciones explícitas, evidencia actual/aprobada/en vigor cotejada por bytes, motivo y confirmación con contraseña propia.
- Conclusiones «Brechas identificadas» e «Inventario local conciliado (declaración documental)». La segunda exige archivo incluido, originales contrastados, ámbito coincidente, recuentos concordantes, cero faltantes externos y ninguna diferencia pendiente. Cero filas requiere evidencia expresa de ausencia de actividad. No exige falsamente eficacia favorable para conciliar un inventario.
- Retirada solo administrativa por error factual con evidencia y seguimiento, conservando la instantánea de la revisión retirada. No borra ni reactiva revisiones anteriores; una nueva revisión se anexa.
- Cambios posteriores del inventario marcan fuente distinta; las instantáneas no se reescriben. La huella de coincidencia no depende del simple paso del tiempo, y la fecha de los avisos conservados se muestra explícitamente.
- Entradas/identidad inmutables por ORM y cotejadas con auditoría HMAC completa para detectar alteración, eliminación o desajuste. Control optimista de revisión y de la fuente mostrada. No se presenta la huella SHA-256 sin clave del inventario como firma autónoma.
- Consulta y PDF del ámbito con archivo solo para administrador. Calidad puede registrar brechas de la fuente visible. Relectura de autoridad vigente y bloqueo de cuenta, evidencia y concurrencia; errores inesperados con identificador de incidencia, sin detalle técnico al cliente.
- PDF por entrada, con instantánea conservada, evidencia legible, historia resumida, fechas/autores/estado/límites. Revalida permisos e integridad y registra la huella de los bytes exactos antes de entregarlos.

No crea/cierra/reabre CAPA ni NC, no calcula ni activa I-08, no aprueba el cuadro/metas ni certifica exhaustividad institucional o reconstrucción histórica. El identificador CAPA-COB es técnico; una equivalencia con registros institucionales requiere aprobación del laboratorio. Los PDF históricos no certifican vigencia/disponibilidad actuales del archivo de evidencia fijado.

## Validación técnica

- Primer bloque específico: 47 pruebas correctas, `scratch/capa-coverage-qa/coverage-targeted.trx`.
- Primera regresión: 1467 correctas y una aserción de QA incorrecta que buscaba el título solo en valores, aunque estaba en la etiqueta del campo del PDF. Corregida para comprobar el contenido completo y la conservación del título anterior, no el posterior. Se conserva `compliance-full.trx` como rastro de esa ejecución; no se presenta como validación final.
- Segunda regresión completa correcta: 1469 pruebas, 0 fallos y 0 omitidas, 5 min 29 s, `compliance-final.trx`.
- Después se ha ligado la cabecera de concurrencia a la última entrada autenticada para detectar también la manipulación/repetición de un token antiguo; se ha añadido prueba SQL directa.
- Regresión DEFINITIVA tras ese refuerzo: **1470 correctas, 0 fallos, 0 omitidas, 4 min 52 s**, `scratch/capa-coverage-qa/compliance-verified.trx`. Incluye **55 casos específicos de revisión del inventario**. Cubre entradas obligatorias/evidencia, conciliación frente a rendimiento, archivo y roles, retirada sin reactivación, cero actividad, cuenta/contraseña, cambios de fuente/cabecera, fechas civiles, HMAC/SQL/rollback, exportación con permisos/fuente concurrentes y HTML/ruta autorizada.
- PDFs finales renderizados con Poppler y revisados visualmente en TODAS sus páginas: brechas 3 A4, retirada con historia 3 A4, concordancia 1.10 6 A4. Texto, evidencia, fechas, identificadores, historia, encabezados y pies legibles sin cortes/solapamientos. Todos son SIMULACRO, no registros del laboratorio. Se mantuvo el generador PDF nativo y la revisión visual de PDF ayudó a sustituir JSON/booleanos técnicos por evidencia legible y Sí/No.
- Modelo EF sin cambios pendientes respecto a la migración. Compilación sin errores, con advertencias históricas ajenas a esta fase (DPAPI específico Windows y nulabilidad/SQL de pruebas anteriores).

## Migración y custodia

- `20261030135410_AddCapaCoverageReview`: solo añade CapaCoverageRecords y CapaCoverageEntries, sus índices y relaciones restrictivas. No reconstruye ni altera tablas originales.
- Copia SQLite consistente: `scratch/capa-coverage-qa/before-coverage.db`, SHA-256 `CCF3D662EBF140C7AD8B6C1B5F12696D22840978A9D69C81D33B68C98C90220A`. Copia local técnica excluida de Git, no sustituto de copia cifrada y custodiada.
- Migración ensayada en clon aislado: 118 tablas originales conservadas sin alteración de esquema/filas; 120 tablas resultantes. Ambas nuevas vacías, quick_check correcto, foreign_key_check sin diferencias. Script `scratch/capa-coverage-qa/verify_database.py`.
- Clave y anclaje externos no modificados ni copiados a los artefactos; solo inspeccionada su metadata.
- Migración aplicada a base real: **120 tablas**, conservando esquema y todas las filas de las 118 originales; tablas nuevas sin revisiones ficticias. quick_check correcto, foreign_key_check sin diferencias. Auditoría verificada: **126 eventos válidos**, **35 históricos recuperados**, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad` conservado.
- Web actualizada reiniciada en HTTPS 7130 (lanzador 11968). Ruta nueva devuelve HTTP 302 al login sin sesión. Sin errores de arranque; continúa el aviso conocido del certificado de desarrollo no confiado, sin cambiar su confianza.

## Pendiente institucional

Cumplimentar originales y conciliaciones reales, cotejar maestro/sistemas externos/archivo y búsqueda de recurrencias, validar población completa, reglas de cierre, cuadro/metas y custodia. Solo después diseñar y validar el cálculo institucional I-08. No hay revisiones reales creadas por la QA.

Guía: `docs/CAPA_REVISION_INVENTARIO_USO.md`. Sin commit ni subida a GitHub en esta fase.
