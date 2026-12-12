# Revisión y cambios de la cartera de servicios

Acceso: **Métodos, validación e incertidumbre → Cartera: revisión anual y control de cambios**, ruta `/methods/portfolio`.

Se incorporan dos registros nativos: REG-CIT-GEN-003-01 (revisión anual) y REG-CIT-GEN-003-02 (cambio de cartera). La fuente maestra de disponibilidad, validación/verificación y acreditación sigue siendo ANX-CIT-008 del Gestor Documental. QMS conserva qué se revisó, qué se decidió y cómo se comprobó su implantación: no publica automáticamente estados ni modifica los métodos.

## Preparación

1. Compruebe el personal activo en Personal y Formación. Se identifican responsable técnico, responsable de Calidad y facultativo participante; los cargos se declaran en el expediente y deben corresponder a las designaciones reales.
2. Mantenga ANX-CIT-006/007/008/010 como documentos independientes con sus códigos exactos y versiones aprobadas. El código no incluye el número de edición: la edición se gestiona como versión documental.
3. Registre los métodos y sus versiones en Métodos. Puede incluir propuestas o prestaciones externas sin método QMS vinculado, identificándolas por código y matriz.
4. Revise los permisos independientes **Revisión y cambios de cartera (GEN-003)** en Configuración. Valores iniciales: consulta/impresión para los roles conocidos; alta/edición para Administración, Calidad, Facultativo y Dirección; aprobación/cierre para Administración, Calidad y Dirección; anulación solo para Administración real con permiso de borrado. No se sobrescriben permisos existentes.

## Revisión anual

Pulse **Nueva revisión anual**. Los métodos activos de QMS se incorporan como filas por completar: no se inventan sus matrices ni se copian estados clínicos por defecto. Añada el resto de prestaciones/matrices presentes en ANX-CIT-008. El límite de esta entrega es de 100 filas por expediente.

Complete título, fecha no futura, periodo revisado, participantes y próxima revisión (posterior, como máximo un año después). Seleccione la versión aprobada de ANX-CIT-008 y detalle los datos revisados:

- Actividad, demanda, TAT y sus fuentes.
- Incidencias, IQC, EQA/PEEC e indicadores del cuadro de mando existente.
- Validaciones/verificaciones, cambios de reactivos y concordancia con paneles de referencia.
- Utilidad clínica, recursos, competencias, formación y retroalimentación de usuarios.

La revisión no crea indicadores ni metas nuevas. Puede referenciar cálculos o informes existentes del LIS, del módulo de indicadores o de otros repositorios autorizados, sin copiar información identificable de pacientes.

En cada fila seleccione el método, cuando exista, e identifique código, nombre, área diagnóstica, matriz y uso previsto. Describa la indicación, población, prioridad y limitaciones. Se distinguen siempre:

- **Disponibilidad**: ACT, EXC, DES, EXT, SUS, RET o PC.
- **V/V**: aprobada, en curso o pendiente de contraste, con dossier, edición, alcance y aprobación o explicación del estado.
- **Acreditación**: NAC o ACR. ACR exige una evidencia documental aprobada de concesión y alcance; el evaluador debe verificar su aplicabilidad exacta a prestación/matriz/uso. El programa comprueba el vínculo, no certifica el contenido.
- **Planificación**: CAI-F1/F2/F3/FP u otra referencia, o no aplica. Nunca equivale a concesión.

Los estados PC/NAC y V/V pendiente son valores iniciales de un formulario vacío, no una reclasificación de la actividad existente. Contrástelos con ANX-CIT-008 antes de aprobar.

Indique estado previo y posterior evaluado/propuesto, decisión, datos/justificación, acciones (también seguimiento habitual si no cambia), responsable activo y plazo. «Mantener sin cambios» exige estados iguales. La aprobación comprueba que no falte ningún método activo de QMS; la cobertura de todas las matrices y prestaciones externas debe comprobarla el laboratorio.

Ejemplo: revisión de `CIT-SUB-01 / sangre periférica`, disponibilidad ACT, V/V aprobada con VAL-CIT-SUB-01 v2, acreditación NAC y sin plan de acreditación. Decisión «Mantener sin cambios», justificación «demanda estable y desempeño conforme», acción «seguir TAT e IQC según cuadro de mando», responsable y revisión en seis meses. No introduzca estos valores sin contrastarlos con los documentos reales.

## Cambio de cartera

Pulse **Nuevo cambio**. Indique alta, modificación, suspensión, derivación, retirada o cambio de acreditación. Complete motivo, descripción e impacto en sensibilidad, especificidad, comparabilidad, interpretación, recursos, TAT, acreditación y seguridad.

Declare necesidad de V/V (no, parcial o completa), plan con criterios/responsables o justificación si no procede, y condiciones que deben cumplirse para liberar el cambio. En las filas identifique las prestaciones/matrices y sus estados previo/posterior por separado.

Ejemplo: cambio de software de análisis de un panel en MO. Describa versión anterior/nueva, evaluación de comparabilidad, plan de verificación, criterios de aceptación, revisión de PNT/VAL/SIL/informe, formación y autorización necesarias, responsable, plazo y comunicación a usuarios. Una decisión «Piloto» o «Excepcional» debe precisar sus límites y no habilita oferta rutinaria.

En suspensión o derivación, detalle alternativa, circuito, laboratorio receptor cuando corresponda, evaluación del proveedor, impacto, responsable, fecha de revisión y comunicación. En retirada, identifique el archivo histórico de PNT/dossier y las publicaciones que deben actualizarse.

## Guardar y confirmar la evaluación

Los borradores se guardan con motivo de alta/edición. Pueden estar incompletos, pero necesitan al menos una prestación identificada con código, nombre y matriz. El tipo anual/cambio no se modifica después del alta.

Antes de confirmar complete riesgos, conciliación por prestación/matriz, documentos afectados y comunicación (o justificación de no aplicación). Identifique PNT, ANX-CIT-006/007/008/010, dossier VAL, panel, SIL, informe, usuarios y alcance afectados; puede añadir evidencias aprobadas del Gestor Documental.

La revisión anual exige un plan con decisión global **Aprobado**. En un cambio puede registrar **Aprobado, Rechazado, Pendiente, Piloto o Excepcional**. «Confirmar evaluación» exige permiso y contraseña, fija fuentes documentales, participantes y versiones de métodos revisadas, y deja el expediente pendiente de cierre. No certifica implantación ni concede permisos clínicos.

Se registran también los roles QMS del profesional al evaluar y cerrar. El laboratorio debe comprobar que esos roles corresponden al cargo y la delegación exigibles. Si la contraseña cambió desde que abrió la sesión, cierre sesión y vuelva a identificarse; una cuenta bloqueada no puede confirmar operaciones.

## Reevaluación sin duplicar el expediente

Una decisión pendiente no se cierra como si estuviera resuelta. Pulse **Nueva evaluación del mismo expediente**, explique el motivo, complete el borrador y confirme la nueva decisión. Se mantiene el mismo número de expediente con un número de evaluación sucesivo.

La evaluación anterior continúa abierta hasta aprobar la siguiente; entonces queda sustituida, conservando su contenido. Hay enlaces entre evaluaciones. No se permite tener dos reevaluaciones en borrador de la misma evaluación ni cerrar la anterior mientras existe ese borrador. Si un borrador se creó por error, Administración puede anularlo y crear otro sin reutilizar su número de evaluación.

## Seguimiento y cierre

Ejecute las acciones en sus módulos/sistemas correspondientes. Para cerrar, registre:

1. Seguimiento, verificación de implantación y eficacia, o archivo justificado del rechazo.
2. Conciliación de PNT, ANX, dossier, panel, SIL, informe y publicaciones; detalle qué se actualizó y qué no precisó cambio.
3. Comunicación realizada: fecha, destinatarios, canal y referencia de evidencia. Obligatoria si se declaró necesaria/realizada y el cambio no se rechazó.
4. Comprobación de aptitud técnica, controles y autorizaciones; si no se libera la actividad, justificación expresa.
5. Versiones actuales aprobadas de ANX-CIT-006/007/008/010 y otras evidencias. Puede seleccionar las mismas versiones si no cambiaron. Para un rechazo archivado no se exige publicar nuevos anexos.

Confirme con contraseña. La evaluación original no se modifica al cerrar. Los expedientes cerrados o evaluados no se editan directamente. La anulación exige Administración, contraseña y motivo, conserva contenido y aprobación, y no borra físicamente datos. No se restaura automáticamente una evaluación sustituida al anular su sucesora: se debe documentar una evaluación válida.

La página avisa de expedientes evaluados abiertos y de la próxima revisión anual según la última revisión anual cerrada, o de su ausencia/vencimiento. Los plazos individuales están en cada fila. No se envían avisos por correo ni se calculan automáticamente las cifras del LIS.

## Consulta, PDF e impresión

Abra el expediente para desplegar los datos de entrada, prestaciones/matrices, estados, fuentes fijadas y aprobación/cierre. El filtro permite buscar por expediente, prestación y matriz, seleccionar anual/cambio e incluir anulados/sustituidos.

Con permiso de impresión puede descargar el expediente completo (incluye todos sus apartados y filas) y el listado filtrado. El PDF usa el nombre del laboratorio de Configuración, código REG, número de expediente/evaluación, estado, modelo, token de revisión, emisión, páginas y huella. La huella del archivo queda en auditoría; no es una firma digital ni declaración de conformidad ISO. Imprima desde el lector de PDF.

## Validación pendiente del laboratorio

Antes del uso asistencial real, el laboratorio debe validar contenido y modelos frente a sus PNT aprobados, comprobar funciones de los participantes y criterios de cierre, decidir conservación y accesos y realizar un simulacro con sus documentos. Los borradores de PNT suministrados no se han modificado ni aprobado mediante esta implementación.
