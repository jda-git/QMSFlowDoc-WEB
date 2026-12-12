# QA técnica: plazos originales y plan de eficacia CAPA

Fecha: 30/10/2026. Servicio 1.0-plazos-capa; concordancia técnica 1.6. Esta fase no acredita eficacia, no cierra I-08 ni constituye validación asistencial o aprobación institucional.

## Entrega

- Ruta autenticada `/quality/capa-plans`, accesible desde No Conformidades y desde cada CAPA. El enlace por consulta selecciona la misma acción, sin duplicarla.
- Fecha original del plan, hito opcional de implantación y objetivo original de cierre CON eficacia expresamente contrastados contra evidencia aprobada. No se copian automáticamente del vencimiento mutable heredado.
- Criterios medibles de eficacia y método/fuente, periodo de observación y responsable declarados en el plan.
- Prórrogas separadas de implantación y cierre: conservan el original, el plazo operativo anterior, motivo, impacto, medidas, comunicación y evidencia. Queda visible si el registro se produjo después del vencimiento anterior.
- Entradas inmutables vinculadas a auditoría HMAC. Permisos actuales de Calidad y Documentos, cuenta activa/no bloqueada, contraseña y documento actual/aprobado/en vigor con comprobación de bytes al decidir. No se fía de un rol administrativo recibido en claims.
- Retirada exclusivamente administrativa por error factual: solo la última entrada activa, preservando toda la historia. Retirar una prórroga restaura el plazo operativo anterior, nunca reescribe el objetivo original.
- Consulta y PDF del plan, plazos e historia. La evidencia histórica fijada se conserva aunque después cambie la versión actual del documento; una nueva decisión exige evidencia válida actual.
- No modifica NC/CAPA primarias, vencimientos/alertas heredados, estados, cierre, indicadores, metas ni documentos fuente. No interpreta VERIFIED, CompletedAt o texto libre como eficacia acreditada.

## Verificación

- Batería completa Compliance: **1.314 correctas, 0 fallos, 0 omitidas**, 4 min 17 s. Incluye 35 casos específicos de CapaPlanTests y un caso nuevo de navegación. Resultado `scratch/capa-plan-qa/plan-all-regression.trx`.
- Casos de originales frente a fuente heredada, prórrogas progresivas y tardías, implantación terminada, NC cerrada, estados cancelado/verificado, retirada LIFO, administración real frente a claims, papelera, concurrencia, cambio de alcance, permisos/bloqueo, documento obsoleto para decisiones nuevas, bytes alterados, fallo de auditoría, manipulación/desaparición de historia, inmutabilidad, render HTML y exportación con huella exacta auditada.
- Exportación adicional de concordancia técnica: 1 prueba correcta, `scratch/capa-plan-qa/concordance-pdf.trx`.
- QA visual con renderizado de todas las páginas: PDF CAPA, 2 páginas A4; concordancia 1.6, 6 páginas A4. Encabezados, campos, historia, I-08, huellas y pies legibles, sin solapamientos ni texto cortado. Artefactos de SIMULACRO, no registros reales del laboratorio.
- Modelo EF sin cambios pendientes después de la migración. Compilación sin errores; no se han resuelto en esta fase las advertencias previas ajenas al alcance.

## Datos y despliegue local

- Web detenida antes de compilar y migrar. Copia SQLite consistente previa en `scratch/capa-plan-qa/before-capa-plan.db`, SHA-256 `D96CF102BCF114229277E904A288B3D9D3631659641BE1996156364997907A33`. Copia local de validación, no sustituye una copia de seguridad cifrada/custodiada.
- Migración `20261030110416_AddCapaPlanControl` ensayada primero sobre una copia: únicamente crea CapaPlanRecords y CapaPlanEntries con índices únicos y relaciones restrictivas.
- Aplicada a la base de datos local utilizada por la web: 116 → 118 tablas. Comparación íntegra de filas originales preservada; ambas tablas nuevas vacías, sin CAPA/NC ni decisiones ficticias. quick_check correcto y foreign_key_check sin diferencias respecto de la copia previa.
- Auditoría autenticada válida: 126 eventos, 35 históricos recuperados; checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad` conservado. No se han regenerado claves ni modificado el anclaje externo.
- Web reiniciada en `https://localhost:7130`: login HTTP 200 y ruta nueva HTTP 302 al login sin sesión. Sin errores de arranque; permanecen los avisos conocidos de certificado de desarrollo no confiado y recuperación histórica documentada. No se ha cambiado la confianza del certificado.

## Pendiente

Ejecución real y verificación de eficacia estructuradas, con fecha, resultado y evidencia; recurrencias, vencidas anteriores y conciliación con estados/cierre primarios. Validar cobertura y procedencia de los originales con el laboratorio antes de calcular I-08. Los plazos operativos de este control todavía no se sincronizan con el vencimiento ni las alertas primarios.

Guía operativa: `docs/CAPA_PLAZOS_PLAN_USO.md`. Sin commit ni publicación a GitHub en esta fase.
