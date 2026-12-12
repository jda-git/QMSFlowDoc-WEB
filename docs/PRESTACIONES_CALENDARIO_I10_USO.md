# Prestaciones críticas y horario planificado

Versión 1.0, 30/10/2026. Acceso: Continuidad y contingencias > Prestaciones críticas y horario planificado. Ruta `/continuity/service-calendar`.

## Finalidad y límites

Declarar las prestaciones críticas y su calendario de servicio planificado, como fuente local preparatoria de I-10. Una prestación no es un equipo: una avería no implica necesariamente indisponibilidad si existe una alternativa autorizada y efectiva. Este módulo NO consulta averías/alarmas ni las transforma en interrupciones asistenciales; tampoco considera el cierre de una contingencia como recuperación efectiva.

No modifica el catálogo/estado oficial de Cartera, Métodos, Equipamiento o Contingencias. Referencia el código, versión y ubicación del maestro de cartera/horario y fija una evidencia documental. El código local debe conciliarse con el maestro: la aplicación no detecta que dos códigos distintos sean alias de una misma prestación clínica.

Los minutos son PLANIFICADOS según la última declaración local y el rango consultado. No son tiempo disponible observado, porcentaje I-10 ni denominador institucional validado. El catálogo puede estar incompleto; cero registros o cero minutos no demuestran ausencia de actividad ni disponibilidad completa. No hay suma global entre prestaciones ni creación de metas/indicadores.

La consulta usa la última declaración activa y su vigencia declarada, no reconstruye cómo estaba el calendario aprobado en una fecha histórica. Una revisión cargada después puede cambiar la planificación consultada para un periodo anterior. Se conservan todas las versiones para cotejo, pero no se elige retrospectivamente una favorable.

## Registrar una prestación

1. Cotejar el maestro de Cartera/ANX-CIT-008 y la fuente institucional de horario, incluyendo turnos, vigencia y festivos/excepciones. Preparar una versión documental actual, aprobada y en vigor en el gestor.
2. Elegir «Nueva prestación», código único, nombre, ámbito y criticidad. El código se normaliza a mayúsculas, admite 2-80 letras/números/punto/guion/subrayado y es inmutable. No copiar datos de pacientes.
3. Identificar el maestro (código/versionado/ubicación) y responsable/seguimiento. No dar por aprobado un catálogo por introducir esta referencia.
4. Declarar vigencia desde/hasta, ambas fechas civiles inclusivas, y revisión prevista no vencida y no anterior al efecto. Se admite planificación futura, expresamente etiquetada como tal. La vigencia máxima de 3660 días es un límite técnico, no recomendación normativa.
5. Añadir franjas semanales con día, inicio, fin y, si corresponde, «fin al día siguiente». Se admiten de 1 a 64 franjas, de duración positiva y hasta 24 horas cada una; son límites técnicos. Dos franjas pueden tocarse, pero no solaparse ni duplicarse, incluso al cruzar el límite semanal.
6. Añadir las fechas de día completo en que no se prevé servicio (por ejemplo, cierres/festivos declarados en la fuente). Indicar justificación y referencia de las excepciones. No se importan ni deducen festivos nacionales/autonómicos/locales. Fechas únicas dentro de la vigencia; máximo técnico 1000.
7. Seleccionar evidencia actual/aprobada/en vigor, motivo y responsable/seguimiento, y confirmar con contraseña propia. La ficha queda como declaración local firmada, no como indicador o aprobación de disponibilidad real.

El archivo de evidencia se coteja por SHA-256 al registrar. Se exige versión actual, no candidata, con aprobación identificada/fecha, efecto vigente, sin autorización urgente ni revisión vencida. Se conservan código, título, versión, ID y huella. En consultas posteriores se cotejan metadata/vigencia, no se recertifican los bytes del archivo. Si cambian esos datos o la evidencia deja de estar actual, la proyección queda pendiente hasta cotejo/nueva revisión.

## Ejemplos de franjas

- Servicio de lunes a viernes de 08:00 a 15:00: añadir una franja por cada día, sin marcar fin al día siguiente.
- Turno de viernes 22:00 a sábado 02:00: viernes, 22:00, 02:00, con fin al día siguiente. Una consulta limitada al sábado mostrará solo 00:00-02:00; la del viernes solo 22:00-24:00.
- Día completo: 00:00 a 00:00 y fin al día siguiente. Sin esa marca, la duración cero se rechaza. Para servicio 24/7 se declaran siete franjas, no una que dure más de 24 horas.
- Excepción declarada para un sábado: elimina el servicio de ese día civil, incluida la parte del turno que empezó el viernes; no elimina la parte del viernes.

Las excepciones actuales son de día completo. Un cierre parcial o una variación aislada de horario requiere una fuente/calendario expresamente conciliados; no utilizar un cierre de día completo para simular una interrupción no planificada de dos horas.

## Consulta temporal y cambios de hora

Seleccionar desde/hasta y pulsar Consultar. Por defecto se muestra el mes actual de Madrid. El rango de 1-366 días es un límite técnico de consulta. Las fechas son civiles de **Europe/Madrid**, no la zona del servidor o del navegador. La referencia horaria está explícita en web/PDF.

Las franjas se recortan por vigencia, rango y excepciones declaradas. Los intervalos son semiabiertos [inicio, fin), por lo que una frontera común no se cuenta dos veces. También se consideran los fragmentos de un turno que empezó el día anterior. Las horas locales resueltas se convierten a UTC y la duración se obtiene por tiempo transcurrido real.

Un domingo completo con adelanto de hora puede tener 23 horas reales; con retraso, 25. Si un extremo cae en una hora local inexistente o repetida/ambigua, la aplicación NO escoge una interpretación automáticamente: muestra el tramo a contrastar y deja el total completo sin calcular. Los demás tramos resueltos pueden seguir visibles, pero no deben sumarse como un total completo. La institución deberá resolver/documentar ese calendario; este módulo no ofrece aún un selector de desplazamiento UTC para ese extremo.

Las reglas de zona son las disponibles en el sistema al consultar. Si cambian las reglas o el maestro, se deben revisar las consultas y configuración; no se certifica una previsión futura como disponibilidad observada.

## Lectura de la ficha

Se muestran calendario conservado, vigencia/revisión, excepciones, fuente actual o pendiente, minutos planificados locales y todos los tramos resueltos con inicio/fin Madrid, inicio/fin UTC y minutos. La tabla es desplazable y no recorta filas. También se muestran avisos de periodo aún abierto, efecto futuro, calendario/evidencia pendiente, cero planificación o extremos temporales no resueltos.

«Fuente actual» se refiere a la declaración/documentación controladas, no a servicio observado ni a que haya demanda asistencial en cada minuto. Un calendario futuro puede estar documentado, pero sigue siendo planificación. Un calendario retirado o con fuente/revisión no actual no se usa como vigente para producir el total.

## Revisiones y retirada

Seleccionar una prestación existente carga una COPIA del calendario para registrar una nueva revisión. Añadir/quitar franjas o excepciones solo modifica esa nueva declaración hasta firmarla; las anteriores permanecen intactas. El código no cambia. Si un alta fue errónea, no se borra: se documenta corrección/revisión o retirada.

Solo el administrador puede retirar o reactivar después de una retirada, con evidencia, motivo, seguimiento y contraseña. La retirada no reactiva un calendario anterior. Reactivar requiere registrar una nueva declaración explícita; no borrar la retirada. La retirada de este inventario no retira por sí misma la prestación de la Cartera oficial.

No se firman cambios sobre una consulta desactualizada: si cambia la fuente o la revisión, se debe actualizar y cotejar de nuevo. Cambiar el rango sin pulsar Consultar bloquea la firma para evitar confundir el periodo mostrado. La exportación utiliza siempre el rango de la consulta mostrada, no selectores aún sin consultar.

## Permisos, PDF y trazabilidad

Lectura: cuenta activa/no bloqueada y permisos actuales de Calidad y Documentos, igual que el ámbito de Continuidad. Registro: edición y aprobación de Calidad más lectura documental. PDF: impresión de Calidad y Documentos. Retirada/reactivación: administrador. La ruta exige autenticación antes de cargar el componente.

Las entradas, identidad, secuencia y cabecera ligada a la última entrada se contrastan con auditoría HMAC. No se confía en roles antiguos del navegador ni se permite editar/borrar originales. Se debe mantener la clave protegida fuera de la base y custodia/ACL/copias conforme al procedimiento institucional.

Se puede descargar el inventario local completo con su consulta temporal, o la ficha con tramos e historial. El PDF identifica centro, emisor, captura, rango civil, zona, estado, versión técnica, huella, calendarios/evidencias y todas las revisiones/retiradas. Se revalidan permisos/historiales/fuente después del render y se audita el SHA-256 de los bytes exactos antes de entregar. No es firma digital ni certificado ISO. SERV-CAL es un identificador técnico, no equivalencia aprobada de un registro institucional.

## Interrupciones y validación pendiente

Desde esta página se accede a «Interrupciones por prestación y alternativas», implementado en /continuity/service-disruptions. Permite declaraciones/revisiones firmadas de intervalos, clasificación, vínculo opcional a contingencia y alternativas con autorización/eficacia/alcance, con uniones locales y PDF. Consulte PRESTACIONES_INTERRUPCIONES_I10_USO.md. Antes de calcular I-10 siguen pendientes población completa, calendario aprobado al corte, contraste de hechos, fuentes y reglas, aprobación/configuración institucional y custodia. No inferir continuidad desde una simple alternativa declarada.
