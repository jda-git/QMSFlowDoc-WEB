# Control documental de copias impresas

## Alcance

En **Gestor Documental → Control documental · Copias controladas**, ruta `/documents/controlled-copies`, se gestiona el módulo de copias impresas del flujo equivalente REG-CIT-GEN-006-02. No se crea otro código REG paralelo ni se modifican los PNT originales.

Este bloque cubre solicitud, autorización, emisión identificada, confirmación de impresión/ubicación, revisión física y retirada. El checklist previo de versión y la revisión periódica sin cambios se gestionan en **Gestor Documental → Revisión y aprobación**; instrucciones en `docs/REVISION_DOCUMENTAL_USO.md`. Siguen pendientes la implantación diferida, los cambios urgentes, el catálogo externo, la lectura/formación nominal y la conservación/expurgo.

La consulta electrónica es preferente. Una impresión o descarga ordinaria desde el listado de documentos sigue siendo **NO CONTROLADA**: no se convierte en controlada por existir un PDF aprobado.

## Preparación y permisos

1. Comprobar que el documento del Gestor tiene una versión actual PDF, archivo y huella válidos, aprobación con responsable/fecha y entrada en vigor efectiva. La fecha de efecto no puede preceder a la aprobación. Los documentos antiguos sin esos metadatos no se consideran automáticamente aptos; deben revisarse por su circuito autorizado, sin inventar aprobaciones históricas.
2. Mantener activa la cuenta y el perfil de Personal del custodio.
3. Configurar **Control documental: copias controladas (GEN-006-02)**. Consulta requiere además lectura de Documentos. Solicitar/editar requiere el permiso correspondiente; autorizar/rechazar requiere aprobación de Control Documental, inicialmente para Administración/Calidad/Dirección. Anular una solicitud errónea exige Administración actual y permiso de anulación, sin borrado físico.
4. Emitir o exportar PDF requiere impresión tanto en Documentos como en Control Documental. El controlador de descarga ordinaria también exige impresión, no solo lectura. Esto controla las funciones de la aplicación; no impide capturas o impresiones realizadas fuera de ella por quien ya puede visualizar información.

Los permisos y la cuenta se comprueban de nuevo en el servidor en cada operación. Las confirmaciones requieren contraseña vigente. No se equiparan a una firma electrónica cualificada. Los datos del registro son de seguimiento documental y custodia; no se introducen datos clínicos ni de pacientes.

El catálogo y este registro tienen permisos por módulo, no aislamiento por documento. No usarlos para distribuir anexos nominales o sensibles que necesiten un acceso individualizado; conservarlos en el repositorio institucional restringido hasta implantar ese control.

## Solicitar y autorizar

Pulsar **Solicitar copia**. Elegir versión documental y custodio, indicar ubicación precisa, necesidad, revisión y mecanismo de retirada. Para copia temporal, introducir fecha final; la revisión no puede quedar después de esa fecha. Los valores iniciales del formulario son una propuesta, no una periodicidad impuesta por el PNT: deben ajustarse al procedimiento del centro.

Cada solicitud recibe un número único `CC-fecha-identificador`. Ese número no es la versión del documento: identifica un único ejemplar físico. Un solicitante puede proponer otro custodio, pero no puede editar solicitudes ajenas sin permiso de gestión.

Calidad/persona delegada con autorización revisa necesidad, fuente vigente, ubicación, custodio y retirada. Añade justificación y confirma **Autorizar** con su contraseña. El documento, la versión, el archivo, su huella y los datos de aprobación quedan referenciados históricamente. La solicitud autorizada ya no se sobrescribe.

## Emitir y poner en uso

El custodio o la persona con gestión, además de permisos de impresión, pulsa **Emitir y descargar copia controlada (una vez)**. El servidor vuelve a comprobar vigencia y que los bytes del PDF coinciden con la huella autorizada. No crea una copia si falla esa comprobación.

El PDF incorpora carátula con número, código/título/versión, ubicación, custodio, duración/revisión, solicitud, decisión y condiciones. Se adjunta el documento completo; cada página identifica el número de copia. El contenido original se coloca en un área con margen propio, sin escribir sobre sus textos ni ocultarlos. La reproducción del documento no conserva una eventual firma criptográfica del PDF como firma verificable del archivo nuevo: el original aprobado y su huella siguen siendo la evidencia en el Gestor.

La emisión rechaza PDF con campos interactivos, firmas o anotaciones no enlazadas que pudieran perderse al reproducir las páginas. En esos casos debe incorporarse por el circuito documental una reproducción estática comprobada y aprobada, conservando el original firmado sin modificarlo. Los enlaces de consulta no se trasladan como funciones interactivas al ejemplar impreso.

Imprimir un único ejemplar completo. Cumplimentar la fecha real de impresión en el espacio previsto en la carátula. Confirmar después esa fecha y la ubicación/custodia en QMS, con justificación y contraseña. **Emitir un PDF no acredita que se haya impreso o colocado**: hasta esa confirmación el registro queda pendiente y no está activo para uso.

Si falla la descarga o impresión, cancelar esa emisión con evidencia, explicando qué sucedió y qué se hizo con cualquier papel parcial. Solicitar otro número. No reimprimir ni duplicar el mismo número para resolver silenciosamente el fallo. QMS impide una segunda emisión desde su función; el centro debe controlar el PDF descargado y las funciones de la impresora, pues no puede impedir técnicamente que un archivo ya entregado se imprima varias veces fuera del sistema.

No fotocopiar, escanear, trasladar ni redistribuir sin autorización. La carátula debe permanecer inseparable del documento completo.

## Revisar y retirar

Pulsar **Actualizar vigencia** antes de decidir. Las advertencias se calculan contra los documentos y cuentas actuales: cambio de versión, estado, identificación/aprobación, caducidad temporal, revisión documental o de copia vencida, y custodia inactiva o reasignada. No se envían notificaciones automáticas ni se retira el papel por cambiar una versión en la base.

La revisión física conserva fecha real, registrador, conclusión, próxima revisión y siete comprobaciones: existencia en ubicación autorizada, identificación como controlada, coincidencia de versión, integridad/legibilidad, ausencia de anotaciones no autorizadas, necesidad y actualización del registro. Cada incumplimiento exige explicación.

Una revisión conforme renueva el seguimiento si la fuente y autorización siguen siendo válidas. Puede resolver una revisión física vencida, pero no una fuente sustituida o una duración temporal vencida. Si hay una no conformidad o incompatibilidad con la fuente actual, queda **Retirada requerida / no usar**. No se rehabilita ese ejemplar sobrescribiendo el fallo: retirar y, si sigue siendo necesario, solicitar otro.

La retirada registra quién, cuándo, motivo/actuación y evidencia controlada recuperable (código, edición, referencia de custodia, aprobación y huella). Si nunca se imprimió, debe indicarse expresamente. El historial, los originales y los PDF emitidos no se borran; QMS no destruye papel ni ejecuta eliminación de archivos.

## PDF de seguimiento y listado

Son distintos de la copia operativa:

- **PDF ficha e historial:** solicitud, identidad de fuente, autorización, emisión, impresión/ubicación, revisión, avisos actuales y retirada.
- **PDF listado:** recoge el filtro utilizado y las copias incluidas, con ubicación, custodio, estado y avisos.

Estas exportaciones respetan permisos de impresión y quedan auditadas con huella. No crean un nuevo ejemplar operativo. Incluyen identificador, modelo, estado, revisión, fecha de emisión, paginación y huella de contenido; no son firma digital ni certificado de conformidad ISO.

## Ejemplo

Se necesita el PNT de mantenimiento durante una contingencia de acceso en el puesto de adquisición. Un TEL solicita una copia de la versión aprobada, custodia del responsable del puesto y ubicación en carpeta identificada; describe cuándo se revisa y cómo se recoge al terminar. Calidad autoriza, el custodio emite e imprime un ejemplar, completa fecha en carátula y confirma colocación. Al sustituirse el PNT, QMS muestra aviso de no uso. Se recoge el ejemplar, se referencia la evidencia de retirada y se solicita otra copia si continúa la necesidad. La descarga ordinaria de ese PNT nunca sustituye este circuito.

Antes de uso real, el laboratorio debe aprobar permisos, periodicidades, formato, forma de confirmación y procedimiento físico; verificar el PDF con sus formatos de página y firmas reales, realizar un simulacro y formar a los custodios.
