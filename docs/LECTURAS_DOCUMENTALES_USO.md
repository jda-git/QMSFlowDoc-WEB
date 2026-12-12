# Lecturas documentales nominales

## Finalidad y ubicación

Acceso desde **Gestor Documental → Lecturas nominales** y **Personal y Formación → Lecturas documentales nominales**. La ficha individual de Personal incorpora un enlace a sus lecturas, conservando el filtro de expediente. Ruta: `/documents/readings`.

Se registra una evidencia electrónica vinculada al perfil de Personal y a una versión exacta del Gestor. No se crea otro formulario GEN ni se duplican los PDF originales. Es el complemento de lectura nominal del circuito de Personal señalado en PNT-CIT-GEN-006, no una evaluación de competencia o autorización técnica.

La asignación ordinaria admite **versiones aprobadas, actuales, en vigor y con revisión vigente**. Publicación programada, tanto inicial como sucesora, puede generar además tareas **PREPUBLICACIÓN, NO VIGENTE**, vinculadas al expediente y a una candidata ya aprobada: véase `docs/PUBLICACION_DOCUMENTAL_USO.md`. En una inicial, el documento todavía permanece en BORRADOR/REVISIÓN y no tiene versión operativa; la lectura solo corresponde a esa candidata aprobada. No permite lectura de un borrador sin aprobar como si fuera un PNT vigente. La formación práctica y las demás condiciones previas siguen necesitando sus evidencias; una lectura posterior no subsana retrospectivamente una implantación incorrecta.

## Permisos y privacidad

En Configuración, sección **Lectura documental nominal (editar = gestión y consulta global)**, clave técnica `DocumentReadings`:

| Permiso | Alcance |
| --- | --- |
| Leer | Consultar únicamente las asignaciones propias y confirmar personalmente su lectura o registrar dudas. También necesita lectura de Documentos. |
| Editar | Gestión y consulta global del seguimiento nominal; responder dudas y cancelar asignaciones abiertas con motivo. Es acceso a datos de otros profesionales: concederlo solo a custodios autorizados. |
| Crear, junto con Editar | Asignar lecturas a profesionales activos. |
| Imprimir | Exportar la ficha o el listado visible; exige además impresión de Documentos. No amplía el alcance de consulta propio/global. |
| Aprobar / Eliminar | No se utilizan para aprobar el PNT ni para borrar lecturas. No hay borrado físico en este módulo. |

Administración, Calidad y Dirección gestionan por defecto. Facultativos, Técnicos y Auditores tienen consulta propia, sin gestión global por defecto. El laboratorio debe revisar estas decisiones de acceso y la política institucional de firma. Aunque el registro sea accesible por su identificador o se cambie el filtro de URL, el servidor vuelve a comprobar que quien consulta sea su destinatario o gestor autorizado. Cuenta, roles y permisos vigentes se consultan en cada operación.

Administración no puede confirmar una lectura de otra persona. El responsable tampoco puede registrar la contraseña del destinatario o usar su propia confirmación como si fuera la del profesional. Las contraseñas no se conservan en el registro ni se incluyen en el PDF.

## Asignar una lectura

1. Pulsar **Asignar lectura**.
2. Seleccionar la versión actual aprobada. Debe tener aprobación y entrada en vigor coherentes, próxima revisión definida y no vencida, PDF y huella identificados. Se comprueba también el hash del archivo real antes de crear el lote.
3. Fijar el plazo y explicar motivo, alcance e instrucciones: por ejemplo, «PNT de preparación, edición 2.1: revisar la nueva comprobación del reactivo y consultar dudas antes de confirmar».
4. Seleccionar profesionales con perfil activo vinculado a una cuenta activa. La selección define el alcance que decide el responsable, no una recomendación automática de QMS.
5. Crear las asignaciones. El lote es atómico: si alguno de los destinatarios ya tiene una lectura abierta de esa versión, no se crea parcialmente el resto.

Se conserva código/título/edición, identificadores, archivo, SHA-256, aprobación y efecto de la fuente, nombre y puesto del destinatario al asignar, autor de la asignación, fecha UTC, instrucciones y plazo local. La fecha sugerida de catorce días no es una política institucional aprobada. El límite técnico de cinco años tampoco prescribe un plazo de lectura aceptable.

No se envían correos ni notificaciones Telegram. El responsable debe comunicar la tarea por el circuito del laboratorio.

## Confirmación personal y dudas

El profesional abre **Ver ficha** y **Consultar PDF asignado**. El servidor comprueba que sigue siendo la versión exacta aplicable y verifica los bytes del archivo contra su huella. Abrir el PDF queda auditado, pero no confirma la lectura ni demuestra comprensión.

Para confirmar:

1. Describir la declaración personal en el campo de texto, sin datos clínicos.
2. Marcar que se ha consultado y comprendido la versión indicada, sus instrucciones y que no hay dudas pendientes.
3. Introducir la contraseña del usuario actualmente conectado y pulsar **Confirmar mi lectura**.

Se fija la fecha real de confirmación; no hay fecha retrospectiva editable. La lectura confirmada no se sobrescribe ni se anula. La reautenticación no constituye firma digital cualificada ni, por sí sola, prueba de competencia, formación práctica o autorización para ejecutar técnicas.

Si existen dudas, usar **Registrar duda; no confirmar**. El gestor responde con su contraseña y justificación mediante **Responder y devolver a pendiente**. La duda y respuesta permanecen en el historial. El profesional vuelve a valorar la respuesta y solo entonces puede confirmar personalmente; la respuesta del responsable nunca confirma por él.

Las confirmaciones fallidas por contraseña o cuenta bloqueada respetan los controles de identidad. Si la credencial cambió respecto de una sesión antigua, es necesario volver a identificarse.

## Cambios, cancelación y seguimiento

- Los filtros distinguen pendientes/dudas, plazo vencido, confirmadas y todas incluidas las canceladas. Buscar por documento, persona o número.
- Los recuentos corresponden a las asignaciones visibles y filtros actuales. No son un porcentaje de cobertura de toda la plantilla, porque QMS no decide automáticamente a quién aplica cada PNT.
- Una confirmación posterior al plazo se registra con su fecha real, sin cambiar el plazo. El gestor debe valorar la incidencia y sus acciones; no se crea automáticamente una NC/CAPA.
- Si cambia la versión, la identificación de la fuente, su estado o su vigencia, se advierte en el seguimiento y se impide confirmar contra otra fuente. No se trasladan las lecturas de una edición a la siguiente.
- Una revisión periódica sin cambios que mantenga archivo, versión y aprobación puede actualizar la próxima revisión sin invalidar una asignación de la misma fuente.
- Si el profesional queda inactivo o su perfil cambia de vinculación, no puede confirmar esa asignación. Se conserva el histórico y el gestor decide la cancelación o nueva asignación.
- Un gestor puede cancelar una asignación abierta, con motivo y contraseña, pero no borrar ni reescribir lecturas finalizadas. Un error de documento, destinatario, instrucciones o plazo se corrige cancelando y creando otra asignación identificada.
- Tras finalizar una asignación puede crearse otra lectura de la misma versión si hay un motivo nuevo justificado; no sustituye la anterior.

Las funciones de formación, evaluación de competencia y autorización de Personal siguen siendo independientes. Esta entrega no modifica sus estados ni bloquea/desbloquea automáticamente la actividad asistencial.

## PDF y custodia

**PDF de constancia e historial** incluye identidad, puesto, documento/edición exactos, fuente fijada, asignación, plazo, confirmación, dudas, respuestas y cancelaciones. **PDF del listado filtrado** incluye solo las asignaciones visibles seleccionadas. Los PDF llevan modelo, identificador/revisión, emisión UTC, paginación y huella; cada exportación registra la huella del archivo en la auditoría.

Son documentos nominales: mantenerlos en repositorios autorizados de Personal, no subirlos a un catálogo documental general suponiendo que tenga aislamiento por expediente. Las comprobaciones de vigencia mostradas al exportar son metadatos actuales; la comprobación física de los bytes se ejecuta al asignar, abrir la fuente y confirmar, no al exportar un histórico. La exportación no convierte la evidencia en una firma digital ni en una copia operativa controlada del PNT.

## Ejemplo de uso

Calidad asigna a dos técnicos la lectura de la edición vigente de un PNT, con plazo y descripción de cambios. Uno confirma personalmente tras leerlo; el otro consulta una condición de preparación. Calidad responde y el segundo confirma después. Las dos fichas conservan las fechas y declaraciones reales y la segunda incluye pregunta/respuesta. Si después se publica una edición nueva, se realiza otra asignación según impacto; ninguna lectura se copia automáticamente.

Antes de uso real, validar el modelo PDF, roles, población destinataria, firma electrónica aceptada, plazos, comunicación y enlace con el expediente institucional de Personal. Esta entrega no completa por sí sola todos los requisitos de GEN-006.
