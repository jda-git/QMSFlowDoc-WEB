# MiniLIS: recepción técnica y recibos agregados

31/10/2026. Lector `MLIS-REC-1.0`, formato MiniLIS 4.9.1.0. No es un importador de filas clínicas ni un cálculo/aprobación institucional de indicadores.

## Acceso y finalidad

Concordancia de indicadores → Fuentes externas → **MiniLIS · recepción técnica de paquetes desde-hasta**, ruta `/quality/minilis-packages`. Sin otra entrada en el menú lateral.

La lectura genera una vista previa tipada y permite firmar un recibo técnico con huellas, cifras agregadas y brechas. No guarda los ficheros seleccionados, claves de muestra, actores, contextos, filas de CSV ni texto libre de PDF. No crea resultados en el cuadro de indicadores ni altera Métodos, Personal, NC/CAPA, continuidad, inventario o documentos.

El paquete original sigue bajo custodia del laboratorio. El recibo no sustituye esa evidencia, su firma/aprobación ni la aceptación de población, objetivos y reglas. La custodia del paquete bruto queda **bloqueada/no habilitada** en este circuito, también si el índice declara ausencia de identificadores.

## Selección y periodo

Seleccionar juntos los once archivos, del mismo envío:

- 00_INDICE.pdf
- 01_ACTIVIDAD.pdf
- 02_INDICADORES.pdf
- 03_RECEPCION.pdf
- 04_TRAZABILIDAD.csv
- 05_VALIDACIONES.pdf
- 06_PANELES.pdf
- 07_ACCESOS.csv
- 08_COPIAS.pdf
- 09_USUARIOS.pdf
- 10_CONTINGENCIA.pdf

Se admiten sufijos locales de descarga como «00_INDICE (1).pdf». No se aceptan rutas, ZIP, nombres ajenos ni dos nombres que correspondan al mismo archivo lógico. No se mezclan documentos del primer envío con un índice generado después, aunque visualmente parezcan iguales.

El intervalo **desde-hasta se lee del índice**, no se impone un mes natural ni un límite de 366 días. Por ejemplo, 30/09/2026 a 31/10/2026 conserva ambos extremos. No se renombra simplemente «octubre». Se exige coherencia del periodo entre documentos; Usuarios puede ser una captura actual sin periodo, no un historial de altas/bajas.

Para estudiar otra franja, descargar otro paquete en MiniLIS. No modificar manualmente la fecha de un recibo para cambiar su cohorte. Los criterios exactos de inclusión, extremos, zona y corte de abiertos siguen sujetos al contrato de la fuente, no se deducen de una etiqueta de fecha.

## Comprobaciones del lector

Se comprueban los once nombres, límites de tamaño, versión admitida inequívoca, periodo, generación UTC y las diez huellas declaradas por el índice. Se calcula además la huella propia del índice y la del conjunto canónico. Una huella coincidente demuestra coherencia con el manifiesto leído, no autoría, firma externa ni que no se hayan sustituido índice y documentos conjuntamente.

Los PDF se leen como texto con PdfPig 0.1.16 fijado, sin OCR, navegación ni ejecución de instrucciones/acciones incluidas en el documento. Formato desconocido, texto ausente, PDF dañado/no legible, manifiesto incompleto, versiones distintas, periodos contradictorios o huellas divergentes impiden la recepción. No se extraen rutas aportadas por un archivo ni se ejecutan comandos de su contenido.

Los CSV requieren UTF-8 y las cabeceras exactas del formato admitido, con punto y coma y comillas/multilínea válidas. Se rechazan claves de muestra vacías/duplicadas y fechas no reconocibles sin mostrar la fila. Las claves se usan temporalmente para contar/deduplicar en el propio paquete, no se conservan ni se usan para deduplicar entre paquetes.

Límites: 4 MiB por archivo, 20 MiB por paquete, 1-20 páginas por PDF, 300.000 caracteres extraídos por PDF, 50.000 filas por CSV y 8192 caracteres por campo. Se limita a una lectura simultánea por proceso; no se mantienen colas de paquetes. La profundidad del lector PDF se limita a 128. Estos controles reducen exposición, pero no equivalen a antivirus ni a aislamiento de CPU/memoria de un proceso hostil; el acceso está autenticado y debe desplegarse bajo la política de seguridad del servidor.

## Vista previa: cifras y estados

Se muestran las once métricas declaradas por el resumen, con sus unidades, numeradores/denominadores, completados/abiertos y mediana/P90 cuando existen. No se recalculan TAT desde las filas de trazabilidad ni se transforman en índices institucionales.

- Un 0% con denominador positivo conserva su cero y sus recuentos.
- «Sin datos» conserva un resultado no disponible, no cero.
- «Sin casos completados» conserva abiertos y ausencia de duración; no se muestra TAT cero.
- Un denominador cero no genera 0% ni 100%.
- Mediana y P90 en horas no se convierten en media, ni se suman entre paquetes.
- Proporciones incoherentes con numerador/denominador o redondeo, recuentos fuera de formato y P90 inferior a mediana se rechazan.

Trazabilidad aporta únicamente número de filas/claves distintas observadas, adquisiciones/validaciones, relaciones muestra-panel, diferidos y advertencias de fechas/orden. No se conservan nombres de paneles de las filas ni se considera que panel=muestra=estudio. Si el recuento observado difiere de la actividad resumida se mantiene una brecha visible, sin sustituir denominadores. Las fechas sin sufijo de zona se señalan: la cabecera declara UTC, pero no se da por aceptada institucionalmente esa interpretación.

Accesos aporta solo número de eventos, contextos no vacíos y contextos con marcas identificativas. Se descartan todos los contenidos de Contexto y sus campos de actor/entidad/identificador, incluso si no se detecta una marca. La búsqueda de marcas es una alerta, no un detector exhaustivo ni una certificación de anonimización. Los PDF de recepción/usuarios también pueden ser identificables y no se conservan en bruto.

Los borradores de paneles no se aprueban automáticamente. Cero copias/contingencias en el paquete no se convierten en disponibilidad o recuperación satisfactoria. Salvedad e incidencia pueden solaparse; no se suman como muestras distintas. Reapertura no equivale automáticamente a rectificación prevenible con impacto.

## Firmar recibo y tratar duplicados

La vista previa es temporal, vinculada a la cuenta y al circuito. Caduca a los 15 minutos; otra lectura, descartarla, actualizar historial o salir del circuito impide usar el ticket anterior. Motivo y contraseña actual permiten conservar un recibo agregado, no los documentos. No introducir datos identificativos en el motivo.

El servidor conserva su propia instantánea de la vista previa: no acepta que el navegador sustituya cifras/fechas/huellas al firmar. Si cambió el historial o caducó el ticket, releer y cotejar antes de continuar. El recibo fija versión/alcance del lector, datos tipados, huellas, brechas, motivo, autor y fecha REAL de firma; la generación declarada de MiniLIS no se usa como fecha de firma.

El mismo paquete no se duplica para la misma versión del lector. Otro envío con huella distinta puede conservarse aunque su intervalo coincida o se solape; se avisa y no se reemplaza otro recibo. Un lector futuro con otra versión puede conservar una nueva interpretación sin sobrescribir la anterior. No sumar porcentajes, medianas, P90 o poblaciones solapadas.

No hay edición/borrado de recibos: la historia refleja lo leído y firmado. Un error de origen se resuelve con el paquete corregido y otro recibo, conservando el anterior; no rehacer el manifiesto en QMS para ocultar una divergencia.

## Permisos, auditoría y PDF

Lectura de Calidad y Documentos, cuenta activa/no bloqueada. Procesar y firmar recibo técnico exige edición de Calidad y lectura de Documentos, con contraseña actual al firmar; no usa el permiso de aprobación para simular aprobación institucional. PDF exige lectura e impresión de ambos apartados. Se revalidan los permisos actuales de la base, no un rol antiguo del navegador.

PDF de vista previa o de un recibo histórico: centro, emisor/emisión, periodo y generación de origen, fuente/lector, firma real cuando exista, limitaciones de custodia, cifras/estados, recuentos observados, huellas y brechas. Se distingue el alcance FIJADO de la situación del historial actual. No se vuelven a certificar originales externos; el PDF no incorpora firma digital ni cifrado/custodia definitiva automáticos.

Los recibos y la auditoría se autentican mediante HMAC; alteración/borrado SQL se detecta, y la aplicación impide sobrescribir/borrar con ORM. Antes de entregar un PDF se revalida historial/permisos y ticket si procede; concurrencia, caducidad, retirada de permisos o fallo de auditoría impiden entregar. Los bytes exactos del PDF quedan auditados.

## Pendiente para integrar indicadores

Incorporada consulta **Revisar aportación por indicador** en cada recibo conservado: desglose de componentes, estados/recuentos, contratos/evidencia actuales, pendientes y PDF auditado. Véase `REVISION_COMPONENTES_MINILIS_USO.md`. La vinculación por código es una referencia documental, no una equivalencia semántica aceptada.

Conciliar institucionalmente población/cohorte/unidad, relojes/cortes/objetivos, reglas y componentes, privacidad y custodia de evidencia original minimizada. Después programar el circuito separado de importación/aceptación por indicador sobre una fuente suficiente. Ni el recibo ni la revisión técnica activan ese proceso o dan por realizadas las comprobaciones del laboratorio.
