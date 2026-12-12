# Ejecución y evaluación de simulacros

30/10/2026. Versión técnica 1.0. Registro local, no indicador institucional I-11 ni certificado de conformidad.

## Acceso

Continuidad > Programación de simulacros > Ejecución, medidas y revisión. Ruta /continuity/drills/evaluations. Sesión y lectura vigente de Calidad y Documentos. Registrar/corregir hechos exige edición y aprobación de Calidad; revisar exige aprobación de Calidad, siempre con lectura documental y contraseña actual. PDF exige impresión de ambas. Retirar una revisión exige administrador, evidencia y motivo; no borra hechos ni revive otra revisión. No se exige automáticamente otro firmante: si autor de hechos y revisor coinciden, se advierte que no acredita revisión independiente; aplicar el procedimiento institucional sobre competencia/separación de funciones.

## Plan y cohorte

Primero debe existir un plan actual, no retirado y con evidencia actual/aprobada/en vigor. Los hechos fijan su revisión exacta, objetivos/relojes y referencia documental; no heredan silenciosamente objetivos futuros. Las fechas originales de programación y revisión/cierre permanecen inmutables. El periodo usa el vencimiento ORIGINAL e incluye anteriores/posteriores y retirados, no solo realizados o cerrados. Se muestran también planes sin hechos: no presumir que se ejecutaron ni que no se ejecutaron.

La pantalla advierte si el plan fijado se registró después del inicio/decisión. Ese registro no demuestra programación prospectiva ni autorización de objetivos retrospectivos: contraste plan/evidencias históricas y explique la aplicabilidad real. La firma del plan y su aprobación documental actual no sustituyen ese contraste.

## Registrar hechos

Seleccione plan y «Registrar hechos/corrección». Declare pendiente, en curso, realizado o no realizado. Registre la fecha de constatación/decisión real. Para en curso y realizado, indique inicio real; solo realizado tiene fin confirmado. No se admiten hechos futuros ni horas incoherentes. En Madrid, horas repetidas requieren elegir UTC+02 o UTC+01 según evidencia; inexistentes se rechazan. Se conservan local/desplazamiento/UTC y las duraciones usan tiempo UTC real.

Documente resultado/limitaciones o causa de no ejecución/pendiente, decisiones y comunicaciones, responsables y acciones, fuentes de hitos y valoración de medidas presentes/ausentes. Sin pacientes ni identificadores clínicos. Seleccione evidencia actual/aprobada en el gestor documental: se verifican bytes y se fija código/versión/ID/SHA-256.

Al corregir, se añade una revisión de hechos completa y se invalida la revisión documental activa. El resultado previo, incluido un incumplimiento, sigue en el historial. Cambiar a no realizado/pendiente limpia horas y medidas solo de la nueva declaración; nunca de la historia.

## Medidas RTO/RPO

Marque una medida solo si existen hitos/evidencia y el objetivo es aplicable en el plan fijado. Confirme relojes, alcance y objetivos aplicables en la fecha del simulacro; explique las fuentes. La aplicación calcula los minutos, no acepta un resultado numérico introducido en sustitución de hitos.

- RTO: hito inicial según reloj del plan hasta recuperación del servicio verificada. Ambos dentro de la ejecución observada. Ejemplo: 09:00 a 09:20 = 20 min, frente al objetivo local de 30 min.
- RPO: referencia temporal de pérdida menos fecha/hora del último dato recuperable VERIFICADO. Este dato puede preceder al inicio; nunca ser posterior a la referencia. No usar el tiempo de restauración ni solo la fecha de creación del backup. Ejemplo: referencia 09:00, último dato verificable 08:50 = 10 min de pérdida; con objetivo cero, resultado fuera de objetivo aunque el RTO se cumpla.
- Ausencia de medida es «no medido», no cero. RPO cero requiere hitos iguales y evidencia, no una casilla vacía. No realizado/pendiente no admite medidas ficticias. No aplicable se conserva separado, no se convierte en éxito.

La comparación es exclusivamente con el objetivo FIJADO. No es conclusión global del simulacro, autorización de actividad clínica ni indicador I-11.

## Revisar y cerrar documentalmente

Seleccione «Revisar hechos actuales». Indique fecha real declarada de revisión, criterios/comunicaciones cotejados, impacto/brechas/acciones, conciliación y conclusión; referencia documental y contraseña. No puede preceder a la constatación de hechos. La fecha de firma del sistema se guarda separada y no se puede retrofechar.

«Requiere seguimiento» permite dejar pendientes explícitos. «Cierre documental revisado» requiere realizado o no realizado; en curso/pendiente no se cierran. Si fue realizado, la aplicabilidad RTO/RPO debe estar resuelta y deben existir medidas de todos los objetivos aplicables. Un resultado fuera de objetivo NO se oculta ni se transforma en éxito: se documenta su valoración, impacto y acciones. No realizado revisado/cerrado sigue siendo no realizado y no medido, nunca recuperación satisfactoria.

Se informa si la FIRMA de revisión está dentro o después del vencimiento ORIGINAL FIJADO en sus hechos, además de la fecha declarada. Inicio real se contrasta por días Madrid con ejecución ORIGINAL FIJADA, no con fechas corregidas después ni hora prevista inventada. Una corrección factual posterior en Programación invalida actualidad y exige cotejo/revisión, sin homologar demoras de los hechos/firmas antiguos. Consulte CORRECCION_ORIGINALES_SIMULACROS_USO.md. No es cálculo I-11 ni reconstrucción de cierre histórico.

Cambiar la revisión del plan obliga a un nuevo cotejo de hechos (campo de valoración del cambio) y nueva revisión. No cambiar objetivos a posteriori para suavizar fallos. Plan retirado o fuente no actual impiden nuevas declaraciones/revisiones normales, pero conservan todo. Una retirada de revisión por admin elimina solo su actualidad: no recupera otra revisión antigua.

## PDF e historial

Descargue expediente individual o consulta completa. PDF A4 con centro/emisor, captura y periodo, cohorte original, límites, hechos, hitos/unidades, medidas/objetivos, incumplimientos, decisión documental, fechas declaradas y firmas reales, fuentes fijadas y toda la historia/motivos. Las fuentes históricas no se recertifican como archivos actuales. Los permisos y fuentes se revalidan después de render y se auditan los bytes exactos; cambios exigen reconsultar. No es firma digital ni certificado ISO ni custodia final automática.

## Pendiente de I-11 institucional

Cumplimentar/validar con operadores y fuentes reales, objetivos históricos, criterios/hitos, competencia y separación de funciones conforme al PNT. Completar evaluación y conciliación de activaciones reales con simulacros por vencimiento original y seguimiento de anteriores/abiertos. Validar población, configuración institucional y custodia antes de porcentaje/metas. El cuadro 2.1 continúa como especificación en borrador sin aprobación inventada.
