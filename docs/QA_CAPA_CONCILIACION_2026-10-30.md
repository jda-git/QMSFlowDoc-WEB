# QA técnica: conciliación CAPA y protección del cierre NC

Fecha: 30/10/2026. Servicio 1.2-conciliacion-primaria; concordancia técnica 1.8. No calcula I-08 ni aprueba el cuadro institucional de indicadores.

## Alcance implementado

- Nueva operación explícita en el mismo control CAPA: Conciliar ficha principal. Requiere revisión de antes/propuesta, motivo, impacto/seguimiento, contraseña y evidencia documental actual/aprobada/en vigor, cuyos bytes se verifican. Permisos actuales de Calidad y Documentos, sin confiar en roles enviados por el cliente.
- La propuesta la calcula el servicio, no el cliente: sin implantación, OPEN; con implantación y eficacia pendiente/no favorable, DONE; con verificación activa favorable independiente, VERIFIED. No cierra/reabre la NC. Reactivar una CAPA cancelada exige administrador real.
- Solo traslada estado, fecha de implantación, identidad del ejecutor de implantación y referencia al control/resultado. Dueño y DueDate permanecen sin cambios; originales/operativos siguen separados. La fecha de calendario no acredita una hora de ejecución.
- Ficha, recibo inmutable antes/después y auditoría se guardan juntos. Token del control y huella exacta de ficha protegen concurrencia. La conciliación es un recibo, no una decisión clínica activa ni una entrada que se retire para deshacer hechos.
- Nueva decisión/retirada invalida el estado actual de conciliación hasta nueva autorización explícita. No se restaura una ficha anterior automáticamente. El PDF conserva todas las decisiones y recibos, con la situación actual y propuesta.
- Los cambios heredados de estado/completar/verificar se bloquean en el servicio para CAPA con historial controlado y se ocultan en la web. Sigue disponible el circuito anterior para acciones sin control; no se homologan como evidencia estructurada.
- Guard común de historia autenticada y política de reproducción compartida para decisiones y cierre. El cierre manual de una NC exige además conciliación actual favorable para todas sus acciones controladas. VERIFIED solo no basta; archivar/cancelar/reasignar una acción controlada no permite ocultarla para cerrar el caso original.
- Firma del cierre controlado con cuenta activa/no bloqueada, permisos actuales y contraseña; se revalida dentro de la transacción. No se refecha una NC repitiendo un cierre. Una NC cerrada después de conciliación bloquea nuevas decisiones/retiradas hasta valorar reapertura explícita.
- Si falla el guardado de cierre/escritura primaria, se revierte la transacción y se limpia el seguimiento del contexto para que otra operación posterior del mismo circuito no persista el cambio fallido.

## Pruebas

- Batería completa Compliance: **1.381 correctas, 0 fallos, 0 omitidas**, 4 min 31 s. Resultado `scratch/capa-reconciliation-qa/reconciliation-all-regression.trx`. Incluye **102 casos CAPA**, 33 añadidos en esta fase, con render HTML del detalle conciliado.
- Casos nuevos: consentimiento/hash/evidencia, traslado limitado, originales/dueño/plazo conservados, pendiente y resultados desfavorables, idempotencia, cambio concurrente de ficha, recibo atómico, métodos heredados bloqueados, ausencia de proveedor/historia, cierre firmado, permisos/inactividad, VERIFIED sin conciliación, revisión desfavorable posterior, retirada, archivo/reasignación, cancelación, NC cerrada, modificación durante render, fallo de firma al guardar, limpieza del contexto y no refecha del cierre.
- Simulacro en SQLite aislado: implantar, verificar por otra persona, conciliar a VERIFIED y cerrar la NC manualmente con causa/contención/firma. Revisión posterior desfavorable en caso abierto deja la conciliación desactualizada; bloquea cierre y requiere traslado explícito a DONE. No se crean acciones ficticias reales ni porcentajes I-08.
- Tras la regresión se ajustó únicamente la presentación del PDF: bloques activos mantenidos juntos y valores ausentes rotulados. Recompilación final y **4 pruebas de exportación adicionales correctas**, `scratch/capa-reconciliation-qa/reconciliation-final-pdf.trx`, con auditoría de bytes exactos donde corresponde.
- QA visual de todas las páginas finales del simulacro de conciliación, **5 páginas A4**, y de concordancia 1.8, **6 páginas A4**. Sin cortes, solapamientos ni campos huérfanos partidos; referencias antes/después y pies legibles. Artefactos SIMULACRO, no registros del laboratorio.
- Sin errores de compilación final. Permanecen advertencias previas ajenas a esta fase (async sin await, DPAPI Windows, nulabilidad/SQL de tests históricos). EF confirma modelo sin cambios pendientes; no se requiere nueva migración.

## Datos reales y arranque

- Copia consistente previa: `scratch/capa-reconciliation-qa/before-reconciliation.db`, SHA-256 `7E3441125FE9A8D00907401894FB82A01DD37582C6EF9FEC9B2190060D18ABEC`. Copia local de validación, no sustituye copia cifrada/custodiada.
- Comparación de todas las filas y del esquema real con la copia: preservados, **118 tablas**, control CAPA **0 registros / 0 entradas**. quick_check correcto y foreign_key_check sin diferencias. Sin migración, conciliaciones ni cierres automáticos sobre datos reales.
- Auditoría válida: **126 eventos**, **35 históricos recuperados**, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad` conservado. Clave y anclaje externos no modificados.
- Web recompilada y reiniciada en `https://localhost:7130`. Login HTTP 200; control CAPA HTTP 302 al login sin sesión. Sin errores de arranque. Avisos conocidos de certificado de desarrollo no confiado y recuperación histórica, sin modificar confianza del certificado.

## Límites y siguiente fase

Validar población completa y vencidas anteriores, vincular recurrencias entre expedientes y adaptar casos sin control antes de calcular I-08. No se sincronizan DueDate ni alertas heredadas. El cierre comprueba historia y coincidencia de ficha, no vuelve a descargar toda la evidencia histórica; la custodia continua sigue pendiente de su validación institucional. La reapertura general continúa en el circuito principal: esta fase no añade una firma específica de reapertura ni reabre casos automáticamente.

Guía: `docs/CAPA_PLAZOS_PLAN_USO.md`. Sin commit ni publicación a GitHub en esta fase.
