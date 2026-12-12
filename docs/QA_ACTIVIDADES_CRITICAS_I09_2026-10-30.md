# QA técnica: actividades técnicas críticas e inventario local I-09

Fecha: 30/10/2026. Módulo 1.0-actividades-criticas; concordancia 1.12.

## Implantación

- Ruta autorizada `/staff/critical-activities`, desde Personal y Formación, no desde Organización ni nueva entrada lateral. No se confunden designaciones organizativas con habilitaciones técnicas.
- Código único/inmutable, requisito técnico firmado, autorización y competencias vinculadas fijadas, mínimo de personas distintas, titular/suplencia, efecto/revisión declarados, evidencia documental actual y seguimiento. Se permiten asignaciones pendientes como brechas, sin inventar personas.
- Edición/aprobación de Personal y lectura de Documentos para registrar, cuenta activa/no bloqueada, contraseña propia, motivo y cotejo de bytes de evidencia actual/aprobada/en vigor. No se aprueba el cuadro ni se conceden autorizaciones.
- Revisiones de solo anexado y retirada/reactivación administrativas explícitas, sin borrar ni reactivar versiones anteriores. Root/entradas y cabecera ligada al último ID contrastadas con auditoría HMAC. Protección de concurrencia de fuente y revisión.
- Diagnóstico nominal por autorización y TODAS las competencias explícitas. Vigencia temporal UTC, sin ampliar vencimientos hasta fin de día; no elige evaluaciones antiguas favorables ni resuelve empates, estados desconocidos o datos posteriores incoherentes automáticamente. Evaluadores se localizan por perfil/UserId heredado, sin certificar su cualificación histórica.
- No cuenta dos perfiles activos de una cuenta como dos personas. Distingue fuente/definición actual, dotación nominal y disponibilidad/ámbito reales. Configuración cambiada, evidencia no actual o requisito retirado no se homologan silenciosamente. Personas/autoridades/evaluaciones nativas permanecen intactas.
- Inventario completo local y ficha/historia exportables a PDF nativo. Permisos de impresión actuales en Personal/Documentos, relectura HMAC y de fuente tras render, y auditoría de bytes exactos antes de entrega. Errores inesperados con ID de incidencia, no detalles técnicos.
- Sin indicador/porcentaje I-09, meta, población institucional validada, cuadrante de presencia ni habilitaciones nuevas. Los datos nominales de Personal son fuentes actuales editables, no instantáneas firmadas históricas; no se certifican sus evidencias por esta consulta.

## Pruebas

- Primer bloque: 55 pruebas correctas, 0 fallos/omitidas, 30 s (`critical-targeted.trx`).
- Regresión completa: **1562 correctas, 0 fallos y 0 omitidas**, 4 min 43 s (`scratch/critical-activities-qa/compliance-full.trx`), incluidas 62 específicas del módulo. Conserva toda la batería anterior.
- Tras la regresión se modificó únicamente la presentación web/PDF de la fuente fijada, mostrando códigos/nombres y especificando el hash de bytes UTF-8 del JSON.
- Verificación definitiva de esa presentación: **73 pruebas correctas, 0 fallos/omitidas**, 34 s (`critical-final.trx`), con las 62 del módulo y 11 de concordancia. Compilación sin errores; solo advertencias anteriores ajenas a esta fase.
- PDF finales renderizados con Poppler y revisados visualmente en TODAS las páginas: ficha con requisito/personas/historia 3 A4, retirada con tres entradas 4 A4 y concordancia 1.12 6 A4. Encabezados, referencias, fechas, vigencias, códigos, fuente/evidencia e historia legibles, sin cortes ni solapamientos. Artefactos SIMULACRO, no registros reales. La revisión visual de PDF influyó en mostrar la fuente fijada con códigos/nombres legibles y en no presentar los campos vacíos de una retirada como nuevos requisitos.
- Modelo EF comprobado sin cambios pendientes tras su migración; la migración no altera las tablas existentes.

## Copia y migración

- Copia consistente `scratch/critical-activities-qa/before-critical.db`, SHA-256 `56F9527F1CB10EDF46172DBC5CF81657FCE61A0C7491D93218B50753CECC930F`. Copia técnica local excluida de Git, no sustituto de respaldo cifrado/custodiado.
- `20261030164242_AddCriticalActivityRequirements` añade solamente CriticalActivityRecords/CriticalActivityEntries, índices y relaciones restrictivas. No modifica tablas de Personal ni copia autorizaciones.
- Ensayo en clon: esquema y TODAS las filas de 120 tablas originales conservados; 122 tablas resultantes, ambas nuevas vacías; quick_check correcto, foreign_key_check sin diferencias. Verificador `scratch/critical-activities-qa/verify_database.py`.
- No se regeneran ni copian claves/anclajes externos. Las pruebas usan bases aisladas con datos SIMULACRO, nunca altas reales.
- Migración aplicada en base real y contraste final tras arranque: **122 tablas**, esquema y todas las filas de las 120 originales conservados. Ambas tablas nuevas vacías, sin actividades/decisiones de simulacro ni cambios de autorizaciones/evaluaciones. quick_check correcto; foreign_key_check sin diferencias.
- Auditoría válida: **127 eventos**, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad` conservado. Metadata de clave/anclaje intacta (sin regeneración ni salida de contenido).
- Detenida solo la instancia QMS verificada (13608, lanzador 15204) para recompilar. Web actualizada arrancada en HTTPS 7130 (nuevo lanzador 1560), login HTTP 200 y ruta nueva HTTP 302 al login sin sesión; sin errores de arranque. No se alteró la confianza del certificado de desarrollo.

## Pendiente institucional

Completar inventario real, validar correspondencia con matriz/PNT, ámbitos y competencias, dotación/suplencia y disponibilidad real, responsables/evaluadores/evidencias/codificaciones y vigencias, aprobar configuración/custodia y conciliar datos heredados. Solo después se podrá diseñar/validar el cálculo I-09 contando actividades, no personas entre actividades. I-08 continúa sin activar mientras no se confirme la fuente/fecha de cierre CAPA y su población real.

Guía: `docs/ACTIVIDADES_CRITICAS_I09_USO.md`. Sin commit ni subida en esta fase.
