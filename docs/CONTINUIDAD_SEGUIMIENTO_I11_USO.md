# Continuidad: seguimiento conjunto y bases de activaciones

30/10/2026. Versión técnica 1.1; concordancia 1.19. Registro local de preparación de I-11, no indicador ni aprobación institucional.

## Acceso y alcance

Continuidad > Seguimiento conjunto y bases de activaciones, ruta /continuity/followup. Lectura: sesión/cuenta activa no bloqueada y permisos actuales de Calidad y Documentos. Registrar/revisar base: edición y aprobación de Calidad, lectura documental, evidencia y contraseña actual. PDF: impresión de ambas. Retirada/reactivación: solo administrador, con motivo/evidencia, conservando original e historia; retirar no excluye automáticamente de un indicador ni revive otra versión.

La pantalla distingue ACTIVACIONES reales de SIMULACROS; no crea una copia de las activaciones ni planes ficticios para representarlas. No modifica episodios, estudios, procesamiento manual, próximos plazos nativos, planes o indicadores. La fuente observada de activación contiene número/ID, revisión/estado, fechas nativas y conteos de estudios/manuales/pendientes; no consulta ni copia contenido clínico, causas/comunicaciones ni referencias seudonimizadas de pacientes. La coincidencia se limita a esos metadatos/conteos y no certifica la integridad clínica del expediente.

## Consulta conjunta

Seleccione Desde/Hasta (máximo 366 días) y pulse Consultar. Se mantienen visibles todos los grupos: original que vence en periodo, anteriores, posteriores y sin original, incluidas cancelaciones/retiradas. La cohorte usa exclusivamente el vencimiento ORIGINAL documentado de revisión/cierre. No se forma por alta, activación, cierre o próxima revisión. Sin original es una brecha, no una exclusión ni una fecha inventada.

Ejemplo: activación de 10/10, original de revisión/cierre 20/10, próxima revisión nativa 31/12. Debe acreditarse 20/10 mediante fuente original. No se adopta 31/12. Si se reprograma el plazo actual a 20/11, sigue en octubre y aparece como anterior al consultar noviembre. Un estado cerrado/cancelado no convierte el caso en recuperación satisfactoria ni lo excluye automáticamente.

En Simulacros se muestran resúmenes de sus fuentes: programación, hechos/no ejecución, RTO/RPO, revisión conservada y actualidad. Para editar o imprimir su historial íntegro use Programación/Ejecución y evaluación. No se duplican esos registros ni se suman sus filas con las activaciones como un denominador validado.

## Declarar la base de una activación

1. Seleccione un episodio ya existente. Sin base, las fechas se dejan vacías: no se preselecciona próxima revisión.
2. Contraste y declare el vencimiento ORIGINAL de revisión/cierre, su fuente histórica (código/versión/fecha/ubicación) y valoración. Primera firma fija el original: revise la fecha y la evidencia antes de firmar. No puede preceder al día local Madrid de activación. Si no se conoce, conserve el caso sin original documentado; no use una estimación.
3. Declare plazo ACTUAL. Puede copiar explícitamente el original. Si difiere o cambia frente a una revisión previa, explique reprogramación, riesgo y seguimiento. No actualiza el campo nativo NextReviewAt.
4. Refiera plan/protocolo y alcance/objetivos aplicables en la fecha real. RTO/RPO se valoran por separado: aplicable con objetivo numérico, no aplicable justificado o pendiente. Defina reloj/hitos/fuente. RTO positivo; RPO puede ser cero como objetivo. No aplicable/pendiente no admite valor numérico. Son objetivos declarados, NO medidas ni resultados.
5. Seleccione evidencia actual, aprobada/en vigor del gestor documental. Se comprueban bytes y se fijan código/título/versión/ID/SHA-256. Evidencia actual no demuestra por sí sola el plazo/objetivo histórico: debe justificarse con la fuente original.
6. Responsable/seguimiento, motivo y contraseña actual. Firma añade entrada inmutable autenticada. Una firma posterior al vencimiento original se advierte, sin convertirla en registro prospectivo/puntual.

Para revisar, seleccione la base y añada nueva declaración; el original no se sobrescribe. Retirar requiere administrador y conserva fechas/entradas. Reactivar requiere nueva declaración administrativa, sin revivir una versión anterior. Un error factual del original se tramita en la operación admin específica: corrección firmada con fuente, evidencia e impacto, conservando primero registrado, valor corregido y cohortes. No cambia fecha actual/objetivos ni revalida evaluaciones anteriores. Consulte CORRECCION_ORIGINAL_ACTIVACIONES_USO.md. No es una prórroga ni sobrescritura del original.

## Cambios en la fuente y pendientes

Cambios nativos de revisión/estado/fechas o conteos/conciliación marcan que la fuente ya no coincide con la instantánea de la base. No se aplican silenciosamente a la historia. Reconsulte, contraste y firme nueva revisión si procede; la anterior permanece. Una evidencia no actual/vigente o metadata cambiada también requiere revisión, sin borrar el original.

El estado cerrado nativo y su fecha NO acreditan revisión I-11 ni mediciones RTO/RPO. Las actividades manuales pendientes se muestran como conteos; deben gestionarse en el expediente nativo. La base nueva no cierra ni concilia dichas actividades. La evaluación auténtica se documenta y contrasta en Recuperación de activaciones reales, no se deduce aquí: no se calculan porcentajes, éxito global ni liberación clínica.

## PDF y trazabilidad

PDF conjunto: activaciones con su base/historia y resumen identificado de simulacros, sin duplicar sus expedientes completos. PDF individual: base de la activación, fuente nativa actual, fuentes fijadas e historia íntegra/motivos. Centro/emisor/captura/periodo, regla de cohorte, brechas, originales/actuales, objetivos (no medidas), estados, firmas reales, ID/versiones/huellas. Se revalidan permisos y fuentes tras render y se auditan bytes exactos antes de entregar. Una variación exige reconsultar.

Las referencias conservadas no recertifican archivos históricos como actuales. El PDF no es firma digital/certificado ISO, ni custodia definitiva automática ni reconstrucción del estado del registro a una fecha pasada.

## Recuperación y validación pendiente

Conciliación conjunta de casos/fuentes/brechas desde el botón específico (/continuity/reconciliation): declaraciones y capturas por periodo, contraste individual y de maestro/omisiones, revisiones con limitaciones e historia HMAC/PDF. Guía CONTINUIDAD_CONCILIACION_I11_USO.md. No convierte el inventario conocido en población completa ni aprueba/calcula I-11.

Desde esta página se accede a Recuperación, medidas y revisión de activaciones reales (/continuity/recovery); consulte ACTIVACIONES_RECUPERACION_I11_USO.md. Esta consulta de bases no lee ni certifica automáticamente sus evaluaciones: deben contrastarse en ese expediente. Cumplimentar y validar fuentes/originales/objetivos históricos, heredados sin original y errores factuales por circuito formal, hechos/medidas y decisiones/comunicaciones/conciliación, con desempeño separado del cierre documental. Validar población completa, seguimiento conjunto, reglas/configuración institucional y custodia antes de I-11. El cuadro 2.1 sigue en borrador sin aprobación inventada.
