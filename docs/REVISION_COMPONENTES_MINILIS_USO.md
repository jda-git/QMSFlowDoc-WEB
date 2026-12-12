# MiniLIS: revisión técnica por indicador

Modelo MLIS-COMP-1.0. Complementa la recepción técnica MLIS-REC-1.0 y los contratos documentales FUE-TEC-1.0; no cambia sus firmas ni añade un catálogo normativo de fórmulas/metas.

## Acceso y finalidad

En Calidad → concordancia de indicadores → Fuentes externas → Recepción MiniLIS, abrir un recibo conservado y pulsar **Revisar aportación por indicador**. La ruta tiene la forma `/quality/minilis-packages/{id}/components`.

Se requiere un recibo ya registrado: la vista previa de archivos no es un registro firmado. La revisión lee sus agregados, nunca los originales del disco ni los CSV identificables. No hace falta volver a subir el paquete para consultar un recibo existente.

La pantalla muestra el intervalo desde-hasta original, firma del recibo, versión de MiniLIS/lector/reglas, huella del paquete, advertencias de privacidad/control y otros recibos solapados. No fuerza un mes, suma periodos ni sustituye recibos.

## Qué se muestra por indicador

| Indicador | Aportación conservada del paquete | Lo que no demuestra |
|---|---|---|
| I-01 | Rechazo, salvedad e incidencia, cada uno con su cifra/estado/recuentos originales. | Población elegible completa, causa/impacto ni unión de muestras afectadas. No sumar componentes solapados. |
| I-02 | TAT total/adquisición/analítico, mediana/P90, completados/abiertos y estado fuera de plazo. | Cumplimiento por objetivo, prestación/urgencia o reloj institucional. No sumar medianas/fases ni interpretar ausencia de datos como cero. |
| I-03 | Actividad de muestras y relaciones muestra-panel, con unidades distintas. | Estudios repetidos, planificación, causa o no evaluabilidad. |
| I-06 | Agregados observados de trazabilidad y accesos; problemas de zona/hitos. | Población y evaluación de trazadores clínicos muestra-FCS-análisis-informe, lotes/versiones/recuperación. |
| I-07 | Reaperturas declaradas; comunicación clínica como componente separado sin fuente equivalente. | Rectificación prevenible con impacto ni comunicaciones requeridas/temporizadas. |
| I-12 | Actividad por servicios peticionarios. | Satisfacción, encuestas, consultas, feedback o respuesta/cierre de reclamaciones. |

Las once métricas del recibo se asignan una sola vez al desglose técnico; no se generan numeradores ni porcentajes nuevos. «Sin datos», «sin casos completados», cero con denominador positivo y denominador cero mantienen sus estados diferentes. Los recuentos observados del CSV no corrigen las cifras del resumen.

## Contratos y documentos

Cada indicador consulta el expediente documental del mismo código, muestra su última entrada, definición activa/secuencia y situación actual. Si el contrato está retirado, no se reutiliza una definición antigua. Si falta contrato o su evidencia/revisión ya no es vigente, se señala.

**La coincidencia del código no demuestra que el contrato describa MiniLIS.** La correspondencia de sistema, campos, cohortes y componentes requiere contraste explícito del laboratorio. Una conciliación documental local vigente tampoco acepta este paquete ni permite calcular automáticamente el indicador.

Se muestra código/título/versión/ID/huella del documento fijado al registrar el contrato. Su elegibilidad documental actual se consulta de nuevo; los bytes originales no se releen ni recertifican desde esta pantalla. El documento se gestiona en el Gestor Documental; la definición/revisión, desde **Consultar/registrar contratos y evidencia**. No copiar identificadores de pacientes ni CSV brutos al texto del contrato.

Los pendientes técnicos de cada componente permanecen visibles aunque exista un contrato vigente. Esta versión no permite marcarlos como realizados ni guardar un acta de aceptación. No interpreta texto libre del contrato como reglas ejecutables ni promete completar una integración a partir de un resumen insuficiente.

## PDF y controles

**PDF revisión por indicador** genera una copia de la consulta actual: identificación del recibo, intervalo, fuente, reglas, huellas, límites, seis indicadores, referencia documental/estado, cifras por componente y pendientes. No es el PDF histórico del recibo ni un acta de conciliación firmada. Si el contrato cambia, una nueva consulta reflejará su situación actual; el recibo original no cambia.

Se verifican ambas historias HMAC (recibos y contratos) y los permisos vigentes de Calidad/Documentos. Consulta requiere lectura; PDF, lectura e impresión de ambos. Una cuenta de solo lectura con impresión puede exportar sin adquirir autoridad de aprobación. No se exige contraseña para emitir una copia de consulta ni se crean decisiones en nombre del operador.

La exportación exige la misma instantánea mostrada. Cambios de recibos, contratos, evidencia, revisión civil o reglas invalidan la copia pendiente. Tras generar los bytes se vuelven a comprobar permisos e instantánea; fallo de auditoría o concurrencia impide la entrega. Se registra huella SHA-256 de los bytes exactos en auditoría HMAC, antes de descargar. No implica firma digital, cifrado ni custodia definitiva automática del PDF.

La revisión de componentes no añade tablas ni modifica el recibo. La lectura no escribe; exportar añade únicamente el evento técnico de emisión. No crea indicadores, metas, aceptaciones, aprobaciones, filas asistenciales ni usuarios.

Actualización posterior: el usuario ha elegido la vía **manual** para completar las fuentes. Desde Fuentes externas o recepción MiniLIS, **Registro manual con evidencia y firma** permite introducir agregados acreditados por periodo/ámbito, con contratos/evidencia y revisiones HMAC/PDF. Es otro circuito con su propia tabla y reglas IND-MAN-1.0; no transforma esta revisión técnica ni el PDF MiniLIS en indicadores aceptados. Guía `REGISTRO_MANUAL_INDICADORES_USO.md`. La aceptación institucional permanece reservada al laboratorio; la ampliación del exportador no es necesaria para usar el registro manual.
