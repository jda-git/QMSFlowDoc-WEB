# Programación de simulacros de continuidad

30/10/2026. Versión técnica 1.1. Preparación local de I-11, no indicador ni aprobación institucional. Corrección factual: CORRECCION_ORIGINALES_SIMULACROS_USO.md.

## Acceso y permisos

Continuidad y contingencias > Programación de simulacros, ruta /continuity/drills. Sin nueva entrada lateral. Se requiere sesión, cuenta activa/no bloqueada y lectura actual de Calidad y Documentos. Registrar/revisar exige edición y aprobación de Calidad, lectura documental y contraseña actual. PDF exige impresión en ambas secciones. Solo administrador puede retirar/reactivar, conservando historia y originales.

## Dar de alta

Defina código único, nombre, escenario/riesgo y alcance, referencia al plan maestro (código/versión/ubicación), responsable, seguridad y comunicaciones previstas, criterios de éxito y evidencia/hitos que se recogerán. No incluya pacientes ni active una contingencia real para representar una planificación.

Declare las fechas civiles Madrid de ejecución prevista ORIGINAL y vencimiento ORIGINAL de revisión/cierre. Son obligatorias, quedan fijadas en el alta y no se sobrescriben. Declare también las fechas actuales. El botón «Copiar originales a fechas actuales» sirve para un alta sin reprogramación. La revisión prevista no puede anteceder a la ejecución correspondiente.

Si da de alta un plan pasado, la aplicación lo señala como registro tardío; no lo convierte en programación prospectiva ni en ejecución acreditada. No se inventa un resultado por haber transcurrido la fecha.

Seleccione evidencia actual/aprobada/en vigor del gestor documental, indique motivo y confirme con contraseña. Se comprueban los bytes del archivo y se fijan código/título/versión/ID/SHA-256 en la entrada. Una evidencia aprobada no prueba por sí sola que el simulacro se ejecutó ni que se cumplieron objetivos.

## RTO y RPO: objetivos, no mediciones

Se valora la aplicabilidad de cada uno por separado: aplicable, no aplicable justificado o pendiente. Indique definición, reloj/hitos, fuente y criterio; si no es aplicable o está pendiente no se admite valor numérico. «Pendiente» no equivale a «no aplicable» ni a conformidad.

RTO: tiempo objetivo para recuperar el servicio, expresado en minutos, positivo si aplica. Ejemplo local de diseño: 30 min desde indisponibilidad constatada hasta restauración verificada del SIL en entorno aislado. No es un límite predeterminado por ISO: debe justificarse en el plan del laboratorio.

RPO: pérdida temporal máxima admisible de datos, también en minutos. Puede ser cero si ese es el objetivo real. Defina cómo se comparará el último dato recuperable/verificado con el hito de interrupción. No confundir tiempo de restauración con antigüedad/pérdida de datos. Esta fase conserva objetivos; no recoge todavía medidas reales ni calcula cumplimiento.

## Reprogramar, corregir y retirar

Seleccione el código existente, cambie las fechas actuales y documente causa, riesgo y seguimiento de la reprogramación. Siempre se conserva el par original y cada revisión anterior. Incluso volver a las fechas originales exige justificar el cambio respecto a la revisión previa. Revisar datos de un plan ya reprogramado exige conservar/reafirmar su justificación en la nueva entrada.

Una fecha original mal introducida se corrige mediante la operación admin específica: fuente histórica, evidencia, confirmación e impacto, sin sobrescribir el primer valor, firmas o PDF previos. Puede corregir una o ambas fechas originales, sin alterar fechas actuales/objetivos/alcance. Cambia original aplicable y marca evaluaciones anteriores para nuevo cotejo/revisión; no borra demoras históricas. Código sigue inmutable: un error de identidad exige conciliación, sin duplicar población. Retirar no excluye automáticamente ni debe ocultar un simulacro no realizado. Reactivar exige nueva declaración admin sin revivir versión antigua.

## Consultar y exportar

Seleccione un periodo de hasta 366 días y pulse Consultar. La cohorte se forma por vencimiento ORIGINAL de revisión/cierre, no por fecha reprogramada, alta o ejecución prevista. Se muestran también anteriores/posteriores y retiradas. No se ocultan por falta de ejecución. Un vencimiento pasado significa que se debe contrastar la revisión/cierre, no que el sistema haya demostrado incumplimiento o ausencia de ejecución.

Ejemplo: ejecución original 10/10 y revisión original 20/10; reprogramación a 10/11 y revisión actual 20/11. El plan sigue en la cohorte de octubre; aparece como anterior al consultar noviembre. La reprogramación no borra el vencimiento original.

Los recuentos son declaraciones locales de planes, retiradas incluidas, no el denominador de I-11; no incluyen activaciones reales ni acreditan programación completa, ejecución/no ejecución, cierre o recuperación. Esta pantalla no reconstruye cómo se veía el registro a una fecha pasada: muestra versiones actuales con historia conservada.

Puede desplegar cada ficha e historial y descargar inventario/seguimiento o ficha individual en PDF A4. Incluye emisor/centro, fecha/captura, periodo y regla de cohorte, estado de programación, objetivos, pendientes, historia, motivos y evidencias fijadas. Los recuentos generales del PDF corresponden al inventario completo de la consulta, aunque se imprima una ficha. Se revalidan permisos/fuentes después de generar y se auditan los bytes exactos antes de entrega. No es firma digital ni certificado ISO, ni custodia definitiva de archivo. La lectura no recertifica bytes o vigencia de evidencias históricas.

## Evaluación y límites

Desde esta pantalla se accede a «Ejecución, medidas y revisión» (/continuity/drills/evaluations), con hechos/no ejecución, hitos y medidas RTO/RPO, evidencias y revisión/cierre documental autenticado; consulte SIMULACROS_EJECUCION_I11_USO.md. Debe cumplimentarse y validarse con fuentes reales, y completarse la evaluación/conciliación de activaciones reales con vencimientos originales y anteriores/abiertos. Validar población, reglas, configuración institucional y custodia antes de calcular I-11. IND-CIT-EVAL-001 2.1 sigue como especificación en borrador: no se inventa aprobación ni metas.
