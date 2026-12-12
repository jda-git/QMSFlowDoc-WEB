# I-08: CAPA en plazo y eficaz, provisional

31/10/2026. Regla `I08-TEC-1.0`; especificación IND-CIT-EVAL-001 2.1 BORRADOR aportada por el laboratorio, no aprobada institucionalmente. No se dan por realizadas las comprobaciones de fuentes/operadores ni se crean metas/aprobaciones reales.

## Acceso y ámbito

Control CAPA → seguimiento/preparación documental → **I-08 · cálculo provisional con definición explícita de cierre**, ruta `/quality/i08`. Sin otra entrada duplicada en el menú lateral. Los controles CAPA, conciliación de ficha y revisión de inventario siguen siendo fuentes independientes, no se reescriben aquí.

Consultar desde/hasta (1-366 días civiles Madrid). La consulta usa la situación ACTUAL, no reconstruye el cierre a fin de un periodo pasado. Modificar fechas/archivo bloquea guardar/PDF hasta reconsultar. No sumar periodos solapados.

Se exige autenticación y lectura vigente de Calidad y Documentos. Guardar exige edición+aprobación de Calidad, lectura de Documentos, contraseña actual, motivo, evidencia aprobada/actual/en vigor con bytes verificados y contraste individual. PDF exige lectura e impresión de ambos apartados y revalida fuente/ámbito/permisos después de renderizar. Tener permiso de aprobación no aprueba institucionalmente el indicador.

El archivo completo es **solo administrativo**, como en las fuentes. Sin incluir archivo la consulta es parcial y no puede dar un porcentaje completo. Las capturas que incluyen archivo no se muestran ni exportan a usuarios sin esa autoridad, incluso conociendo su ID. Las consultas parciales conservan solo su propia historia/ámbito; no ocultan canceladas/archivadas para mejorar tasas.

## Denominador y fuentes

D contiene todas las CAPA conocidas cuyo objetivo **ORIGINAL de cierre con eficacia** cae en el periodo, extremos incluidos. DueDate heredado o una prórroga no sustituyen ese original. Archivadas/canceladas siguen en D cuando corresponde; sin original no se asignan mediante fechas administrativas y bloquean porcentaje. Anteriores, posteriores, sin original y recurrencias pendientes siguen visibles.

Se exige revisión local de inventario conciliado/actual con archivo incluido. Su declaración coteja maestro, originales, anteriores, recurrencias, duplicados y archivo/canceladas, pero no verifica automáticamente población completa del laboratorio. Cambio/retirada de revisión o fuente invalida actualidad sin reescribir firmas previas.

Para N no basta una marca VERIFIED, CompletedAt o NC cerrada: son necesarios plan/implantación/verificación estructurados, criterios revisados, eficacia EFFECTIVE, ausencia de recurrencia observada en periodo revisado, verificador distinto del ejecutor, fuentes/evidencias actuales y conciliación actual de la ficha correspondiente. Vínculo nuevo de recurrencia obliga a revisar; ausencia de vínculos no prueba búsqueda exhaustiva.

## Definir qué significa cierre

El usuario ha confirmado como definición de diseño **verificación favorable de eficacia Y conciliación de la ficha principal**. Se preselecciona esta definición, pero no las comprobaciones ni el estado de cierre de ningún caso. La confirmación no aprueba institucionalmente el cuadro ni acredita datos reales.

No hay fecha libre de cierre: se usa la más tardía entre verificación declarada y día civil de conciliación REAL de la ficha, vinculada a esa verificación. No se admite otra fecha/evidencia manual ni el cierre global de la NC. Documentar fuente, alcance y límites con evidencia y firma de cada captura. Puede conservarse la definición pendiente, sin porcentaje, si no procede aplicarla todavía.

Se preservan eficacia, independencia y recurrencias sin cambiar fuentes. La firma del cálculo es la firma REAL de esta declaración, no una firma de cierre pasada. Si no hay datos suficientes, conservar pendientes sin tasa, no inventar un cierre.

## Plazo original y política temporal conservadora

Se contrastan original, fechas declaradas de implantación/verificación/cierre y firmas REALES de plan, implantación, verificación y conciliación, por días civiles Madrid. Todos deben estar no después del original para contribuir a N, sin fechas futuras. Registrar hoy una fecha declarada antigua no demuestra cumplimiento histórico; una prórroga no borra demora. Esta es una política técnica conservadora versionada, pendiente de aceptación institucional; no una interpretación aprobada de la norma.

Ejemplo: objetivo original 31/10, implantación y verificación registradas/documentadas antes, eficacia favorable y conciliación real 30/10: el método documental puede tener cierre 30/10, si el resto de controles/contrastes pasa. Si la conciliación se registra 02/11, no cuenta en plazo aunque la verificación declarada sea anterior o se prorrogue a diciembre.

N/D ×100 se muestra siempre PROVISIONAL y a dos decimales. Se bloquea con definición pendiente, archivo oculto, inventario no conciliado/actual, originales faltantes, casos sin contraste o cierre no valorado en cohorte. D=0 no es 100%. Casos declarados abiertos/no eficaces o firmas tardías siguen en D, sin contribuir a N. Periodos en curso/futuros y objetivos aún no vencidos se identifican como tales, no resultados finales.

## Guardar y consultar

La consulta previa preselecciona la definición confirmada, sin reutilizar firmas ni contrastes anteriores. Para cada caso valorar cierre, fuentes, original, eficacia, recurrencias y acciones. Puede conservarse una captura bloqueada con pendientes explícitos. No marcar comprobaciones no realizadas ni introducir datos de pacientes.

Cada captura conserva periodo/ámbito, instante actual, reglas exactas, fuente técnica segura, definición/contraste, resultado, evidencia, motivo y autor/firma real. No copia títulos/narrativas clínicas de NC, descripciones CAPA o texto heredado de eficacia: usa IDs/fechas/estados y huellas de historia para vincular fuentes. No editar/borrar: corregir mediante otra captura; el historial anterior no se recalcula.

## PDF y auditoría

PDF previo e histórico por periodo/ámbito autorizado: centro, emisión/captura, emisor, límites, definición/reglas fijadas, N/D/bloqueos, detalle por caso, originales/prórrogas, firmas/fechas, recurrencias, pertenencia a cohorte y evidencia fijada. Las fuentes primarias tienen sus informes de detalle independientes. «Fuente coincide» no recertifica cierre/archivos históricos.

Fuente/ámbito/elegibilidad/permisos se comprueban tras render y los bytes exactos quedan auditados; concurrencia/revocación/fallo de firma impiden entregar. La historia/datos guardados se vinculan a HMAC; no es firma digital incrustada ni cifrado/custodia definitiva del PDF.

## Reservado al laboratorio

Formalizar institucionalmente la definición de cierre confirmada y la política de firmas tardías; comprobar población/maestro/archivo completos, originales y fuentes contemporáneas, implantación/eficacia/independencia/recurrencias, criterio de observación y custodia. Definir responsables, frecuencia/corte, metas/alertas, procedimientos/aprobación/entrada en vigor. Ninguna prueba técnica ni pantalla acredita esas comprobaciones reales o cumplimiento ISO del laboratorio.
