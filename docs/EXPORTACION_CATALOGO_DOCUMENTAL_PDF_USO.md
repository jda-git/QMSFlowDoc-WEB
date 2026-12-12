# PDF del catálogo documental

Actualización: 28/10/2026. Modelos de consulta `QMS-DOC-LISTADO` y `QMS-DOC-FICHA`, versión 1.0.

## Dónde y cómo utilizarlos

En **Gestor Documental**, `/documents`:

1. Seleccione una carpeta o **Todos los Documentos**.
2. Si corresponde, escriba la búsqueda por código/título y active **Mostrar Obsoletos**.
3. **PDF del listado filtrado** descarga los metadatos de todos los documentos coincidentes, sin límite de 500 filas.
4. **Ficha PDF**, en cada fila, descarga los metadatos completos del documento y de todas sus versiones registradas. No depende de la opción de mostrar obsoletos ni combina filtros con la identificación del documento.

Los botones requieren lectura e impresión de Documents. El servicio comprueba los roles actuales de la cuenta, su actividad y bloqueo tanto al capturar como antes de entregar el archivo. La aparición de un botón en una pestaña antigua no conserva un permiso revocado. Fallar el registro de auditoría también impide entregar el PDF.

La descarga se prepara de nuevo desde la base: no incorpora modificaciones del formulario pendientes de guardar ni garantiza reproducir una tabla abierta antes de una edición concurrente. El PDF tiene su propio orden, **código e ID**, anunciado junto al botón y dentro del archivo; no reproduce la ordenación por columnas de la pantalla.

## Alcance del listado

- Carpeta exacta, sin incluir automáticamente subcarpetas, igual que el selector de la tabla.
- Búsqueda por código o título, sin distinguir mayúsculas, sin reinterpretar el texto como SQL, comodines o expresiones.
- Obsoletos excluidos salvo activación expresa. Otros estados, incluido RETIRED, no se eliminan por ese interruptor.
- Papelera siempre excluida. Una carpeta que ya no existe se rechaza; no se sustituye silenciosamente por todas.
- Código, título, tipo y carpeta actuales con sus ID, área/proceso, estado guardado, periodicidad y próxima revisión guardadas y versiones marcadas actuales con sus ID.
- Todas las coincidencias; si no hay ninguna, se declara expresamente. No es prueba de completitud del índice institucional.

No se sustituye un intervalo nulo por doce meses ni se interpreta APPROVED como certificación de vigencia operativa. Un catálogo puede contener borradores, versiones candidatas y documentos retirados. La vigencia real se evalúa con el circuito correspondiente.

## Alcance de la ficha

Además de los datos anteriores, incluye:

- Responsable por su ID registrado, sin consultar su nombre actual, competencia o designación.
- Fechas de creación y actualización del registro documental.
- Todas las versiones registradas: ID, etiqueta, mayor/menor, marcas actual/candidata, resumen de cambios, fecha y autor ID de creación, entrada en vigor y vencimiento de autorización urgente, aprobador ID y fecha de aprobación guardados.
- Hash SHA-256 y MIME declarados de cada versión. El hash se identifica como **registrado, NO verificado**: el servicio no abre el archivo.

Las versiones se presentan por creación descendente e ID. Si ninguna está marcada actual, no se toma la última como sustituta. Si hay varias actuales, o una actual y candidata simultáneamente, se informa sin elegir, corregir, publicar o aprobar ninguna. Las ausencias se muestran como tales; no se inventan fechas o firmantes.

No se imprime la ruta local, el nombre técnico de archivo, el identificador/ETag de nube, los tokens de concurrencia ni datos internos de cuentas. Los ID de autor/aprobador son referencias guardadas, no firmas ni comprobaciones de identidad/independencia.

## Diferencia respecto a imprimir el archivo

**Ficha PDF** es un registro de metadatos, no una conversión del contenido a PDF. El botón anterior de impresora mantiene su circuito independiente de impresión/descarga del archivo original y sus controles. Esta actualización no modifica las marcas de agua, aprobación, publicación, sucesión, copias controladas o conservación de ese archivo.

Los expedientes de revisión/aprobación, lectura nominal, publicación, copias controladas, documentos externos y conservación tienen sus propias pantallas y registros. No se agregan ni se certifican sus resultados dentro de esta ficha. Tampoco se incorpora el historial global de eventos o se reconstruyen metadatos históricos del catálogo.

## Trazabilidad, seguridad y custodia

La consulta utiliza una instantánea transaccional sin seguimiento EF. El PDF incluye emisor actual, captura UTC, identificador de emisión, versión del modelo y huella de la instantánea. Las fechas de origen se conservan sin convertir o inferir una zona no guardada.

Antes de devolver los bytes se registra `EXPORT_DOCUMENT_CATALOGUE_PDF` en la auditoría HMAC, con origen/filtros, captura, ID de emisión y huellas SHA-256 de instantánea y PDF. Los datos de documentos y versiones no se modifican al imprimir; la nueva exportación es una actividad auditable independiente. No se crea un archivo de exportación persistente en el servidor.

El PDF descargado no está firmado digitalmente, cifrado ni depositado automáticamente en una custodia institucional. El laboratorio debe definir destino, destinatarios, acceso, conservación, respaldos y aprobación de las plantillas. La huella por sí sola no equivale a firma o prueba de integridad independiente del archivo descargado. Ningún modelo certifica cumplimiento ISO 15189.

## Pendiente fuera de esta fase

Validación institucional de contenido/plantillas, concordancia con el índice documental aprobado, custodia definitiva, exportación de subconjuntos/lotes y revisión de circuitos del archivo original si se solicita. La implantación común de Métodos, IQC/EQA y Ambiental continúa en fases separadas.
