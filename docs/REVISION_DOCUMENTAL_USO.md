# Control previo y revisión documental

## Ubicación y alcance

Acceso desde **Gestor Documental → Control documental · Revisión y aprobación**, ruta `/documents/reviews`. Integra dos módulos del flujo equivalente REG-CIT-GEN-006-02:

- Control previo de una versión nueva o modificada, antes de aprobarla.
- Revisión periódica sin cambios de una versión ya aprobada.

El registro no duplica el PDF del Gestor ni sustituye el índice maestro, la política de conservación o el procedimiento de lectura de Personal. El módulo de copias impresas sigue en `/documents/controlled-copies`, enlazado desde esta pantalla. No se añade otra entrada al menú lateral.

El circuito ordinario de versiones iniciales conserva **entrada en vigor inmediata al aprobar**, si no existe expediente programado y las condiciones ya están resueltas. **Publicación programada** admite iniciales sin base operativa y sucesoras sin retirar su base: aprobación sin efecto, fecha mínima prevista y lectura previa vinculada; la activación final es una decisión identificada, no automática. Preparar el expediente antes de iniciar su control previo. Véase `docs/PUBLICACION_DOCUMENTAL_USO.md`; urgencia temporal y regularización en `docs/CAMBIOS_URGENTES_USO.md`. La lectura nominal está en `/documents/readings`, enlazada al expediente de Personal. El catálogo externo y su vigilancia están en `/documents/external` y `docs/CATALOGO_EXTERNO_USO.md`. El aislamiento por documento/expediente sigue pendiente. No se omiten condiciones de implantación segura.

## Preparación y permisos

En Configuración se añade **Control documental: revisión técnica, calidad y vigencia (GEN-006-02)** (`DocumentReviews`), independiente de Copias y de Documentos:

| Operación | Condiciones |
| --- | --- |
| Consultar | Lectura de Documentos y de Revisión Documental |
| Crear borrador | Creación de Revisión Documental |
| Editar borrador | Edición y ser autor del registro, o tener aprobación documental |
| Confirmar revisión técnica | Edición de Revisión Documental y perfil activo en Personal |
| Confirmar Calidad o revisión sin cambios | Aprobación tanto en Documentos como en Revisión Documental y perfil activo en Personal |
| Aprobar una versión | Los dos permisos de aprobación, control previo conforme y aprobador distinto de quien cargó la versión |
| Exportar PDF | Impresión tanto en Documentos como en Revisión Documental |
| Anular borrador erróneo | Administración actual y permiso de anulación; nunca borra físicamente |

Inicialmente, Administración, Calidad, Facultativos y Dirección pueden crear/editar controles; Técnicos y Auditores consultan/imprimen según permisos. Calidad, Dirección y Administración pueden confirmar Calidad. El laboratorio debe limitar estos permisos al personal realmente competente y designado; tener un rol de aplicación no demuestra por sí solo competencia.

Las revisiones técnica y de Calidad son etapas separadas y conservan quién y cuándo las confirma. Puede intervenir la misma persona si tiene competencia y ambos permisos: esta entrega no exige una separación universal entre esos dos dictámenes. La aprobación de contenido nuevo sí mantiene el control de QMS que exige otra persona distinta de quien cargó el PDF, incluso para Administración. La revisión sin cambios no vuelve a aprobar el contenido ni exige por sí misma que cambie quien lo cargó históricamente.

Las confirmaciones requieren la contraseña del usuario actualmente conectado, no la del autor o custodio. Se vacía tras cada decisión. Se vuelven a consultar cuenta, roles y permisos vigentes; una credencial cambiada requiere nueva identificación. La confirmación por contraseña no es firma digital cualificada ni declaración de conformidad ISO.

El catálogo tiene permisos por módulo, no por cada documento. No introducir datos de pacientes ni anexos nominales sensibles; utilizar custodia institucional restringida cuando corresponda.

## Control previo de una versión

Para una publicación diferida, preparar primero la candidata en **Publicación programada** (inicial o sucesora, conservando la base solo si existe) y tramitar allí la aprobación sin efecto y la activación final. Los pasos de aprobación inmediata siguientes describen el circuito ordinario de versiones iniciales no incorporadas a una publicación programada; no se utiliza ese botón para activar una candidata.

1. Registrar el documento y cargar su PDF por el circuito habitual del Gestor. Para modificar contenido aprobado, crear una nueva versión; no sobrescribir el archivo o los metadatos de la versión aprobada.
2. Abrir **Revisión y aprobación**, pulsar **Nuevo control / revisión** y elegir **Control previo a aprobar versión**. Seleccionar la versión actual del Gestor, en borrador o revisión.
3. Indicar tipo de cambio inicial/mayor/menor, fecha real de actividad y próxima revisión propuesta. Si se registra de forma diferida, explicar el motivo en el campo de justificación. No se permiten actividad futura ni fechas anteriores a crear la versión.
4. Completar motivo, alcance/práctica real, responsabilidades/competencia, registros/repositorios, referencias y fuentes comprobadas, impacto técnico/clínico, lectura/formación y condiciones de publicación/retirada.
5. Si se requiere lectura/formación o revisión especializada, referenciar la evidencia aprobada con código, edición, referencia de custodia, responsable/fecha y SHA-256. QMS conserva los metadatos; no accede al archivo externo ni verifica su firma. Si no requiere formación, justificarlo y describir el personal afectado/comunicación.
6. Completar el checklist de nueve controles y guardar el borrador. No se aprueba ni publica nada al guardarlo.
7. Un revisor técnico autorizado consulta la fuente y confirma con dictamen y contraseña. Debe haber perfil activo en Personal; el archivo se comprueba contra su huella.
8. Calidad consulta y confirma su dictamen con contraseña. Queda **Calidad conforme; pendiente de aprobación de la versión**. Todavía no está vigente el documento por esa confirmación.
9. En el Gestor, enviar el documento a estado **REVISIÓN** si aún estaba en borrador. Ese cambio de estado no invalida el checklist si la versión y demás condiciones permanecen iguales.
10. Otra persona autorizada, distinta de quien cargó la versión, revisa el expediente y aprueba desde la ficha del registro o desde el modal habitual del Gestor. Se fija aprobación, entrada en vigor inmediata y próxima revisión; se completa el registro en la misma transacción.

Antes de la aprobación final deben estar resueltas las condiciones de lectura/formación, adaptación segura, comunicación, índice y retirada. Las referencias y declaraciones del registro no ejecutan automáticamente comunicaciones, actualizaciones de un índice externo ni recogida de papel. Los responsables deben documentar y realizar esas actuaciones de su competencia. Si no puede implantarse con seguridad inmediatamente, no aprobar en este circuito hasta resolver las condiciones.

### Los nueve controles

1. Código, título, versión, fechas y responsables identificados.
2. Objeto y alcance claros, sin duplicidad documental.
3. Responsabilidades coherentes con la organización real.
4. Contenido correcto y aplicable en la práctica.
5. Registros generados y ubicación de archivo definidos.
6. Referencias cruzadas y fuentes comprobadas.
7. Necesidad de lectura/formación evaluada y resuelta.
8. Impacto en paneles, reactivos, equipos, software/LIS evaluado.
9. Entrada en vigor, comunicación, índice y retirada comprobados.

Pendientes o incumplimientos bloquean confirmar conformidad. «No aplica» requiere explicación y solo se permite en responsabilidades o impacto técnico; los demás controles son comprobaciones obligatorias del circuito. Una revisión no conforme se conserva mediante **Registrar no conformidad / rechazo**, con acciones y motivo; no amplía revisión ni aprueba la fuente. No crea automáticamente una NC/CAPA ni retira el documento: utilizar los módulos y responsables correspondientes cuando sea necesario.

## Revisión periódica sin cambios

Elegir **Revisión periódica sin cambios** y la versión actual aprobada. Puede estar vencida su revisión periódica: precisamente se documentará la comprobación para resolverla. Debe existir aprobación original identificada y entrada en vigor coherente; no se rellenan automáticamente datos históricos ausentes. Una versión con autorización urgente temporal pendiente no se regulariza ni amplía con este botón: resolver su expediente de Publicación programada.

Comprobar contenido, práctica real, referencias, fuentes, riesgos, formación y demás criterios. La fecha real de revisión no puede preceder a la aprobación. La próxima revisión debe ser futura y no superar el intervalo configurado del documento contado desde la actividad. El valor inicial del formulario no es una política aprobada: ajustarlo al intervalo y criterio del laboratorio.

Tras el dictamen técnico y la confirmación de Calidad, el registro se completa y actualiza únicamente la próxima revisión y la fecha administrativa de actualización. Se conservan el PDF, identificador/edición de la versión, aprobación original y su fecha de efecto. No genera otra versión ni sustituye la firma previa.

Si se necesitan cambios de contenido, no confirmar «sin cambios»: registrar el resultado no conforme/rechazo y tramitar nueva versión. Si existe riesgo operativo, aplicar el circuito de trabajo no conforme o retirada correspondiente; el rechazo del expediente por sí solo no despublica el documento.

Las copias impresas de la misma fuente conservan su vínculo con la versión; deben seguir cumpliendo su revisión física y duración propias. La revisión del documento no renueva automáticamente esos plazos de la copia.

## Fuentes, cambios e historial

Cada control queda vinculado a una versión exacta, archivo y huella, metadatos y fecha de revisión anterior. Se comprueba también el archivo real al confirmar dictámenes y aprobar. Si se cambia fuente, metadatos, versión o próxima revisión entre tanto, el expediente no puede reutilizarse sin actualizarlo.

Calidad puede **Devolver a borrador** un expediente revisado todavía no completado, con motivo y contraseña. Se conservan los formularios y dictámenes anteriores; las confirmaciones vigentes quedan pendientes de repetir. Después se edita y guarda el borrador para fijar la fuente actual. Si ya se sustituyó la versión, rechazar/cerrar el expediente anterior y crear uno de la nueva versión, sin cambiar la identidad del antiguo.

No hay dos controles abiertos de una misma versión. Los completados, rechazados y anulados siguen disponibles en **Incluir completados/rechazados/anulados**. Un registro completado no se sobrescribe ni se anula retrospectivamente; las correcciones posteriores necesitan una nueva actuación trazable.

Los errores de reglas del circuito se muestran de forma comprensible. Los fallos técnicos inesperados siguen registrándose internamente con identificador de incidencia, sin mostrar detalles técnicos al usuario. Si cambia la versión o el control después de abrir el modal de aprobación, este se rechaza y debe abrirse de nuevo; no se aprueba silenciosamente otra versión.

## Exportación y ejemplo

**PDF del registro e historial** incluye fuente fijada, autoría, revisiones, decisión, contenido/checklist y actuaciones. Si se cambió el formulario, conserva también las definiciones históricas distintas, sin repetir las idénticas en cada actuación. **PDF listado** respeta filtros y permisos. Las exportaciones quedan auditadas y llevan modelo, estado, identificador, revisión, emisión, paginación y huella. No son una firma digital ni sustituyen el PDF original.

Ejemplo de nueva versión: el Facultativo carga la edición 2.0 de un PNT de preparación, abre control previo, evalúa impacto y referencia la formación efectuada. El revisor técnico confirma adecuación y Calidad confirma el sistema documental. El documento se envía a REVISIÓN; una persona autorizada distinta de quien cargó 2.0 lo aprueba una vez verificadas las condiciones de implantación inmediata. El registro queda completado, sin reescribir 1.0.

Ejemplo sin cambios: Calidad programa la revisión de la edición vigente del PNT organizativo. Tras comprobar práctica, responsabilidades y referencias, se documenta que no se precisa modificarlo. Se confirman técnica y Calidad; la próxima revisión se renueva dentro del intervalo configurado, conservando archivo y aprobación original.

## Validación de implantación

La migración añade tablas y permisos; no crea controles retrospectivos ni modifica aprobaciones existentes. A partir de esta entrega, las nuevas aprobaciones requieren el control previo, también si se utiliza el modal antiguo. Los clientes antiguos que no transmitan la identidad de versión/control deben actualizarse; no pueden omitir ese requisito.

El laboratorio debe validar plantilla, permisos, responsables competentes, evidencias, periodicidad, aprobación inmediata/diferida y circuito real antes de usarlo operativamente. Debe seguir completándose Control Documental: integración de formación práctica, ejecución física/integración corporativa de archivo/expurgo e historial con acceso individualizado. La lectura nominal, publicación diferida inicial/sucesora, urgencias temporales, catálogo/vigilancia de documentos externos y conservación/custodia documentada ya disponen de sus circuitos específicos. Para esta última véase `docs/CONSERVACION_CUSTODIA_USO.md`; no ejecuta borrado ni traslado de archivos.
