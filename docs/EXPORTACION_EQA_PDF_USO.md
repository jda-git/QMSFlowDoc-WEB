# Exportación PDF de evaluación externa de la calidad (EQA)

Actualización: 29/10/2026. Ocho modelos `QMS-EQA`, versión de consulta 1.0. No sustituyen los informes originales del proveedor, una evaluación científica, la acreditación del alcance o la aprobación institucional de los registros.

## Dónde se utiliza

En **Evaluación EQA**, `/eqa`, abra **Exportar registros EQA en PDF**. Se requiere lectura e impresión de **EQA**.

Seleccione el modelo, programa y registros que correspondan. Los selectores solo ofrecen hijos del padre elegido; cambiar padre/modelo reinicia la selección dependiente. **Actualizar selección** recarga los datos disponibles y borra las selecciones anteriores. La elección de papelera afecta solo a los informes, no a las tablas de gestión ni a sus estados.

También hay accesos rápidos **Ficha PDF** en el catálogo y **Expediente de ronda PDF** al gestionar una ronda. Aplican la opción de papelera del panel. Ninguna descarga guarda primero el formulario: use el circuito normal de guardado si quiere que el PDF incluya una edición pendiente.

## Los ocho modelos

| Modelo | Selección y contenido |
| --- | --- |
| Catálogo | Todos los programas disponibles, incluidos estados HISTORICAL/SUSPENDED, ordenados por código/ID. Campos propios del programa, sin hijos. |
| Ficha de programa | Programa completo, todas sus inscripciones/coberturas y referencias resumidas de sus rondas, de todos los años. Muestras y desviaciones completas se consultan en el expediente de ronda. |
| Inscripción | Una inscripción del programa: año/estado, solicitud/confirmación, participante, responsable ID, coste, criticidad, existencia de referencia de evidencia y notas. |
| Cobertura de prueba | Un vínculo del programa: método ID, prueba, panel, tipo de resultado, nivel de cobertura, criticidad, marca de alcance acreditado y notas. No consulta el método ni acredita su alcance. |
| Listado de rondas | Todos los programas o uno, y un año o todos. Filtra **Year guardado**, no año de recepción/envío. Incluye canceladas/cerradas. Orden por año/número/ID, sin hijos detallados. |
| Expediente de ronda | Planificación/recepción/envío/informe, evaluación global guardada y todas las muestras y desviaciones del ámbito. |
| Muestra y resultados | Una muestra: recepción/integridad declaradas, metadatos de descarga, procesamiento, equipo ID, rutina/justificación, remitente/fecha, notas y resultado enviado literal. Sin hermanas, desviaciones o evaluación global del padre. |
| Desviación y seguimiento | Una desviación: causa/impacto/acción, gravedad, estado, CAPA/NC ID, referencias de evidencia, método/resultado/fecha de eficacia y eliminación lógica. Sin muestras, desviaciones hermanas o evaluación interna del padre. |

Los registros individuales llevan contexto mínimo actual del programa; muestra/desviación también identifican su ronda. No incorporan criterios, inscripciones o documentos del programa como si fueran información histórica aprobada de ese registro.

## Papelera y selección histórica

Por defecto se excluyen registros en papelera y todos los que estén bajo un programa/ronda en papelera, aunque el hijo no tenga marca de eliminación. Al marcar **Incluir papelera y padres archivados**, se ofrecen y exportan expresamente esos registros, con sus marcas/fechas/actores ID donde el modelo los conserva.

No se restaura, reactiva, aprueba o elimina nada al consultar. Se comprueba la pertenencia programa-ronda-registro en servidor: no basta conocer un ID ni mantener una selección antigua. Un padre inexistente o fuera de ámbito bloquea la ficha; no se añaden huérfanos por inferencia. No se reconstruyen eliminaciones físicas o versiones históricas que no estén guardadas.

Un listado sin coincidencias se emite como vacío, no como prueba de que no se requiera EQA o se haya cumplido la periodicidad. No hay límite de 500 filas. En el listado anual se puede dejar el año vacío para incluir todos, también años guardados atípicos; un año elegido debe estar entre 1 y 9999.

## Datos conservados y exclusiones

Se imprimen los datos funcionales guardados y sus ausencias, sin completar resultados, fechas o responsables. Los decimales conservan su precisión almacenada. Coste no presupone moneda; score no presupone escala/unidad. Temperatura/volumen de recepción se presentan como valores guardados sin inventar unidades que el modelo no conserva. Fechas de origen sin convertir ni inferir zona; captura/emisión UTC.

El campo **SubmittedResultsJson** se imprime literalmente, tanto si contiene JSON como texto libre. No se ejecuta, interpreta como instrucciones, recalcula o valida su estructura, unidades o concordancia con el informe externo. La integridad y el checksum del archivo son declaraciones guardadas, no una comprobación del FCS.

Se omiten automáticamente nombres/rutas técnicas de archivos y credenciales/URL de plataformas externas. Las evidencias se representan solo como referencia declarada presente/ausente; no se comprueba disponibilidad y no se adjuntan informe, certificado, justificante, FCS o evidencias de procesamiento/envío/eficacia. Los botones anteriores de descarga de archivos originales conservan su circuito independiente.

Los ID de responsables, evaluador, remitente, equipo, método y CAPA/NC se conservan sin consultar sus fichas, identidades o permisos de otros módulos. Un vínculo CAPA/NC no acredita existencia o cierre, ni genera una acción nueva. Una marca de alcance acreditado o criticidad no verifica acreditación, cobertura suficiente o cualificación del proveedor.

Estados/fechas y textos de eficacia pueden ser incoherentes: se conservan sin promoverlos a conformidad. El modelo de desviación no tiene actor/fecha de cierre, verificador independiente de eficacia, responsable/plazo estructurados separados: no se inventan. La ficha actual del programa no reconstruye la configuración/criterios históricos al participar en cada ronda. No hay versión aprobada inmutable acreditada por esta copia.

Los campos libres pueden contener información sensible introducida por el usuario: evite datos de pacientes, contraseñas o enlaces con tokens. La exclusión de campos técnicos no anonimiza el contenido de notas/resultados.

## Permisos, auditoría y custodia

Los selectores y exportaciones requieren cuenta activa/no bloqueada y permisos vigentes EQA de lectura/impresión. Se resuelven roles actuales; una pestaña antigua o un rol simulado no conserva derechos. La descarga revalida permisos/cuenta después del renderizado. No se crean permisos ni excepciones nominales nuevas.

Cada informe usa una instantánea transaccional sin seguimiento, independiente del contexto de edición de la página. Incluye emisor actual, captura UTC, ID de emisión, modelo y huella de instantánea. Antes de entregar bytes se registra `EXPORT_EQA_PDF` en auditoría HMAC con ámbito/filtros/IDs, papelera/año, captura y huellas de instantánea/PDF. Revocación, bloqueo o fallo de auditoría impiden la descarga. Consultar los selectores no altera registros o estados.

Descarga directa en memoria, sin crear un archivo persistente de exportación. El PDF no está firmado digitalmente, cifrado o archivado en custodia institucional y no certifica conformidad ISO 15189. La huella por sí sola no sustituye firma o comprobación independiente del archivo descargado. El laboratorio debe validar plantillas, concordancia PNT, acceso/destino, retención y respaldo.

## Pendiente fuera de esta fase

Validación científica/institucional del contenido y criterios, revisión del circuito heredado de evaluación/cierre/enmiendas, seguimiento estructurado de desviaciones donde falten campos, versiones históricas de criterios/evidencias y custodia definitiva. No se recalculan indicadores del dashboard ni se modifican inscripciones, evaluaciones, muestras, enlaces CAPA o cierres existentes. La adaptación común de Ambiental continúa por separado.
