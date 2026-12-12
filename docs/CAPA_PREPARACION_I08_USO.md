# Preparación documental de I-08

Versión técnica 1.0, 30/10/2026. Desde Control CAPA > Seguimiento CAPA > Preparación documental I-08. Ruta `/quality/capa-preparation`.

## Para qué sirve

Consultar juntos los componentes documentales que deben revisarse antes de calcular I-08. No crea un indicador, meta, porcentaje, numerador ni denominador validado. No aprueba la población institucional ni modifica CAPA/NC. El identificador CAPA-PREP del PDF es técnico, no una equivalencia aprobada con un registro institucional.

La consulta refleja la situación ACTUAL al capturar, incluso si el periodo escogido ya terminó. No reconstruye el estado que existía entonces: puede incluir altas, decisiones, conciliaciones y recurrencias posteriores. Seleccionar un trimestre antiguo no convierte esas altas en evidencia contemporánea.

## Uso y lectura de la pantalla

1. Elegir inicio y fin del periodo de objetivos originales y pulsar Consultar. Por defecto se muestra el trimestre actual según la fecha local de Madrid.
2. El administrador puede incluir archivo/papelera. Sin él, la fuente es parcial y no acredita ausencia de casos archivados.
3. Leer los avisos de validación y la revisión local del inventario de ese mismo periodo y opción de archivo. No se reutiliza una revisión de otro ámbito ni una retirada. La coincidencia de fuente no prueba exhaustividad institucional ni vigencia actual del archivo de evidencia fijado.
4. Revisar todas las filas, agrupadas por objetivo original: anteriores, del periodo, sin original y posteriores. La tabla es desplazable y no recorta filas. El rango de fechas agrupa, no oculta los pendientes anteriores o los casos sin objetivo.
5. Si procede, descargar el PDF de la consulta mostrada. Cambiar selectores sin consultar no cambia la consulta exportada; su periodo aparece expresamente en pantalla y PDF.

Las cuatro tarjetas cuentan filas locales con original en periodo, anteriores con atención pendiente, sin original y con recurrencias pendientes de valorar. No son componentes numéricos homologados del indicador y no deben trasladarse como denominador oficial.

## Fechas que no deben confundirse

- **Objetivo original:** cierre con eficacia contrastado en el plan, sin sustituirlo por prórrogas.
- **Operativo:** objetivo vigente tras prórrogas, mostrado separadamente.
- **DueDate heredado:** referencia de la ficha antigua; no aporta por sí sola el original.
- **Implantación declarada:** fecha estructurada del control. `CompletedAt` de la ficha conciliada refleja implantación; no es fecha de cierre.
- **Verificación declarada:** fecha de la última verificación activa del control. Su resultado puede ser eficaz, no eficaz o no concluyente.
- **Registro UTC:** cuándo se incorporó la entrada al historial, distinto de la fecha declarada del hecho. La advertencia de registro posterior al original compara la fecha local de Madrid.
- **Alta del plan UTC:** cuándo se registró el plan/original; se advierte si se incorporó después de su objetivo, por lo que no basta para probar una población histórica contemporánea.

Una comparación «Sí, fecha declarada» significa exclusivamente que esa fecha no supera el día original, incluido ese día. No declara que existiera cierre eficaz en plazo. Una fecha o un original ausentes producen «No evaluable», nunca un cero/éxito implícitos. El cierre de una NC no se imputa a cada CAPA.

Ejemplo: original 21/08, implantación declarada 20/07 y verificación favorable declarada 21/08, introducidas el 30/10. Las fechas declaradas están dentro del original, pero la pantalla avisa de registro posterior: deben contrastarse las evidencias contemporáneas antes de cualquier conclusión histórica.

Ejemplo: original 31/07, prórroga hasta 01/12 y verificación el 21/08. La comparación de verificación con el original sigue siendo posterior, aunque se encuentre dentro del operativo. No se modifica retroactivamente el objetivo original.

## Resultado, conciliación y recurrencias

El resultado de la última verificación activa se conserva separado de la comparación de fechas. Una verificación no eficaz o no concluyente no se convierte en favorable por ser temprana.

«Documentación favorable ACTUAL» sigue los controles locales de seguimiento: plan/ámbito, conciliación principal actual, resultado eficaz, ficha VERIFIED y sin recurrencias pendientes de valorar, además de no estar archivada. No equivale a cierre histórico en plazo ni a un resultado oficial. La situación más reciente puede diferir de una favorable anterior; no se elige retrospectivamente la verificación más conveniente.

Se muestran avisos de alcance cambiado, falta de implantación/verificación estructuradas, ficha sin conciliación, estado no homologado, recurrencias pendientes y registros posteriores al objetivo. Las canceladas y archivadas siguen visibles en su ámbito, sin excluirlas automáticamente de una futura población institucional. Una recurrencia nueva exige la revisión correspondiente; esta consulta no cambia automáticamente eficacia ni reabre expedientes.

## Inventario y controles de acceso

Se consulta la revisión de inventario existente en la misma transacción que los controles CAPA. Una declaración local conciliada con archivo incluido y fuente coincidente se identifica como tal, sin sustituir la validación institucional. Brechas, retirada, cambio de fuente o ausencia de revisión se muestran expresamente. Incluso con declaración coincidente, permanecen los límites de definición de cierre y población.

Lectura: cuenta activa/no bloqueada y permisos actuales de lectura en Calidad y Documentos. Archivo: administrador. PDF: impresión en ambos módulos, con nueva comprobación después del render. La ruta está protegida antes de cargar el componente.

El PDF conserva centro, autor de emisión, captura y día local, periodo, ámbito de archivo, componentes por fila, revisión del inventario, avisos y límites. Antes de entregarlo se revalida la auditoría HMAC de los historiales, los permisos y la huella completa de la consulta; se registra el SHA-256 de los bytes exactos. Un cambio de fuente/revisión, bloqueo, revocación o fallo de auditoría impide la entrega. La copia no constituye firma digital ni certificación ISO; siguen siendo necesarios custodia, ACL, claves y copias protegidas.

## Qué queda pendiente

El laboratorio debe completar/cotejar originales y registros reales, validar población completa y búsqueda de recurrencias, definir de forma aprobada qué hecho/documento acredita cierre CAPA y cómo se prueba su fecha histórica, aprobar cuadro/configuración y custodia. Solo después corresponde diseñar y validar el cálculo institucional. Esta consulta no sustituye ese trabajo ni crea decisiones reales de QA.
