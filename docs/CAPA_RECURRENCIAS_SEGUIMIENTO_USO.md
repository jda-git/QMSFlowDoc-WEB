# Recurrencias entre expedientes y seguimiento de CAPA

Versión 1.3-recurrencias-seguimiento, 30/10/2026. Ampliación de fuentes de I-08; no cálculo ni aprobación institucional del indicador.

## Vínculo explícito de recurrencia

Desde No Conformidades → Plan, ejecución y eficacia, consulte la CAPA del NUEVO expediente y elija Vincular recurrencia a otro expediente. Se necesita un plan original activo del caso recurrente y una NC abierta. No se crea otra acción CAPA.

1. Seleccione la CAPA antecedente de OTRA NC. Puede estar cerrada o no tener aún control estructurado, pero no estar archivada ni carecer de NC disponible. QMS no decide automáticamente cuál es anterior ni compara textos para inferir recurrencia: contraste cronología, proceso y mecanismo con evidencia.
2. Indique la fecha real de ocurrencia (hasta hoy). Puede ser anterior al plan del nuevo caso; no se confunde con fecha de detección/alta ni se retrofecha el registro en QMS.
3. Justifique criterios y evidencia de la relación, impacto, medidas provisionales y seguimiento/comunicación a los responsables de ambos expedientes. Seleccione la versión actual/aprobada/en vigor del Gestor Documental y confirme motivo/contraseña.
4. QMS fija identidad/estado observado del antecedente y evidencia, y conserva el vínculo con auditoría HMAC. Se rechazan el mismo caso, vínculos activos duplicados y ciclos A → B → A. No reabre NC ni cambia estados o plazos por guardar el vínculo.

Permisos: edición/aprobación de Calidad y lectura de Documentos, cuenta activa/no bloqueada y contraseña propia. Los vínculos erróneos solo se retiran por administrador como última decisión activa del caso de origen, con motivo/evidencia y respetando dependencias. No se editan ni borran; el historial completo permanece en el caso de origen. Retirada factual no equivale a resolver una recurrencia real.

## Efecto en el antecedente

El control del antecedente muestra entradas, origen CAPA y fecha de ocurrencia de los vínculos activos recibidos. Si el origen está archivado/no visible, se conserva la referencia y el pendiente: no desaparece por archivo. No se muestran sus datos archivados completos a quien no tenga acceso administrativo.

Un vínculo nuevo requiere nueva valoración específica del conjunto actual. Una verificación favorable anterior se conserva como hecho histórico, pero ya no basta por sí sola para una eficacia favorable vigente/conciliada. Conciliar mientras falta esa revisión propone DONE (pendiente), no una declaración automática de ineficacia. No se reabre la NC automáticamente. Si ya estaba cerrada tras conciliación, valore su reapertura explícita en el circuito principal antes de registrar nuevas decisiones.

En la nueva verificación:

- Consulte todos los vínculos activos y su evidencia. Explique su impacto en los hallazgos frente a criterios y en el periodo observado, además de las medidas/seguimiento. Debe verificar otra persona que el ejecutor.
- Confirme expresamente el conjunto mostrado. Si cambia durante la operación, actualice y vuelva a revisarlo: no se hereda el reconocimiento de un conjunto anterior.
- La fecha de verificación no puede ser anterior a los episodios que afirma haber revisado. Si un episodio vinculado cae DENTRO del periodo observado, no se puede declarar ausencia de recurrencia; un resultado Eficaz exige además ausencia observada en ese periodo. No cambie el periodo para ocultar hechos: debe responder al plan y a evidencia real.
- Un episodio previo a un nuevo periodo no se borra: su impacto debe quedar valorado y justificado. QMS comprueba cronología y declaración, pero no sustituye la evaluación técnica del laboratorio ni prescribe cuándo una acción es eficaz.
- Después, concilie explícitamente la ficha. Un antecedente sin control requiere registrar primero sus fuentes contrastadas; los botones heredados no permiten eludir un vínculo recibido.

Una retirada administrativa del vínculo por error deja de contarlo como activo, conservando su declaración y retirada en la historia de origen. Esto puede dejar de exigir una revisión de un vínculo declarado erróneo; no retira ni vuelve a aprobar las decisiones clínicas anteriores. La institución debe validar la autoridad y evidencia de la corrección.

## Seguimiento por periodo

Desde el control CAPA → Seguimiento por periodo y pendientes anteriores, ruta /quality/capa-followup. No hay nueva entrada lateral. Por defecto se propone el trimestre de la fecha local actual; el usuario puede elegir cualquier inicio/fin coherentes y pulsar Consultar.

Se agrupan TODAS las CAPA visibles, sin recorte de filas:

- Anteriores al periodo: objetivo ORIGINAL previo al inicio, tanto pendientes como con situación documental favorable. No se eliminan automáticamente por VERIFIED ni por cierre de NC.
- Objetivo original en el periodo: fecha original inclusiva entre inicio y fin.
- Sin original contrastado: no se inventa desde DueDate. Estos faltantes permanecen aunque la ficha heredada diga VERIFIED/CANCELLED o la NC esté cerrada.
- Posteriores al periodo: se muestran separados; no entran en el grupo del periodo por una prórroga.

La tabla tiene desplazamiento para consultar todas las filas. Muestra original, operativo y DueDate separados, estado actual, conciliación, cierre de NC y recurrencias pendientes. La papelera está oculta por defecto y solo un administrador puede incluirla para consulta; su ausencia no acredita que no haya casos.

Atención documental pendiente indica control incompleto, fuente/conciliación discrepante, eficacia no favorable, recurrencias sin valorar o fuente archivada. No equivale a incumplimiento asistencial ni a un cierre formal. Objetivo original vencido y pendiente se avisa cuando el original es anterior al DÍA LOCAL ACTUAL y existe esa atención pendiente; el día del vencimiento aún no se marca vencido. Una prórroga futura no elimina el aviso del objetivo original.

La ausencia de atención pendiente significa únicamente que estos controles documentales están satisfechos en esta captura; no prueba cobertura completa, validez de la evidencia, búsqueda exhaustiva ni conformidad institucional. El estado de NC se muestra aparte, no se imputa su cierre a cada CAPA.

## PDF y límite temporal

PDF de la consulta mostrada conserva alcance, periodo, fecha actual de captura, emisor/huella, los cuatro grupos y todas sus filas. Si cambia la consulta antes/durante la exportación, se exige actualizar. Se auditan los bytes exactos antes de entregar, con permisos de impresión actuales en Calidad y Documentos. El PDF de cada control incluye los vínculos activos recibidos, su pendiente de revisión y las decisiones/recibos de su propia historia.

Es SITUACIÓN ACTUAL agrupada por fechas originales, no reconstrucción de cómo estaban los casos a final del periodo. Puede incorporar altas y hechos posteriores al periodo elegido. No se presenta como acta histórica ni como numerador, denominador o porcentaje I-08. No homologa prórrogas antiguas ni certifica población completa del laboratorio. Para calcular el indicador faltan la conciliación real de cobertura/fuentes y la configuración/aprobación institucional. Copias de consulta sin firma digital ni certificado ISO; gestión/custodia de originales separada.
