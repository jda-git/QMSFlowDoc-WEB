# Resumen operativo automático de IQC y EQA

Actualización: 29/10/2026. Definiciones técnicas de cálculo: versión 1.0.

## Dónde está y para qué sirve

En **Mejora Continua → Indicadores**, enlace **Resumen automático IQC/EQA por año y PDF con trazabilidad**. Ruta directa: `/improvement/operational-metrics`. No añade otra entrada al menú lateral.

Permite consultar recuentos/proporciones de registros ya guardados y comprobar qué filas forman sus numeradores/denominadores. Es una primera fuente para conciliar datos con los indicadores de los PNT; **no crea nuevos indicadores I-xx ni sustituye los indicadores manuales aprobados**.

No asigna objetivos, semáforos de cumplimiento, tendencias, revisiones, aprobaciones o acciones. No concede aceptación de controles, liberación de pacientes o validación de equipos/métodos. El control funcional del citómetro registrado en Equipamiento es una fuente distinta, no sumada a los resultados IQC de esta consulta.

## Cómo se consulta

1. Introduzca el año y seleccione IQC, EQA o ambas fuentes. Por defecto solo IQC; EQA aparece como opción únicamente con permiso de lectura EQA.
2. Pulse **Consultar**. La fecha mostrada es la captura UTC, no la fecha de cierre del año.
3. Lea cada definición y su numerador, denominador y porcentaje, junto con los avisos de datos no reconocidos/no utilizables.
4. Abra **Ver registros de origen seleccionados** para contrastar identificadores, fecha/serie IQC y estado/resultado de cada ronda EQA. Se muestran todas las filas seleccionadas, no una muestra.
5. Use **Descargar PDF con trazabilidad** si dispone de impresión. El PDF realiza una consulta nueva; no exporta una pantalla antigua ni modificaciones sin guardar. Si se editaron las fuentes desde la consulta, puede cambiar el resultado.

Cambiar año o fuentes borra el resultado visible para no mostrar recuentos de un ámbito anterior. No hay refresco programado ni envío de correos. La consulta no escribe valores en `QualityIndicators` ni modifica los registros fuente.

## Definiciones IQC

La selección usa el año de `IQCResults.Date`, conservando el calendario guardado sin conversión de zona. Una fecha exactamente igual a `DateTime.MinValue` se considera sin informar y queda fuera de todos los años; se muestra su recuento **global**, que no se atribuye al año consultado. Se incluyen todos los equipos, analitos y niveles: no se deben interpretar como una sola serie homogénea.

- **Filas registradas:** todas las filas con fecha válida para la selección. Son registros IQC, no corridas únicas, pacientes, controles instrumentales de Equipamiento o actividad asistencial total.
- **Estados OK, WARNING y REJECTED:** conteos de la enumeración guardada. No se ejecuta Westgard ni se corrigen decisiones históricas por los valores actuales.
- **Estado no reconocido:** código que no pertenece a la enumeración; no se interpreta como OK.
- **Valor no finito:** valor numérico NaN/infinito. Es un control técnico básico, no validación científica.
- **Diana numéricamente no utilizable:** media/DE no finitas o DE no positiva. No sustituye la validación del material, lote o diana; no cambia el estado guardado.
- **Proporción REJECTED:** `100 × filas con estado REJECTED / todas las filas IQC seleccionadas`. El denominador incluye estados desconocidos y filas con números/dianas no utilizables. Los recuentos de estos problemas deben revisarse antes de interpretar la proporción.

Ejemplo: 4 filas, una REJECTED, una WARNING, una OK y una con código desconocido → 1/4 = 25 % de filas REJECTED; **no significa que se haya rechazado el 25 % de las corridas o pacientes**. El código desconocido se sigue mostrando aparte.

Equipo, analito y nivel son textos guardados; no acreditan un vínculo a equipo físico, método, lote, unidad o versión de dianas. No se reconstruyen resultados eliminados físicamente ni fuentes externas. Los datos de origen completos continúan en IQC y su exportación individual/de serie/historial.

## Definiciones EQA

Se selecciona por `EQARounds.Year`, **no por fecha de recepción, envío o evaluación**. Es una cohorte de rondas de ese año de programa; su evaluación puede pertenecer a otro año.

Solo se incluyen rondas no eliminadas con programa existente y no eliminado. Incluye programas activos, suspendidos e históricos fuera de papelera; no se deduce vigencia clínica del programa. No se consultan muestras, inscripciones, desviaciones, puntuaciones ni informes externos.

- **Rondas del año:** todas las seleccionadas, incluidas canceladas.
- **Canceladas:** estado guardado CANCELLED.
- **Evaluación computable:** deben coincidir las tres condiciones: estado EVALUATED/CLOSED/CLOSED_WITH_ACTIONS; fecha de evaluación informada y distinta de fecha mínima; resultado SATISFACTORY/ACCEPTABLE/ACCEPTABLE_WITH_OBSERVATIONS/UNSATISFACTORY. Es una regla técnica de cálculo, no prueba de revisión firmada, independencia, veracidad de la fecha ni eficacia.
- **No canceladas sin evaluación computable:** resto de rondas no canceladas. No equivale automáticamente a retraso/incumplimiento: incluye NOT_EVALUABLE, pendiente, fechas ausentes o códigos no reconocidos.
- **NOT_EVALUABLE declarado:** rondas no canceladas con ese resultado; no son satisfactorias ni desfavorables por inferencia.
- **RequiresAction declarado:** marca guardada en rondas no canceladas, aunque estén cerradas. No indica por sí sola que exista una CAPA abierta o ineficaz.
- **Estado/resultado no reconocido:** cada ronda se cuenta una vez si alguno de los códigos es desconocido; no se reclasifica por defecto.
- **Proporción UNSATISFACTORY:** `100 × evaluaciones computables UNSATISFACTORY / evaluaciones computables`. Excluye canceladas, pendientes, NOT_EVALUABLE, sin fecha de evaluación o códigos desconocidos. No acredita cobertura de la cartera ni actividad EQA externa a QMS.

Ejemplo: 4 evaluaciones computables, una UNSATISFACTORY → 25 %. Una ronda cancelada con resultado UNSATISFACTORY no se añade al numerador ni al denominador. Una ronda sin fecha de evaluación tampoco entra en esa proporción, aunque su resultado guardado sea satisfactorio.

Los grupos de diagnóstico no son necesariamente disjuntos: una ronda con códigos desconocidos puede contarse también entre las no canceladas sin evaluación computable. No sume todos los recuentos como si fueran categorías independientes.

## Ceros y comparaciones

Denominador cero → **No calculable**, no 0 % satisfactorio. Una base vacía no demuestra ausencia de incidencias ni realización de controles. Los porcentajes se redondean a dos decimales; no se asignan objetivos ni tendencia.

No se suman IQC y EQA en una tasa global ni se calculan promedios de analitos, niveles, scores o unidades heterogéneas. El año seleccionado no equivale a una versión histórica inmutable: editar fuentes antiguas puede cambiar una consulta posterior.

## Permisos, PDF y auditoría

- Entrar y consultar exige lectura de **Calidad (Quality)** y cuenta activa/no bloqueada. EQA exige además lectura de **EQA** cuando se selecciona; no se consulta esa fuente si no está elegida.
- Imprimir exige lectura/impresión de Calidad y, si se incluye, de EQA. No basta el permiso de Calidad para exportar EQA. Se usan roles actuales de la base, no roles antiguos de un circuito.
- La captura usa una transacción y entidades sin seguimiento. Las decisiones de permisos se vuelven a comprobar después; antes de entregar el PDF se comprueba otra vez lectura/impresión y bloqueo/actividad.
- PDF común A4: centro, emisor, año/fuentes, captura/ID, versión de definiciones 1.0, huella de instantánea, fórmulas, recuentos y relación completa de identificadores/campos mínimos de origen. No es una copia completa de cada ficha fuente; utilice los informes de IQC/EQA para ese detalle. No se incorporan comentarios libres, resultados analíticos detallados, FCS, rutas o credenciales de plataformas.
- Auditoría HMAC `EXPORT_OPERATIONAL_METRICS_PDF` con consulta, captura/ID, versión de cálculo y huellas exactas de instantánea/PDF. Fallo de auditoría, revocación o bloqueo durante generación impiden la entrega. El evento acredita generación autorizada, no descarga finalizada por el navegador.
- PDF en memoria, sin custodia final automática, firma digital ni cifrado. La huella no es una firma ni certificación ISO. No se crean registros ficticios para rellenar años sin datos.

## Validación pendiente por el laboratorio

La conciliación técnica ya está disponible desde **Mejora Continua → Indicadores → Concordancia con los PNT**, ruta `/improvement/indicator-concordance`. Usa los doce códigos del IND-CIT-EVAL-001 v2.1 aportado y confirmado como base de diseño, todavía pendiente de aprobación. No es otro cuadro maestro ni crea actas/indicadores/metas. Su uso y brechas se detallan en `CONCORDANCIA_INDICADORES_PNT.md`.

La página del resumen y sus PDF incorporan ahora el aviso específico: la proporción de filas REJECTED no es I-04, y la proporción UNSATISFACTORY de una cohorte Year no cubre los dos componentes de I-05 ni puede sustituirse por su complemento. Las fórmulas operativas siguen en versión 1.0, sin cambios de resultados guardados.

Antes de incorporar cualquiera de estas proporciones a un indicador formal, el responsable debe aprobar su correspondencia con el PNT: población/unidad de análisis, exclusiones, periodo, fuentes/completitud, objetivo y regla, responsable, periodicidad de revisión y actuación. Si el PNT se refiere a corridas, determinaciones, controles por lote o cobertura de prestaciones, no puede sustituirse ese denominador por filas IQC/rondas disponibles.

El resumen no sustituye el estado histórico firmado, la valoración de resultados EQA, la validación del control citométrico ni la gestión de desviaciones. Otras fuentes automáticas y la exportación masiva siguen fuera de esta primera entrega.
