# QA técnica: participación y evaluabilidad EQA

Fecha: 30/10/2026. Servicio 1.0-evaluabilidad-rondas; concordancia 1.5. No es validación asistencial, aprobación institucional del cuadro de indicadores ni cierre de I-05.

## Alcance implementado

- Nueva ruta autenticada /eqa/round-reviews, enlazada desde EQA y el componente A del inventario I-05. Navegación mantiene únicamente EQA activo.
- Registro por ronda, con participación y evaluabilidad independientes, causas y justificaciones separadas, criterios/evaluación, evidencia primaria, seguimiento y versión documental.
- Borradores y aprobaciones conservados como entradas inmutables, con identidad/historia contrastadas contra auditoría HMAC. Guardar no altera fuente ni sustituye aprobación. La ronda queda vinculada al guardar: si cambia antes de aprobar, exige nuevo guardado tras revisión.
- Aprobación con permisos actuales, cuenta activa/no bloqueada, contraseña y evidencia documental actual/aprobada/en vigor, con comprobación de bytes al aprobar. Consulta posterior de metadatos, no verificación continua de todos los bytes externos.
- No se permite excluir como no evaluable un resultado evaluado satisfactorio/no satisfactorio. No participación no se deduce de falta de envío ni se convierte en exclusión; puede conservarse como evaluable/no satisfactoria con causa.
- Ausencia de fecha no se imputa a Year; se muestran todas las rondas sin recepción para conciliación. No recepción justificada fuera de todas las cohortes recibidas. Papelera y padres ausentes no se usan para mejorar el porcentaje.
- Proporción local condicionada a revisión aplicable de todas las recibidas, resultados computables para evaluables, resolución de fechas ausentes/papelera y denominador distinto de cero. Pendientes no se convierten en fallos. No modifica resúmenes antiguos, indicadores oficiales, metas, CAPA o liberación clínica.
- Retirada administrativa por error con identidad/motivo, sin eliminación ni reactivación de aprobación anterior. Historia archivada consultable/exportable por administrador, no editable desde este registro.

## Pruebas

- Web y Compliance compilados correctamente. Permanecen advertencias previas de métodos async sin await, DPAPI Windows, nulabilidad y SQL de tests históricos; sin errores nuevos.
- Batería completa final: **1.278 correctas, 0 fallos, 0 omitidas**, 6 min 6 s. Resultado scratch/eqa-round-review-qa/round-all-regression.trx.
- Incluye 39 casos específicos nuevos y un caso adicional de navegación. SQLite en memoria: recepción frente a Year, causa/no recepción, no participación evaluable no satisfactoria, exclusión de resultados evaluados bloqueada, pendientes, futuro, fechas ausentes globales, cambios de ronda/documento, borrador frente a aprobación, retirada/rol falsificado, permisos revocados, bloqueo/inactividad, concurrencia, bytes alterados, contexto inmutable, manipulación SQL/desaparición de entradas, fallo de auditoría y render HTML.
- Simulacro completo: tres recibidas, dos evaluables (una satisfactoria y otra no satisfactoria), una no evaluable justificada, una no recepción justificada y una futura → proporción local 50 %. Si falta revisión, resultado o conciliación, No calculable.
- Exportaciones adicionales comprobadas: dos pruebas de PDF correctas; huellas de bytes exactos auditadas antes de entregar.
- PDF de ronda: tres páginas; concordancia 1.5: cinco páginas. Las ocho páginas finales fueron renderizadas e inspeccionadas visualmente, con cabeceras/pies, fuente original por aprobación, causas, evidencia, emisor y entradas íntegras, sin recortes/solapamientos. No se cambió el motor PDF común.
- No se hicieron simulacros de aprobación sobre datos reales ni pruebas de aceptación operativa con instrumentos/usuarios del laboratorio.

## Migración y conservación

Migración 20261030095205_AddEqaRoundReviews, revisada y probada sobre copia antes de aplicarse. Añade únicamente EqaRoundReviewRecords y EqaRoundReviewEntries, con índices únicos, concurrencia y relaciones restrictivas. Modelo sin cambios pendientes.

Copia consistente previa: scratch/eqa-round-review-qa/before-round-review.db. SHA-256: 00ce24f4424fc2128325982a68953d7e220ff5f364cc243c8c8d3af26844bbcd.

Comparación posterior al arranque: 116 tablas, tablas nuevas vacías y todas las filas anteriores conservadas; únicamente se añade la fila de migración. quick_check correcto y claves externas sin diferencias. Copia de migración y material de simulacro excluidos de Git.

Auditoría real válida antes/después: 125 eventos, 35 históricos recuperados y checkpoint 48b42eb0-77aa-4f5a-a407-ceb1ad61fbad conservados. No se modificaron clave ni anclaje externos; fechas de modificación anteriores al trabajo (24/07/2026 y 27/10/2026).

Web arrancada en HTTPS 7130. Login devuelve 200 y /eqa/round-reviews sin sesión 302 al login, antes de cargar el componente. Persisten avisos conocidos del certificado de desarrollo y recuperación histórica documentada; no se alteró su confianza.

## Pendiente institucional

Cumplimentación y validación de decisiones reales, evidencia primaria, catálogo completo de rondas/proveedores, causas operativas, permisos y custodia con el laboratorio. Revisión y aprobación de configuración, objetivos y circuito único institucional; estos registros no acreditan por sí mismos conformidad ISO ni completitud de I-05. Los otros indicadores conservan las brechas de la concordancia.
