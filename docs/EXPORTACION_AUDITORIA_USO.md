# Consulta y exportación de Auditoría

Actualización: 28/10/2026. Modelo PDF interno 1.0. Este módulo es el **registro de eventos del sistema**, no un expediente de planificación/realización de auditorías internas del laboratorio.

## Acceso y cambios de permisos

Entre en **Auditoría**, ruta `/audit`. La cuenta debe estar activa y no bloqueada, con permiso vigente de **lectura de Audit**. Para descargar PDF o CSV necesita también **impresión de Audit**. Los roles se resuelven desde la base; no basta una etiqueta de rol conservada en un circuito antiguo.

Se elimina el acceso indirecto por lectura de Quality y la excepción nominal de Director: se utiliza el permiso específico Audit. Se mantiene la excepción administrativa general existente para Administrador. No se modifican roles ni permisos guardados automáticamente. Si un perfil legítimo deja de tener acceso o impresión, el administrador debe revisar expresamente su configuración de Auditoría; no se recomienda habilitarla a todos los usuarios de Calidad por defecto.

Los botones de exportación solo se muestran si la consulta autorizada informa de impresión. El servidor vuelve a comprobar la autorización al descargar: ocultar un botón no es el control de seguridad. La lectura no crea un evento adicional ni modifica los eventos consultados.

## Consulta y filtros

- **Desde / Hasta**: días completos, ambos incluidos, en la zona horaria del servidor indicada en la página. El límite superior se calcula como el inicio del día siguiente, por lo que un día con cambio de hora puede tener 23 o 25 horas.
- **Acción**: coincidencia exacta sin distinguir mayúsculas/minúsculas.
- **Buscar término**: usuario registrado, detalle, entidad o acción, como en la pantalla anterior. No busca en motivo, instantáneas antes/después o en la entidad enlazada.
- **Limpiar filtros** elimina la selección de fechas, acción y búsqueda.
- **Actualizar consulta** vuelve a leer y comprobar el historial disponible y los permisos actuales. Los filtros de pantalla actúan sobre la instantánea cargada; una descarga consulta de nuevo la base y puede contener eventos posteriores a la última actualización de la tabla.

La pantalla presenta fecha de actividad descendente e ID como desempate. Ese orden no se utiliza como sustituto de la secuencia autenticada de persistencia. Un evento registrado después puede tener una fecha de actividad anterior.

Ejemplo: seleccionar un mes y la acción `SOFT_DELETE` para revisar los borrados lógicos registrados. No encontrar filas con ese filtro no acredita que nunca se haya borrado información fuera del circuito auditado.

## PDF del listado y de un evento

Pulse **PDF filtrado** para descargar todos los eventos de la selección, sin recorte de 80 o 500 filas. Si no hay coincidencias, el documento lo indica; no inventa un historial vacío global.

Pulse **PDF** en una fila para descargar la ficha de ese evento, independientemente de los filtros del listado. Incluye ID, fecha UTC y local, secuencia de persistencia si existe, usuario/nombre registrados, acción, resultado, entidad/ID, detalle, motivo, equipo, versión de protección y hash del evento.

El documento no consulta ni incorpora la entidad enlazada, sus documentos ni sus anexos. Omite deliberadamente las instantáneas JSON antes/después, aunque su protección se comprueba internamente según la versión del evento. Los nombres de evento son históricos, tal como se registraron: no se sustituyen por nombres actuales. El nombre del emisor de la copia se identifica aparte como actual.

Ejemplo: descargar la ficha de un cambio de estado documental para revisar quién, cuándo y qué motivo constan, sin volver a aprobar el documento ni presentar el nombre registrado como una firma digital nueva.

## Qué significa la comprobación de integridad

Antes de generar cualquier descarga se comprueba, en una instantánea consistente, **todo el historial disponible y sus enlaces**, no solo los eventos filtrados. Si hay una alteración, enlaces ausentes o eventos heredados sin protección, se bloquea la descarga. El módulo no corrige, omite, reordena, reencadena ni recupera eventos automáticamente. La lectura puede mostrar la alerta para su revisión; la recuperación requiere el procedimiento de mantenimiento autorizado correspondiente.

Los PDF y CSV incluyen:

- Fecha UTC de captura, centro, emisor, ID de emisión, filtros y número de filas seleccionadas.
- Número de eventos disponibles y verificados, presencia de secuencia autenticada y versiones de protección registradas.
- Número de eventos históricos recuperados y recuperación de referencia, si existe, sin ocultar la incidencia histórica.
- Última secuencia persistida, ID del evento de esa secuencia y hashes de enlace/evento en ese punto. No se toma el evento de mayor fecha de actividad como si fuera la cola autenticada.
- Huella SHA-256 de la instantánea exportada y, en PDF, paginación y huella común del contenido.

Una comprobación correcta **no es una evidencia autónoma de inmutabilidad**, firma digital o certificación ISO 15189. Solo se refiere al historial disponible y a las claves/anclaje configurados en el servidor en ese momento. No certifica toda la base ni la autenticidad clínica de lo escrito, ni detecta por sí sola un truncamiento de cola sin un anclaje externo adicional. Tampoco protege frente a quien controle tanto datos como claves.

Las versiones históricas sin clave no se describen como HMAC. Los PDF/CSV no llevan claves ni el manifiesto externo y no son un paquete con el que se pueda repetir de forma autónoma la verificación criptográfica. No reemplace una copia de seguridad y su custodia de claves por este informe.

## CSV actualizado

**Exportar CSV** descarga el listado, con separador `;`, UTF-8 con BOM y todos los campos entre comillas. Se escapan comillas, separadores y saltos de línea. Se añade un apóstrofo de protección a las celdas que podrían ejecutarse como fórmulas al abrirlas en una hoja de cálculo; no se modifica el dato de origen en la base.

El formato contiene columnas de fecha local, usuario registrado, acción, entidad, detalle, equipo y hash, seguidas de ID del evento, fecha UTC, ID de usuario, ID de entidad, motivo, resultado, versión de integridad y secuencia de persistencia. Al final hay una sección **METADATOS DE CONSULTA - NO SON EVENTOS**, separada por una fila vacía.

Este formato amplía el CSV anterior: revise los lectores/importadores externos que esperen exactamente siete columnas o el antiguo pie de texto. La sección de metadatos no debe contarse como eventos; el apóstrofo protector puede formar parte del texto importado. Ya no se emite la afirmación de «evidencia de inalterabilidad» ni un supuesto último hash determinado por timestamp.

## Trazabilidad de la descarga y límites de uso

Tras generar el archivo, se vuelve a comprobar la cuenta y lectura/impresión actuales. Antes de entregar bytes debe guardarse el evento `EXPORT_AUDIT_PDF` o `EXPORT_AUDIT_CSV` con emisión, filtros, evento de origen si corresponde, captura, recuento y huellas de instantánea/archivo. Si se revoca el permiso durante la generación o falla la escritura de auditoría, no se entrega el archivo.

La propia exportación se registra **después** de capturar la instantánea: no aparece dentro del mismo PDF/CSV. Pulse Actualizar consulta para ver su evento, o genere una consulta posterior. No se modifican los eventos anteriores para introducirlo en el informe.

El acceso sigue siendo por módulo Audit, no por expediente. Detalles, motivos y nombres pueden contener información personal o clínica: limite destinatarios, descargas, ubicación, retención y destrucción. El archivo no está cifrado, firmado digitalmente ni archivado automáticamente en un repositorio inmutable. El PDF es una copia de consulta interna `QMS-AUD`, no un registro REG aprobado por el centro.

La carga y comprobación completas se realizan en memoria; no se añade paginación de servidor ni un circuito de grandes exportaciones en segundo plano. Valide rendimiento, permisos, modelo y custodia con el volumen real antes de la implantación en producción.

## Verificación de la entrega

Pruebas aisladas de acceso Audit frente a Quality, rol simulado, lectura sin impresión, bloqueo/revocación, alteración de eventos fuera del filtro, enlaces ausentes, conservación de originales y enlaces, cola por secuencia, CSV y cambios de horario. PDF revisados visualmente. Sin eventos ficticios ni recuperación de cadena en la base real. Los resultados finales y comparación de base/arranque se documentan en `ACTUALIZACION_PNT_GEN.md`.
