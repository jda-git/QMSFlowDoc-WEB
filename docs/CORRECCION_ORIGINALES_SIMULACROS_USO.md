# Corrección factual de originales de simulacros

30/10/2026. Programación local 1.1; concordancia 1.20. No aprobación institucional ni porcentaje I-11.

## Finalidad y límites

Corregir un error de transcripción acreditado en la fecha ORIGINAL prevista de ejecución y/o vencimiento ORIGINAL de revisión/cierre. No es reprogramación: un cambio acordado después usa fechas ACTUALES y revisión ordinaria sin cambiar originales. Código, nombre, escenario/alcance, plan maestro, objetivos/relojes RTO/RPO, criterios, seguridad, responsable y fechas ACTUALES no se cambian simultáneamente en esta operación.

Se añade una entrada firmada ligada al plan activo. Las fechas primero registradas permanecen en el registro original y auditoría; los originales aplicables actuales se obtienen de la historia autenticada. Se muestran primeros valores y corregidos, cohortes anterior/actual, firma real e historia completa. Retirar/reactivar o volver al primer valor por otro error acreditado no borra correcciones ni excluye el plan. No cambia contingencias reales, equipos ni indicadores.

## Acceso y permisos

Continuidad > Programación de simulacros (/continuity/drills). Corrección solo Administrador activo/no bloqueado con edición/aprobación de Calidad y lectura documental, contraseña actual, plan activo y evidencia documental actual. La evidencia de corrección debe estar aprobada/en vigor, con bytes verificados. Si la fuente ya no es actual, cotejar primero mediante revisión ordinaria, sin cambiar originales. Una retirada no se reactiva por corregir.

No se impone doble firma ni se certifica independencia/competencia. Validar procedimiento, autoridad y eventual revisión independiente conforme al PNT y a su aprobación institucional. Documentar el impacto no sustituye la rectificación/custodia autorizada de informes emitidos.

## Uso paso a paso

1. Consulte periodo, abra ficha/historia y contraste plan maestro y originales primero registrados/aplicables.
2. Seleccione plan existente y operación «Corregir error factual de originales (admin, no prórroga)». No disponible para nuevo plan, usuarios no admin o plan retirado.
3. Introduzca una o ambas fechas originales correctas; mantenga la no errónea. Al menos una debe cambiar. Revisión/cierre ORIGINAL no puede preceder a ejecución ORIGINAL. Las fechas civiles son Madrid, sin hora planificada inferida.
4. Las fechas ACTUALES permanecen intactas, con revisión/cierre actual no anterior a ejecución actual. Si difieren de los originales corregidos, valore explícitamente esa diferencia: no se reprograman automáticamente.
5. Fuente histórica del plazo correcto (código/versión/fecha/ubicación), error factual y por qué no es cambio posterior. Seleccione evidencia pertinente del gestor documental, no solo un archivo formal sin relación con las fechas.
6. Valore cohortes anterior/nueva, puntualidad de ejecución/revisión, hechos/evaluaciones y PDF/indicadores ya emitidos, comunicaciones, responsables y acciones. Tramite rectificaciones institucionales donde correspondan; no sustituya silenciosamente PDF anteriores.
7. Confirme error factual (no prórroga), motivo general y contraseña actual. Firme y reconsulte. Si cambió el plan/fuente entre consulta y firma, se rechaza sin entrada parcial.
8. Abra historial y descargue PDF de ficha. Para cambiar después objetivos, alcance o fechas actuales, tramite revisión ordinaria separada con su justificación, conservando originales corregidos e historia.

## Ejemplo y evaluación

Se registró ejecución original 09/10/2026 y revisión/cierre 20/10/2026, pero el plan primario acredita 10/11 y 20/11. La corrección conserva los valores de octubre, muestra los de noviembre y el cambio de cohorte; las fechas actuales de octubre NO se mueven automáticamente.

Si existen hechos con inicio real 10/10 y plan FIJADO con ejecución original 09/10, siguen indicando inicio posterior al día original fijado. Es comparación de días, no de horas ni conformidad global. Si una revisión se firmó realmente el 30/10 contra vencimiento fijado 20/10, continúa mostrando firma tardía respecto a ESE plan. No se mejora retrospectivamente al corregir otro plan.

La corrección cambia el plan vigente y marca como no actual la revisión anterior. En Ejecución y evaluación (/continuity/drills/evaluations) registre una nueva declaración completa con cotejo explícito de la corrección y nueva revisión; no reutilice firma antigua. Hechos/objetivos/fechas/medidas/fallos anteriores quedan intactos. Un nuevo cotejo tampoco convierte RPO desfavorable en favorable ni demuestra que los objetivos se fijaron prospectivamente: se conserva esa advertencia. Sin ejecución constatada no se presume ejecución ni puntualidad. No se declara éxito global ni I-11 automático.

## PDF, seguridad y compatibilidad

PDF de planificación: centro, identificación, captura/periodo, versión/páginas, fechas primero registradas/corregidas y cohortes, criterios/objetivos declarados, impacto, fuentes/evidencia, firma real y todas las entradas/retiradas. PDF de evaluación y seguimiento conjunto: original actual identificado y hechos/revisión contra plan fijado, con demora/fallo anteriores y revisión no actual. Para historia íntegra del plan, use su ficha de Programación.

HMAC autentica contenido/vínculo/secuencia/cabecera/primeros originales. ORM impide edición/borrado de historia y raíz; manipulación SQL no supera lectura autenticada. Firma/evidencia fallida no deja parcial. Exportación revalida fuente/permisos tras render, audita bytes exactos y rechaza concurrencia. No firma digital, certificado ISO ni custodia automática. No incluir pacientes.

Sin migración de tablas: campos JSON y nuevo tipo de entrada, sin reserializar versiones antiguas. Actualizar todas las instancias que compartan base: tras usar correcciones no ejecutar programación anterior a 1.1, que no reconoce esas entradas. Recuperación/degradación requiere plan conjunto de binario, datos y auditoría; no bajar solo el binario.

Quedan cumplimentación/validación de fuentes, población completa, conciliación conjunta/anteriores/abiertos, procedimiento autorizado y custodia antes de porcentaje/metas institucionales. El cuadro 2.1 sigue como especificación en borrador.
