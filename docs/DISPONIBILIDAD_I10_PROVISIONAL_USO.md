# I-10: indisponibilidad técnica provisional

31/10/2026. Regla `I10-TEC-1.0`, basada en IND-CIT-EVAL-001 2.1 BORRADOR aportado como especificación, no aprobado institucionalmente. No se han realizado en nombre del laboratorio las comprobaciones reales, aceptación de procedimientos, metas, responsables ni custodia.

## Acceso y permisos

Continuidad → prestaciones críticas/calendario → interrupciones y alternativas → **I-10 · indisponibilidad técnica provisional**, ruta `/continuity/i10`. Sin otra entrada duplicada en el menú lateral.

Requiere autenticación y lectura actual de Calidad y Documentos. Guardar exige edición+aprobación de Calidad, lectura de Documentos, contraseña actual, motivo y evidencia aprobada/actual/en vigor con bytes verificados. PDF requiere lectura e impresión de ambos apartados y revalida permisos/fuentes tras renderizar. Tener permiso de aprobación no aprueba institucionalmente el indicador.

Seleccionar desde/hasta (1-366 días) y Consultar. El corte UTC queda fijado al minuto de la consulta, visible en pantalla: no avanza por el mero paso del tiempo. «Consultar / actualizar corte» genera otra observación temporal; guardar/PDF usan exactamente el corte mostrado. Fechas modificadas bloquean guardar/PDF hasta reconsultar. Los cálculos anteriores no cambian. Se muestran fuentes ACTUALES recortadas al corte: **no es reconstrucción de cómo estaban los registros en una fecha pasada**.

## Qué mide

La fórmula aportada es tiempo no disponible / tiempo de servicio planificado ×100: mide **INDISPONIBILIDAD**, no porcentaje de disponibilidad. No interpretar un 3% como un servicio disponible solo el 3%. No se muestra un complemento 100−x como indicador formal ni se suman/promedian porcentajes de prestaciones distintas.

Por prestación:

- D: unión de ventanas planificadas transcurridas hasta el corte, recortadas por periodo, vigencia, excepciones declaradas y horario Madrid. Tiempo real UTC: no se inventan festivos ni se ignoran cambios de hora. D=0 o calendario retirado/no actual/ambiguo no dan 0% ni 100% conforme.
- Bruto: unión de los intervalos declarados de interrupción dentro de D, sin duplicar solapamientos.
- Neto: unir después de restar, a cada episodio individual, solo sus alternativas autorizadas, eficaces y de alcance completo con evidencia. Otra causa simultánea sigue contando.
- Neto no planificado y neto planificado se desglosan; pueden solaparse entre sí, **no sumarlos**. La unión combinada ya evita duplicidad.
- Tasas bruta/neta/neta no planificada: minutos de cada componente / D ×100, hasta cuatro decimales. Siempre provisionales sobre universo conocido.

El número de episodios no planificados se presenta aparte del tiempo. Política técnica provisional a aceptar/versionar: contar identidades de episodios activos iniciados en días civiles del periodo antes del corte; separar cuántos afectan el horario planificado y los anteriores que siguen afectándolo. Un mismo episodio no se multiplica por sus franjas. Dos causas distintas no se vuelven una sola identidad porque solapen. Los retirados conservan identidad/firma y quedan visibles; su retirada factual no acredita una exclusión institucional legítima automáticamente.

Fin no confirmado se recorta al corte; no se inventa recuperación. Avería de equipo, alarma ambiental o cierre administrativo de contingencia no crean automáticamente una interrupción de prestación.

Ejemplo: D=480 min. Una interrupción 09:00-12:00 y otra 10:00-13:00 dan 240 min brutos (50%), no 360. Si una alternativa compensa solo la primera entre 10:00-12:00, la segunda mantiene indisponibilidad de 11:00-13:00: quedan 180 min netos (37,5%). No puede descontarse esa alternativa de ambas causas.

## Consulta previa y declaración

La consulta previa muestra minutos y episodios conocidos, pero **bloquea tasas por falta de declaración guardada**. No reutiliza automáticamente firmas de capturas anteriores. Esto evita que cero episodios aparezca como un 0% favorable sin contraste.

Para conservar un cálculo, identificar maestro/fuentes/alcance/límites, omisiones/retiradas/cambios/acciones y valorar **todas** las prestaciones conocidas. No marcar contrastes no realizados. Las casillas nacen sin marcar; ni la aplicación ni las pruebas técnicas acreditan completitud del laboratorio.

Se puede conservar una captura bloqueada, con los pendientes explícitos. Solo se habilitan tasas en el resultado guardado de una prestación si hay contraste declarado de maestro y esa prestación, D>0, calendario/fuentes vigentes, episodios cotejados con su revisión, clasificación resuelta y alternativas/ausencia valoradas. Evidencia fuente con metadata cambiada/inválida bloquea componentes; para fuentes computables se verifican también bytes al guardar. La evidencia propia de la captura siempre se verifica al guardar.

Con maestro/prestación declarados contrastados y fuentes completas según controles locales, cero episodios da 0% **provisional**, no comprobación externa ni aprobación institucional. Un caso/intervalo sin resolver no se convierte en cero. Retirados o calendario fuera de vigencia se muestran, sin inventar un denominador vigente. No modificar aquí hechos/calendarios: corregirlos en sus pantallas con el circuito de historia/evidencia correspondiente.

## Historial y PDF

«Firmar y conservar cálculo PROVISIONAL» guarda periodo/corte, versión y texto exacto de reglas, fuente técnica segura, IDs/firmas/intervalos, declaración, resultado, evidencia, autor/firma real y motivo. No copia causas clínicas ni textos libres de pacientes/estudios/alternativas del expediente nativo. No introducir identificadores de pacientes en la declaración.

Cada captura es inmutable: no editar/borrar, corregir mediante otra captura conservando la anterior. Fuente/reglas coincidentes o desactualizadas se indican separadamente; los resultados antiguos no se recalculan al abrirlos ni se recertifican documentos antiguos. El historial muestra las tasas FIJADAS de cada captura; la consulta previa seguirá sin reutilizar su aprobación/contraste automáticamente. No sumar periodos solapados.

PDF de consulta previa o de cálculo histórico seleccionado: centro, periodo/corte/emisión, autor, reglas en castellano, declaración/evidencia fijadas si procede, minutos/tasas/bloqueos, episodios/retirados, alternativas e intervalos UTC de las uniones. Historia y contenido guardado se contrastan con auditoría HMAC; los bytes exportados tienen huella auditada y no se entregan ante concurrencia/revocación/fallo de firma. No es firma digital incrustada, cifrado del PDF ni custodia definitiva. Los PDF de interrupciones/calendario siguen siendo fuentes de detalle independientes, no se reescriben.

## Reservado al laboratorio

Comprobar cartera/maestro completo, horarios/excepciones, causalidad y hechos, ausencia de episodios, clasificación, alcance/autorización/eficacia de alternativas, evidencia real y legitimidad de retiradas; aceptar/versionar regla de recuento y corte. Definir responsables, frecuencia, metas/alertas, procedimientos/independencia, aprobación/entrada en vigor y custodia. Las pruebas automatizadas no sustituyen esas comprobaciones. No se crean metas, indicadores institucionales ni liberación clínica automáticamente.
