# QA técnica: recurrencias y seguimiento de objetivos CAPA

Fecha: 30/10/2026. Control 1.3-recurrencias-seguimiento; concordancia 1.9. Fuentes documentales y consulta actual, no cálculo/aprobación institucional de I-08.

## Entrega

- Vínculo explícito desde la CAPA del caso recurrente a un antecedente de otra NC, con ocurrencia, criterio/justificación, impacto, seguimiento y evidencia actual/aprobada/en vigor. Requiere permisos actuales de edición/aprobación de Calidad y lectura de Documentos, contraseña y comprobación de bytes.
- No se infiere recurrencia por textos, no se duplican acciones ni se declaran ineficacia/reapertura automáticas. Se rechazan autorreferencia, mismo expediente, duplicados activos y ciclos. Se fija la fuente observada del antecedente y se protege la concurrencia.
- Los vínculos recibidos exigen valoración específica del conjunto actual, con verificador distinto del ejecutor, fechas coherentes y evidencia. Si un episodio vinculado está dentro del periodo observado, no se puede declarar ausencia de recurrencia. Una revisión favorable anterior permanece en la historia, pero no basta para una eficacia vigente mientras haya vínculos sin valorar.
- Proyección/conciliación y cierre NC consideran esos pendientes, incluidos orígenes archivados y antecedentes sin control. Una conciliación explícita puede trasladar DONE como pendiente, sin declarar automáticamente ineficacia. No se reabre una NC cerrada: su reapertura se valora en el circuito principal.
- Retirada de vínculo solo por administrador por error factual, respetando dependencias y conservando declaración/retirada en la historia de origen. La vista recibida representa vínculos activos, no borra el historial del origen. La autoridad/corrección necesitan validación institucional.
- Nueva ruta autenticada `/quality/capa-followup`, desde el control CAPA y sin entrada lateral nueva. Periodo configurable (trimestre actual por defecto), con TODOS los visibles agrupados en anteriores, del periodo, posteriores y sin original contrastado. Tabla desplazable, sin recorte de filas. No se eliminan por VERIFIED, cierre, cancelación o prórroga; papelera solo mediante consulta administrativa.
- Estado ACTUAL de seguimiento, no reconstrucción al cierre del periodo. Original, operativo y DueDate separados. Atención documental pendiente y original vencido al día local actual son avisos, no porcentajes/denominadores ni declaración de incumplimiento asistencial.
- PDF del control ampliado y PDF de seguimiento por grupos, con permisos/estado revalidados y huella de bytes auditada antes de entregar. La exportación de la consulta mostrada rechaza cambios previos/durante render. No modifica fuentes.

## Pruebas y simulacros

- Compilación correcta y batería completa: **1.415 correctas, 0 fallos, 0 omitidas**, 5 min 48 s. Resultado `scratch/capa-recurrence-qa/recurrence-all-regression.trx`.
- **135 casos CAPA** correctos, 33 nuevos (18 de recurrencias y 15 de seguimiento), más 1 nuevo de navegación. Incluyen relación, ciclos/duplicados, fuentes, archivo, ausencia de control, firma, revisión del conjunto, cronología, retirada factual, cierre, grupos/faltantes, vencimiento original, histórico frente a actual, permisos, concurrencia, auditoría y HTML/ruta protegida.
- Simulacro aislado: A implantada/verificada/conciliada; B de otra NC declara recurrencia de A. A conserva decisión previa, muestra revisión pendiente, no permite cierre y propone estado pendiente hasta revisión específica. Nueva verificación independiente con evidencia y posterior conciliación permiten continuar; ningún paso cierra/reabre automáticamente la NC.
- Simulacro de seguimiento: originales previos (incluido prorrogado), cuatro grupos completos, fuente sin original, estado/cancelación/cierre heredados conservados. La prórroga no cambia de grupo ni elimina vencimiento original pendiente. No se crean indicadores oficiales.
- Después de la regresión se ajustó únicamente la presentación del estado pendiente en web/PDF, conservando resultado anterior en historia. **5 pruebas finales de exportación/HTML correctas**, `scratch/capa-recurrence-qa/recurrence-final-export-html.trx`.
- QA visual de TODAS las páginas finales: control con recurrencia 5 páginas A4; seguimiento 5; concordancia 1.9, 6. Encabezados, fechas, referencias, grupos, pendientes y pies legibles, sin cortes ni solapamientos. Artefactos SIMULACRO, no registros del laboratorio.
- Sin errores finales; advertencias previas ajenas al cambio (DPAPI Windows y nulabilidad/SQL de tests históricos). Modelo EF sin cambios pendientes: no se requiere migración. Se añaden tipo de evento/campos JSON opcionales, conservando valores anteriores y sin reserializar entradas antiguas. La proyección 1.2 sin recurrencias mantiene su texto exacto.

## Base real y arranque

- Copia SQLite consistente previa `scratch/capa-recurrence-qa/before-recurrence.db`, SHA-256 `D5A633702E255D207C09B75337A17876B13CFBCD1634EC9325EFE440742CE2FB`. Copia local de validación, no sustituye copia cifrada/custodiada.
- Todas las filas originales y el esquema comparados y conservados: **118 tablas**, control CAPA **0 registros / 0 entradas**. quick_check correcto; foreign_key_check sin diferencias. Sin decisiones, vínculos ni acciones ficticias en la base real.
- Auditoría válida: **126 eventos**, **35 históricos recuperados**, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad` preservado. Clave y anclaje externos no modificados.
- Web recompilada/reiniciada en HTTPS 7130. Login HTTP 200; seguimiento HTTP 302 al login sin sesión. Sin errores de arranque. Se conservan los avisos conocidos del certificado de desarrollo no confiado y recuperación histórica; sin alterar confianza del certificado.

## Pendiente

Cumplimentar y validar fuentes reales, vínculos, criterios, búsqueda de recurrencias y cobertura/población completa; conciliar casos heredados/sin original y validar configuración y custodia institucional antes de diseñar/activar I-08. El listado visible no acredita exhaustividad ni reconstruye cortes históricos. No sincroniza DueDate ni alertas heredadas y no incorpora firma específica de reapertura de NC.

Guía: `docs/CAPA_RECURRENCIAS_SEGUIMIENTO_USO.md`. Sin commit ni subida a GitHub en esta fase.
