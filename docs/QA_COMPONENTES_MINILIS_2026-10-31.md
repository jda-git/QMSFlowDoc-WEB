# QA - MiniLIS: revisión por indicador

## Alcance implementado

MLIS-COMP-1.0, sin cambios de esquema/tablas. Desde un recibo agregado conservado se consulta `/quality/minilis-packages/{id}/components`. Las once métricas declaradas se reparten una sola vez en diez componentes para I-01/I-02/I-03/I-06/I-07/I-12. Se preservan estados, unidades y recuentos; no se deducen resultados institucionales.

Contratos actuales por código, referencia de evidencia fijada y brechas. La coincidencia del código no prueba correspondencia semántica con MiniLIS. Un contrato documental vigente no habilita importación/aceptación. No se ejecutan reglas desde textos libres ni se considera realizado el contraste humano. No hay nuevas decisiones de aprobación ni filas asistenciales. Concordancia técnica actualizada a 1.28.

PDF de consulta actual, no acta firmada ni reemisión histórica del recibo: identificación, origen/intervalo, versiones/huellas, privacidad/control, contrato/evidencia, componentes y pendientes. Emisión auditada HMAC con huella de bytes exactos; lectura coherente en transacción y nueva comprobación posterior al render. Identidad/permisos actuales; cambios de historia, evidencia o día invalidan la instantánea mostrada. Las referencias a evidencia no recertifican los bytes originales.

## Pruebas seleccionadas

Primera ejecución: 142 correctas, sin fallos ni omisiones, 34 s; `scratch/minilis-components-qa/targeted.trx`. Incluye MiniLIS, contratos de fuentes, concordancia y la nueva revisión. Compilación sin errores; cuatro advertencias heredadas en los proyectos recompilados, ninguna nueva propia.

Pruebas nuevas: asignación exclusiva de métricas/unidades/componentes; consulta sin escrituras; solo recibo conservado; diferencias sin datos/cero/sin completados; contrato vigente sin aceptación; retirada/revisión/evidencia; permisos lectura/impresión de ambos apartados, solo lectura; alteración SQL de ambas historias; revocación concurrente, evidencia concurrente y fallo de firma; fecha/revisión/recibo erróneo; mutación del DTO del llamante; solapamientos sin suma; privacidad, huella auditada, HTML de los seis indicadores y autorización de ruta.

## PDF

Primera versión generada y renderizada: siete páginas A4 (alcance y una por indicador), todas inspeccionadas visualmente, sin recortes/solapamientos. Se mejoró la presentación de referencias nulas para mostrar «sin registrar», «ninguna» y «no aplicable», y se hicieron inmutables las listas internas de asignación.

Versiones definitivas regeneradas por la batería completa: siete A4 de componentes y siete de concordancia 1.28, catorce páginas renderizadas e inspeccionadas completas. Comprobados texto/cabecera/pie/paginación/márgenes exteriores, seis códigos, estados ausentes y ausencia de marcadores identificativos ficticios de origen. No se ha reducido letra ni alterado la plantilla común. Artefactos ficticios en scratch ignorado por Git; no se utilizan como evidencia clínica real. Comprobaciones programáticas repetidas tras finalizar la batería, correctas.

## Base real antes del reinicio

Modo solo lectura: 142 tablas, quick_check=ok; un recibo MiniLIS existente del operador, cero contratos y 132 eventos de auditoría. No se altera ni se reemplaza ese recibo. Verificación HMAC válida, 35 históricos recuperados, checkpoint `48b42eb0-77aa-4f5a-a407-ceb1ad61fbad`. Huellas de esquema/filas registradas en scratch para contraste posterior, sin emitir filas ni datos clínicos. No hay migración en esta fase.

Metadatos conservados, sin lectura del contenido de secretos: clave HMAC 44 bytes / 24/07/2026 15:24:23; ancla 14297 bytes / 27/10/2026 16:53:38. Se detuvo exclusivamente la aplicación de este proyecto validada por ruta, PID 3460, para recompilar.

## Regresión completa y reinicio definitivo

Batería final: **2233 correctas, 0 fallos, 0 omisiones**, 11 min 15 s. TRX `scratch/minilis-components-qa/compliance-final.trx`: total/ejecutadas/correctas 2233, fallidas/no ejecutadas 0. Son 17 casos nuevos respecto a 2216 de la fase anterior. No se editó código durante esta ejecución; únicamente documentación y análisis de artefactos. Compilación definitiva sin errores y con cuatro advertencias heredadas, sin advertencias nuevas propias.

Preservación comprobada antes y después del arranque: huellas de esquema y filas de las 142 tablas idénticas a las registradas al comenzar esta fase. Un recibo existente del operador conservado, cero contratos, 132 eventos; quick_check=ok y estado de claves foráneas sin variación. No hay tablas nuevas, migraciones, recibos ficticios ni resultados institucionales creados por el desarrollo.

Reinicio oculto con lanzador dotnet PID 15256 y aplicación PID 21868, ruta del ejecutable de este proyecto validada. Usa base y claves existentes, HTTPS7130. Login 200; `/quality/minilis-packages` y la nueva ruta de componentes redirigen 302 al login sin sesión. Registro de errores vacío. Se mantienen los avisos heredados del checkpoint de recuperación histórica y certificado de desarrollo no confiable; no se ha modificado su confianza.

Auditoría real posterior válida: 132 eventos, 35 históricos recuperados, mismo checkpoint. Clave/ancla conservan longitud y fecha anteriores; contenido no mostrado. Sin commit ni push en esta fase. La guía de uso está en `REVISION_COMPONENTES_MINILIS_USO.md`.

## Límites pendientes

La importación/aceptación por indicador necesita una fuente suficiente y minimizada, metodología/cohorte/unidad, objetivos/reloj/cortes, correspondencias/componentes, evidencia/custodia y decisiones institucionales. No se rellenan estas carencias con actividad de paneles, accesos, valores sin datos, medianas o estado documental. La presente fase no ejecuta comprobaciones reales reservadas al laboratorio ni certifica conformidad ISO.
