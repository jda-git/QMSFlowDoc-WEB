# Preparación y publicación programada de documentos iniciales y sucesoras

## Ubicación y alcance

En **Gestor Documental → Publicación programada · Iniciales y sucesoras**, ruta `/documents/publications`. La ficha de un documento aprobado ofrece **Preparar sucesora sin retirar vigente** y la de un borrador **Programar publicación inicial**. No se añade una entrada al menú lateral ni otro REG paralelo: las decisiones se integran en el circuito equivalente REG-CIT-GEN-006-02.

Se separan preparación, revisión, aprobación del contenido, lectura previa y publicación efectiva. **La fecha prevista es una fecha mínima, no una activación automática.** Una persona autorizada debe comprobar las condiciones y pulsar Publicar. Se conserva fecha real UTC de efecto, nunca una fecha retrospectiva inventada para coincidir con el plan.

Admite **publicación inicial sin versión operativa anterior** y **sucesoras de una versión operativa aprobada y vigente**. El circuito ordinario de aprobación inicial con efecto inmediato sigue disponible para borradores no incorporados a una publicación programada, cuando ya estén resueltas todas las condiciones. La vía urgente con vigencia temporal y regularización está en `docs/CAMBIOS_URGENTES_USO.md`: permite fecha prevista de hoy sin omitir controles esenciales. Las fuentes externas tienen catálogo y vigilancia propios en `docs/CATALOGO_EXTERNO_USO.md`, sin confundir su adopción con la aprobación de un PNT interno. Conservación y custodia documentada están en `docs/CONSERVACION_CUSTODIA_USO.md`, sin expurgo físico. Enmiendas de alcance una vez aprobado, metadatos distintos para base y sucesora y ejecución física/integración corporativa de archivo/expurgo siguen pendientes.

Los metadatos maestros (código, título, tipo, área, proceso y periodicidad) pertenecen todavía al documento común. No se cambian los de la base mientras se prepara la sucesora; el expediente fija su identificación. Para cambios que requieran metadatos independientes debe planificarse su circuito, no sobrescribir la fuente vigente.

## Permisos

Configuración incorpora **Publicación documental: iniciales, sucesoras y activación** (`DocumentPublications`).

- Leer: consultar expedientes; requiere también lectura de Documentos. El expediente incluye el alcance nominal de lectores, por lo que este permiso implica acceso a esos nombres e identificadores.
- Crear: preparar inicial o sucesora, junto con edición de Documentos.
- Aprobar: aprobar sin efecto, activar o cancelar; requiere también aprobación de Documentos. La aprobación de contenido exige aprobación de Revisión Documental y, si hay lectores, creación/gestión de Lecturas.
- Imprimir: exportar ficha y listado, junto con impresión de Documentos.
- No hay eliminación física ni edición libre de decisiones cerradas.

Por defecto, Administración, Calidad, Dirección y Facultativos pueden consultar/preparar; la aprobación corresponde a Administración, Calidad o Dirección. Técnicos y Auditores no tienen acceso global al expediente nominal por defecto. Los destinatarios acceden a sus propias tareas mediante Lecturas, sin necesitar consulta global de Publicación. El centro debe validar y limitar los roles a los responsables realmente designados.

Las decisiones requieren contraseña actual y permisos/cuenta activos comprobados en servidor. Quien cargó la candidata no puede aprobarla, ni siquiera siendo administrador. La confirmación no equivale a firma digital cualificada.

## Preparar sin retirar la base

1. Abrir **Preparar nueva sucesora** y seleccionar la versión operativa base. Se requiere aprobación, entrada en vigor coherente, revisión vigente y archivo verificable.
2. Introducir una edición numérica `mayor.menor`, posterior a la base y no utilizada previamente, incluso en una preparación cancelada.
3. Explicar motivo, cambios, alcance e instrucciones para el personal.
4. Cargar PDF legible sin contraseña, hasta 30 MB.

Se crea una candidata no operativa y un expediente identificado. Solo se permite una sucesora abierta por documento. La base conserva su condición actual, fechas, archivo y próxima revisión. La subida ordinaria ya no vuelve a borrador un documento aprobado: remite a esta preparación.

El PDF candidato se consulta en la ficha con marca de borrador, para revisión o preparación, no como PNT operativo. La fuente original se conserva sin reescribir; la copia marcada no acredita validez de firmas originales. La consulta no confirma lectura ni aprueba contenido. Los enlaces ordinarios de vista/impresión y los módulos dependientes de versión actual siguen seleccionando la base hasta la publicación final.

Mientras haya una sucesora abierta, el cambio ordinario de estado o envío a papelera del documento queda bloqueado para no ocultar la base del expediente. Si es necesario retirar urgentemente un PNT inseguro, el responsable debe resolver/cancelar la preparación y aplicar el circuito de retirada/NC correspondiente; no mantener una fuente insegura solo para conservar la planificación.

## Preparar un documento inicial nuevo

1. Dar de alta el documento en el Gestor, con código, título, metadatos y edición identificada, y cargar el PDF como borrador con autor de carga real.
2. Antes de abrir su control previo, entrar en **Publicación programada** y pulsar **Preparar publicación inicial**. Seleccionar ese PDF sin aprobar, ya cargado; no se vuelve a subir ni se duplica el archivo.
3. Indicar motivo, alcance e instrucciones y crear la preparación. Se admite un documento en BORRADOR o REVISIÓN sin entrada en vigor previa, con una única versión actual sin aprobar. Un control previo abierto debe resolverse antes, pues no se invalida silenciosamente al preparar.
4. La versión pasa a candidata no actual. El documento permanece sin aprobación operativa y el Gestor muestra **Sin versión actual**: esto es intencionado, no una pérdida del PDF. Consultar la copia marcada desde el expediente, nunca como PNT vigente.
5. Completar el mismo circuito de control técnico, Calidad, aprobación sin efecto, lectura previa y publicación final descrito a continuación.

No se transforma un documento que ya estuvo operativo en un alta inicial cambiando su estado. Las aprobaciones históricas no conciliadas bloquean la preparación. Una aprobación previa solo se reconoce como preparación cancelada si existe el expediente inicial cancelado y coinciden sus datos, sin inventar una base anterior.

Mientras el expediente está abierto, no se permiten cambios ordinarios de estado, metadatos, archivo ni envío a papelera. La aprobación diferida inicial no cambia el documento a APROBADO ni fija entrada en vigor. Solo la publicación final lo hace operativo, con la fecha real y una única versión actual.

## Revisar y aprobar sin entrada en vigor

1. Desde la ficha, abrir **Control previo y revisión** y elegir la candidata, identificada como PREPARACIÓN, NO VIGENTE.
2. Completar los nueve controles, impacto, responsabilidades, referencias y condiciones de implantación. Consultar el PDF candidato desde Publicación, no el enlace operativo del documento base.
3. Diferenciar dos condiciones:
   - **Evidencia adicional de lectura/formación ya resuelta para aprobar**: exige su evidencia externa identificada, como antes. No se omite formación práctica necesaria usando una lectura nominal.
   - **Lectura nominal pendiente para publicación diferida**: se planifica y se asigna al aprobar, tanto para iniciales como para sucesoras; bloqueará la publicación hasta completarse. No admite aprobación inmediata desde el circuito ordinario.
4. Confirmar dictámenes técnico y de Calidad, con perfiles activos y contraseña. La candidata queda lista para aprobar, no vigente.
5. Volver a Publicación, actualizar/abrir la ficha y seleccionar fecha mínima prevista, posterior a hoy en la vía ordinaria y anterior a la próxima revisión propuesta. Solo la vía urgente autorizada permite hoy, dentro de sus plazos de vigencia/regularización. El límite técnico de dos años no prescribe un plazo institucional aceptable.
6. Seleccionar lectores afectados y justificar alcance y condiciones en el texto. Si el control exige lectura nominal, debe haber al menos un destinatario. Si no la exige y se dejan cero lectores, justificar expresamente la no necesidad.
7. Otra persona autorizada, distinta de quien cargó el PDF, confirma la aprobación sin efecto y asignación de lecturas previas. Para una inicial no se declara ni crea una base operativa anterior.

Se fijan aprobación, fecha prevista y alcance nominal; se completa el control previo con constancia de NO VIGENTE. No se cambia la versión operativa ni su próxima revisión. La candidata conserva `EffectiveFrom` sin fecha hasta la activación real. La fecha propuesta no se utiliza para alterar anticipadamente los circuitos de copias, lectura operativa u otras referencias.

No hay nuevas aprobaciones repetidas sobre el mismo expediente para sobrescribir responsables, fechas o alcance. Un error sustantivo obliga a cancelar y replantear una preparación identificada, sin borrar la anterior.

## Lectura previa

Se generan tareas nominales vinculadas al expediente, la versión y su aprobación exactas. La selección de destinatarios queda fijada. El nombre y finalidad indican **PREPUBLICACIÓN, NO VIGENTE**. El lector consulta una copia marcada como borrador, confirma personalmente con su contraseña o plantea dudas. No se trasladan confirmaciones de otra versión.

Responder una duda no confirma por el profesional: debe volver a valorar y confirmar. Un gestor no puede eliminar individualmente a un lector obligatorio mediante la cancelación ordinaria de su tarea. Si el alcance era erróneo o cambió, se debe cancelar/replantear la publicación, conservando evidencias. La enmienda formal del alcance sin repetir preparación queda pendiente de una futura fase.

La lectura previa no habilita a ejecutar técnicas ni sustituye competencia, autorización, supervisión o formación práctica. QMS no determina automáticamente toda la población afectada ni envía correos o Telegram.

## Publicar de forma controlada

Al llegar la fecha prevista, el responsable:

1. Comprueba que las condiciones de implantación siguen siendo válidas y la próxima revisión no ha vencido.
2. Revisa que cada lector del alcance aprobado siga activo/vinculado y haya confirmado la versión exacta, sin dudas pendientes.
3. Comprueba comunicación al personal, índice/documentación maestra, adaptación segura, formación y competencia, y retirada o gestión de copias previas. Referencia evidencias recuperables en el campo final.
4. Marca la declaración de condiciones resueltas y confirma **Publicar ahora** con su contraseña.

El servidor vuelve a comprobar fuentes, metadatos fijados, aprobación, alcance, lecturas, fecha y permisos dentro de una transacción. Si falla, no cambia parcialmente el documento. Al completar, la candidata es la única versión actual, el documento queda APROBADO y se fija efecto real UTC y próxima revisión. Si existía base anterior, queda en el historial sin borrar archivo ni aprobación; para una inicial no se inventa ninguna.

Las copias impresas de la base pasan a advertir que su fuente fue sustituida; QMS no recoge físicamente papel ni envía comunicaciones por sí solo. Las lecturas anteriores permanecen ligadas a su versión. La constancia de lectura previa sigue siendo histórica: no se reescribe como si se hubiera firmado después de publicar.

Si solo llega la fecha pero falta una condición o nadie activa, no se publica. El expediente sigue pendiente; no es un programador nocturno ni un mecanismo para omitir una decisión responsable. Si la preparación queda obsoleta o vence la revisión antes de implantar, debe replantearse sin cambiar fechas silenciosamente.

## Cancelar y conservar evidencia

Calidad/Administración/Dirección autorizadas pueden cancelar una preparación abierta con motivo y contraseña. La base no se retira. Las lecturas pendientes se cancelan con historial; las ya confirmadas se conservan tal como fueron. Los controles aún abiertos se cierran con constancia de cancelación; los completados y la aprobación previa no se borran ni se reescriben.

No se cancela retrospectivamente una publicación ya efectiva. Una corrección posterior requiere otro circuito de cambio o retirada. La edición utilizada no se reutiliza para ocultar una preparación fallida.

Para una inicial cancelada **antes de aprobar**, el PDF vuelve a versión actual de borrador, sin aprobación ni efecto; puede corregirse o seguir el circuito ordinario con un control nuevo. No se abre otro expediente programado sobre el mismo identificador de versión: se carga otra edición identificada si se replantea esa publicación. Si se cancela **después de aprobar**, se conserva aquella aprobación y sus lecturas pero no se convierte en vigente ni se vuelve a aprobar: permanece no actual y se necesita una nueva edición. La nueva preparación no borra la anterior.

## PDF, ejemplo y validación

El PDF del expediente conserva fuentes, identidades, aprobación separada de publicación, alcance nominal, fechas, condiciones e historial. El listado respeta filtros y permisos. Las exportaciones registran su huella en auditoría y tienen modelo, identificador/revisión, emisión, paginación y huella del contenido. No acreditan por sí mismas conformidad ISO ni firma digital.

Ejemplo: el PNT 1.0 sigue operativo. Se carga 2.0 como candidata, se revisa y se aprueba con fecha prevista dentro de dos semanas y dos lectores obligatorios. Uno plantea una duda, recibe respuesta y confirma después. Antes de la fecha no se puede activar. Llegada la fecha, Calidad contrasta las evidencias y publica; el momento real queda registrado y 1.0 permanece en el historial. Si falta lectura o hay una fuente alterada, no se publica aunque se alcance la fecha.

Antes de uso real, el laboratorio debe validar modelos, responsabilidades, permisos, firma aceptada, alcance de lectores, plazos, preparación segura, continuidad y retirada física. Esta fase no completa todo GEN-006 ni sustituye la política institucional.

## Actualización de la instalación

La migración `20261027172628_AllowInitialDocumentPublication` permite que la referencia a versión base sea nula, sin alterar los expedientes de sucesoras existentes. SQLite reconstruye la tabla: detener la web, realizar copia SQLite consistente, ensayar y verificar la migración antes de aplicarla. No ejecutar código antiguo contra una base actualizada. La reversión se bloquea si ya existe cualquier publicación inicial, incluso cancelada, para no inventar un identificador de base; no borrar registros para forzarla. La restauración completa de copia requiere el procedimiento de continuidad y la verificación de auditoría/claves y anclaje externo.
