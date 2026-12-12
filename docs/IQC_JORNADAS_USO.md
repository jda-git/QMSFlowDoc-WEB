# Jornadas IQC por citómetro - circuito local provisional

Versión técnica: 1.1-jornada-citometro. Diseño I-04 de IND-CIT-EVAL-001 v2.1, aún BORRADOR. El laboratorio confirma el 29/10/2026 que **una sesión es una jornada por citómetro**, no una corrida/panel ni un resultado IQC aislado. No se crean metas o aprobaciones normativas.

## Acceso y límites

Control IQC → Jornadas programadas por citómetro, ruta `/iqc/sessions`; también desde Mejora Continua → Indicadores y desde la concordancia. Continúa marcada la entrada lateral Control IQC, sin otra entrada duplicada.

Se requiere lectura en Calidad y Equipamiento. Crear programación/hechos requiere Crear en Calidad; revisar requiere Aprobar en Calidad y contraseña actual del revisor; imprimir exige Imprimir en ambos módulos. Roles y bloqueo se contrastan contra la base vigente, no solo contra las reclamaciones de la sesión. El control de impresión se repite después del render y el PDF no se devuelve si falla la auditoría.

Este registro **no autoriza** equipos, personal, estudios o liberación de resultados. No comprueba FCS, CS&T, QC de fabricante, materiales, competencia profesional o documentos externos. No cambiará estado/aptitud del inventario. Un usuario con permiso puede declarar evidencia; el responsable debe contrastar su veracidad, integridad, programa completo y trazabilidad en las fuentes primarias. No introducir identificadores ni datos de pacientes. El nombre del centro se toma de la configuración del sistema.

Es un circuito provisional: no debe presentarse como I-04 global aprobado. Antes de utilizarlo como registro definitivo se deben validar fuentes, programa por equipo, reglas, configuración, uso del circuito de enmiendas con los operadores y custodia. Una cuenta administradora no debe borrar ni alterar directamente SQLite para corregirlo.

## 1. Programar las jornadas

Seleccione mes/año y consulte. En «Programar una jornada» indique el citómetro del inventario, fecha/hora local de inicio previsto (QC necesario antes), código y edición del PNT/programa, referencia al calendario primario y controles requeridos, uno por línea. No se presupone que solo las microesferas instrumentales basten: declare todos los controles que exige vuestro programa, incluidos analíticos cuando corresponda.

No se generan calendarios automáticos ni controles ficticios. Cada equipo/día solo admite una jornada, incluso si se cancela. Se puede registrar evidencia histórica de programación; el alta posterior a la necesidad QC se señala como retrospectiva y se debe contrastar, no convertir en una agenda prospectiva. Hay un límite técnico de 30 requisitos de control por jornada y años 2000-2100, no límites normativos.

Las fechas son horas locales `Europe/Madrid` y se conserva la zona. Se rechazan horas inexistentes/ambiguas en cambios de horario, sin adivinar desplazamiento. Jornadas nocturnas que atraviesen medianoche deben particionarse por día y validar esa regla local; un intervalo de esta jornada puede terminar como máximo a las 00:00 del día siguiente.

## 2. Registrar TODOS los intentos de QC

Abra «Ver jornada». Seleccione el control requerido, su fecha/hora, resultado documentado y referencia primaria (por ejemplo, código de registro del módulo de Equipamiento o identificador de informe de fabricante custodiado). Son referencias declaradas, no enlaces verificados automáticamente. No se copian los archivos originales ni se convierten estados del control funcional en conclusiones clínicas.

No conforme/no evaluable exige gestión y referencia. Conforme exige declarar hasta cuándo es válido según el procedimiento: **no se inventa una validez diaria ni de 24 horas**. La recuperación exige gestión, mantiene el fallo y se añade después de él. Los intentos de un mismo requisito se guardan en orden cronológico; no se admiten fechas futuras, duplicados o sobrescrituras. Declare primero todos los intentos históricos en su orden.

## 3. Declarar los intervalos asistenciales concluidos

Registre comienzo, fin y referencia al registro primario de actividad, sin pacientes. No se admiten intervalos futuros, superpuestos ni fuera de la jornada. Declare todos los intervalos, separando interrupciones, pausas de contención y renovaciones QC cuando corresponda; no omita intervalos para convertir un día en conforme.

Para cada requisito y cada intervalo, el último intento estrictamente anterior al comienzo debe ser conforme y válido hasta su fin. Si tienen idéntica marca temporal no se supone el orden ni se acredita QC previo. Un fallo/no evaluable dentro del intervalo impide conformidad; un control que caduca antes del fin tampoco cubre el intervalo. Una renovación puede documentarse separando los intervalos en el hito correspondiente. La conformidad calculada depende de la completitud y exactitud de lo declarado: no prueba ausencia de resultados liberados sin QC válido. El detalle web/PDF se ordena por fecha de ocurrencia y conserva también la fecha real de alta, para no confundir hechos retrospectivos con programación prospectiva.

## 4. Cancelar, revisar y cerrar

Una cancelación solo se admite con evidencia/justificación y fecha anterior a necesidad QC, sin ningún control ni actividad registrados. No se permite excluir un fallo cancelando después. Es una regla local conservadora que se debe validar frente al circuito real. Hasta la revisión autenticada, la cancelación no se excluye del denominador.

La revisión requiere Aprobar, contraseña actual, referencia a la evidencia completa, conclusión/gestión/impacto y confirmación expresa de haber contrastado programa, todos los intentos e intervalos. Salvo cancelación, debe haber terminado el día local. El sistema conserva su evaluación: el revisor no puede forzar «conforme». Sin controles/intervalos se conserva «no evaluable»; no significa jornada cancelada.

La revisión conserva resultado, versión del circuito, autor, fechas y conclusión. Las consultas/exportaciones posteriores **no recalculan** una revisión vigente. Los planes y hechos originales no se editan ni borran; se utiliza el circuito siguiente cuando hay un error factual o evidencia omitida.

### Enmiendas, retiradas lógicas y reapertura

Se requieren **Editar y Aprobar en Calidad**, lectura en Equipamiento y contraseña actual. Son reglas de autorización de esta aplicación, no una afirmación de que ISO imponga esos nombres de rol. No se inventa una segunda persona obligatoria: la segregación y autorización local deben validarse. La retirada lógica de un hecho erróneo requiere además el rol Administrador vigente; una reclamación de rol conservada en la sesión no basta.

1. En «Ver jornada», pulse «Rectificar» en el hecho o «Rectificar referencias/programa». Se pueden rectificar valores/fechas/evidencia del mismo tipo de hecho y las referencias/requisitos del programa. Las identidades de requisitos se conservan al cambiar sus nombres. Puede añadir un control omitido o retirar un requisito **sin controles vigentes**; no se puede retirar un requisito para ocultar sus controles. El equipo, día e inicio previsto originales no se desplazan para sacar una jornada del denominador. Si esos datos de identidad eran erróneos, documente la incidencia y resuelva su conciliación local; este circuito no autoriza excluirla de I-04 ni trasladarla silenciosamente.
2. Especifique motivo factual, alcance/impacto y referencia primaria que justifica la corrección. Confirme que no está retirando un fallo real para convertir una recuperación en un resultado inicial conforme. La aplicación conserva autor, fecha UTC, secuencia, referencias y estados antes/después. En la representación vigente, la columna de registro refleja el alta de esa representación corregida; el autor y fecha originales siguen en el historial.
3. «Retirada lógica por error» (solo administrador) deja un hecho erróneo fuera de la representación vigente, **sin borrarlo** del original/historial/PDF/auditoría. Un fallo auténtico se gestiona añadiendo recuperación y documentando impacto, no retirándolo. No se permite editar/retirar directamente una conclusión de revisión.
4. «Reabrir revisión con evidencia» conserva la revisión previa y permite incorporar evidencia histórica omitida. Los nuevos hechos posteriores a enmienda se guardan en el historial versionado, no en las tablas originales. Se admiten incorporaciones retrospectivas sin duplicar marcas de un mismo control; se recalcula la cobertura y se exige evidencia de recuperación cuando un fallo omitido antecede a un resultado conforme.
5. Toda rectificación/reapertura deja la representación **pendiente de nueva revisión**: no cuenta como conforme y una cancelación deja de excluirse hasta ser revisada otra vez. Finalice las correcciones/evidencias y realice nueva revisión autenticada de completitud, fallos e impacto. La conclusión anterior nunca se reescribe ni se reutiliza automáticamente. Esta revisión no autoriza equipo ni resultados asistenciales.

«Originales e historial completo» muestra los hechos originales, incluidos los retirados y las revisiones previas, y el antes/después de cada entrada. Los PDF de jornada/mes incluyen representación vigente, originales e historial. Las huellas de estados e identidad no se presentan como autenticación por sí solas: la consulta de enmiendas contrasta sus valores contra el registro de auditoría y verifica la cadena HMAC. Si falta clave, hay discrepancia o la cadena no es verificable, se bloquea la operación; no se habilita un modo sin protección. Debe validarse el rendimiento con el volumen local y sigue pendiente la custodia institucional definitiva.

## 5. Interpretar mes y PDF

Cohorte local: fecha de jornada en mes seleccionado. Al corte, las jornadas cuyo inicio previsto aún no llegó son futuras, no faltantes. Exigibles menos cancelaciones previas justificadas revisadas = denominador. Todas las faltantes, no evaluables, fallidas o sin revisión siguen en él. Numerador: conformes con revisión autenticada. Si el denominador es cero, «No calculable», no 100 %. La proporción es local y provisional; programar solo los días buenos produce un sesgo que el software no puede descartar.

«PDF del mes consultado» incluye todos los registros de la cohorte local y sus hechos; «PDF de esta jornada» incluye su detalle y etiqueta los totales como mensuales, no como los de ese único detalle. Incluyen centro, identificadores, programa y fuentes declaradas, cronología, actores, estado/revisión, corte UTC y reglas. El PDF de consulta utiliza la plantilla común paginada; la instantánea y bytes finales se identifican por SHA-256 y se registran antes de entrega en la auditoría HMAC. No es firma digital, PDF cifrado, copia controlada definitiva ni certificación ISO. La conservación/exportación final institucional sigue pendiente.

## Ejemplos de simulacro (nunca datos reales)

1. Citómetro A, jornada día 20: dos controles conformes a las 08:00 válidos hasta 18:00, uso 09:00-15:00. Sin revisión no suma como conforme. Con revisión completa posterior a medianoche, sí puede sumar en la cohorte local.
2. Un control falla 07:00, se gestiona y recupera 08:00, ambos quedan guardados. Uso 09:00-15:00 cubierto por todos los requisitos: puede ser conforme tras revisión. Si el uso empezó 07:30, la recuperación posterior no lo sanea.
3. QC conforme inicial, uso 09:00-15:00, fallo 11:00 y recuperación 12:00: no conforme para ese intervalo. Si hubo una pausa real acreditada, registrar intervalos reales y revisar contención/impacto; no inventar pausas.
4. Jornada programada sin controles ni actividad: no evaluable, sigue en denominador. Cancelación justificada a las 07:00, antes de inicio previsto 08:00 y sin controles/uso: solo se excluye después de revisión.

Los tests automatizados usan bases SQLite aisladas y usuarios, citómetros y evidencias SIMULACRO; comprueban aritmética, fallos/recuperaciones, fechas/validez, autenticación, concurrencia, permisos, conservación y PDF/auditoría. No acreditan validación clínica del programa local ni completitud de la planificación.
