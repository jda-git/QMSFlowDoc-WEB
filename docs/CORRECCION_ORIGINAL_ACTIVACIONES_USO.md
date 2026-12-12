# Corrección factual del vencimiento original de activaciones

30/10/2026. Circuito local 1.1, concordancia 1.19. Solo activaciones reales; no habilita correcciones de originales de simulacros, originales CAPA u otros módulos. No calcula I-11 ni sustituye la aprobación institucional del procedimiento.

## Error factual frente a reprogramación

Error factual: la fuente histórica ya establecía una fecha, pero al registrar la base se transcribió otra. Debe acreditarse con código/versión/fecha/ubicación y evidencia. Reprogramación: después se acuerda otra fecha; use revisión ordinaria y fecha ACTUAL, sin cambiar el original. Una base incorrecta no se soluciona retirándola, borrándola o creando otro episodio para mejorar la puntualidad.

La primera fecha registrada permanece en su registro original y auditoría. La corrección añade una entrada firmada ligada a la base activa, con original corregido, motivo, evidencia e impacto. El original aplicable a la consulta actual se obtiene de esa historia autenticada; no se sobrescribe el primer valor ni los originales fijados en hechos/revisiones anteriores. Las consultas no son reconstrucciones a un corte pasado.

## Quién y condiciones previas

Solo cuenta Administrador activa/no bloqueada, con permisos actuales de edición/aprobación de Calidad y lectura documental, contraseña actual y evidencia actual/aprobada/en vigor cuyos bytes se verifican. La base debe existir, estar activa y coincidir con fuentes operativas/documentales actuales. Si cambió estado/conciliación/metadata documental, coteje mediante revisión ordinaria primero, sin cambiar el original. Una base retirada no se corrige ni reactiva implícitamente.

La aplicación registra la identidad y firma real, pero no impone doble firma ni acredita independencia/competencia del corrector. El laboratorio debe aprobar quién puede autorizar, si exige revisión independiente y cómo custodiar y comunicar la rectificación según su PNT. No se afirma que esta operación aislada certifique cumplimiento ISO.

## Paso a paso

1. Continuidad > Seguimiento conjunto y bases, /continuity/followup. Consulte el periodo y abra el episodio. Revise historia, fuente y el original PRIMERO registrado/aplicable ACTUAL.
2. En el formulario seleccione la activación y «Corregir error factual del original (admin, no prórroga)». No aparece para usuarios no admin ni bases retiradas.
3. Introduzca original CORREGIDO, distinto del aplicable actual y no anterior al día civil Madrid de activación. Se puede corregir hacia atrás o adelante, incluso volver al primero si hay otro error acreditado: ninguna corrección previa se borra.
4. Describa fuente del plazo correcto y contraste histórico; error factual y por qué no es prórroga. Seleccione la evidencia documental aprobada pertinente, no un archivo sin relación que solo formalice la firma.
5. La fecha ACTUAL permanece intacta. Valore explícitamente su diferencia con el original corregido cuando difieren; esto no acuerda una reprogramación. No se permiten cambios simultáneos en fecha actual, objetivos RTO/RPO, alcance o responsable. Si proceden, gestione una revisión ordinaria separada después.
6. Documente impacto en cohortes anterior/nueva, plazos/puntualidad, revisiones y PDF/indicadores ya emitidos, comunicaciones, responsables y acciones. Si existe un informe institucional emitido, tramitar su rectificación y custodia en el circuito autorizado, no reemplazar silenciosamente el archivo.
7. Confirme expresamente que es error factual acreditado y no prórroga. Motivo general de entrada y contraseña actual, luego Firmar y conservar. Reconsulte si la fuente cambió: una firma sobre datos desactualizados se rechaza sin parcial.
8. Revise el historial y exporte PDF de la ficha. Se ven el primer valor, el corregido, sus cohortes, firma real, evidencia/huella, impacto y base anterior ligada. Las retiradas y reactivaciones posteriores conservan el original corregido y toda su historia.

## Ejemplo y efecto en recuperación

Se registró 20/10/2026, pero el acta original demuestra 20/11/2026. Una corrección justificada conserva 20/10, muestra 20/11 como original aplicable actual y el cambio de cohorte octubre a noviembre. La fecha ACTUAL no cambia automáticamente. No desaparece ningún caso del listado.

Una revisión de recuperación firmada realmente el 30/10 contra una base fijada con 20/10 sigue mostrando que fue posterior a ESE original fijado; corregir después no la convierte en puntual ni actual. La revisión anterior queda no actual por cambio de base. En /continuity/recovery deberá añadirse una nueva declaración completa con cotejo de la corrección y nueva revisión, sin copiar una firma antigua ni alterar las medidas históricas. RTO/RPO y fallos anteriores se conservan; el circuito no modifica el episodio nativo ni aprueba éxito global o I-11.

## Seguridad y exportación

Entrada de corrección y vínculo con base previa protegidos por auditoría HMAC, igual que identidad original, secuencia y cabecera. Edición/borrado ORM y alteraciones SQL no pasan las comprobaciones de lectura. La revisión ordinaria no admite introducir una corrección encubierta. Firma/auditoría fallida o evidencia inválida no deja entrada parcial. No requiere migración de esquema: utiliza entradas versionadas existentes, sin reescribir las anteriores.

Compatibilidad: actualizar todas las instancias que usen esta base. Después de registrar una corrección no ejecutar versiones anteriores al circuito 1.1: no reconocen este nuevo tipo de entrada y rechazan su lectura. Que no haya migración de tablas no significa que pueda degradarse solo el binario; cualquier recuperación debe planificarse junto con datos y controles de auditoría.

PDF del expediente e historial usa el formato controlado existente, con centro, identificación, captura/periodo, versión, páginas, fuentes y firmas reales. Fuente/permisos se revalidan tras generar y se auditan bytes exactos. PDF ya emitidos no se modifican: deben quedar vinculados a su eventual rectificación/custodia institucional. Un PDF de consulta no es firma digital ni evidencia automática de completitud.
