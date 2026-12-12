# Exportación de Inventario y Reactivos

Actualización: 28/10/2026. Modelos internos de consulta 1.0; no son nuevas aprobaciones ni modelos REG institucionales aprobados automáticamente.

## Descargas PDF disponibles

Todas están en **Inventario y Reactivos**, sin otra entrada de menú. Se descarga un archivo PDF real, no una ventana HTML. Abra el archivo en un visor para imprimirlo.

| Acción | Ubicación y contenido |
| --- | --- |
| Catálogo completo | Menú Imprimir / Exportar, Listado Completo, Descargar PDF. Todos los reactivos fuera de papelera en cualquier estado y sus lotes con saldo positivo no consumidos. No utiliza la búsqueda de pantalla. |
| Catálogo filtrado | Botón PDF listado filtrado. Aplica búsqueda por nombre, código o fabricante y el filtro de stock de la pantalla. Orden propio por código/nombre e ID. |
| Entradas | Menú Imprimir / Exportar, Listado de Entradas. Movimientos IN del intervalo elegido, completo sin límite de 500 filas. |
| Salidas | El mismo menú, Listado de Salidas. Movimientos OUT y WASTE del intervalo; no incluye por defecto ajustes, transferencias ni devoluciones. |
| Propuesta de reposición | Listado de Pedidos. Se mantiene la fórmula del módulo: reactivo ACTIVO, saldo menor o igual al umbral de reorden y objetivo menos saldo positivo. Cantidad sugerida = objetivo menos saldo. No crea ni aprueba una compra. |
| Reactivos por fecha | Pestaña de reactivos en activo, botón Imprimir PDF. Aplica fecha y búsqueda por nombre, lote, fabricante o código. Es una referencia de consumo, no un inventario histórico certificado. |
| Ficha individual | Seleccione un reactivo y pulse PDF ficha, todos los lotes y movimientos. Definición actual, todos los lotes en cualquier estado/cantidad y toda su historia de movimientos vinculados. No depende de Ver lotes vacíos/consumidos. |
| Historial completo | Abra Historial de Movimientos y pulse PDF historial completo. No limita la exportación a las 500 filas que puede mostrar la consulta anterior de pantalla. Incluye los distintos tipos de movimiento y las fuentes en papelera, identificadas como tales. |

Son siete modelos: el catálogo completo y el filtrado utilizan el mismo modelo con selecciones distintas. Un resultado vacío se indica expresamente. El PDF contiene el alcance/filtros, identificadores de origen, fecha de emisión UTC, emisor, versión del modelo, páginas y huellas. No usa códigos REG inventados.

## Qué significan las cantidades y las fechas

El saldo de la pantalla suma cantidades positivas de lotes no CONSUMED. Puede incluir unidades bloqueadas, en cuarentena o caducadas: **no representa stock clínicamente utilizable**. Los PDF conservan esa definición para concordar con el módulo y muestran estado, caducidades y advertencias, sin liberar ni cambiar los lotes. No agregan unidades heterogéneas de distintos reactivos ni infieren una unidad que el modelo no almacena.

Las cantidades de movimientos se imprimen con su signo almacenado. No se añade o elimina un signo basándose en IN/OUT/WASTE, porque eso ocultaría incoherencias de origen. Un ADJUST de cantidad cero puede describir un cambio administrativo, no un movimiento físico. El PDF no reconcilia el saldo ni convierte el historial en un libro mayor certificado.

Los días de entradas y salidas son locales del servidor, ambos incluidos. Se convierte cada medianoche local a UTC y se usa un intervalo hasta el inicio del día posterior al final, excluyéndolo. Así no se pierden las fracciones del último segundo y se respeta el cambio de horario según la zona configurada en el servidor. Los movimientos y la emisión se etiquetan UTC; las fechas de recepción/caducidad se presentan como fechas registradas. Configure correctamente reloj y zona del servidor.

Desde el 29/10/2026, las advertencias de caducidad de fabricante y tras apertura comparan esas fechas guardadas con el **día local del servidor de la captura**, no con el día UTC. El propio día de caducidad se incluye; fechas ausentes/sin informar no se convierten en vencimiento. Esta advertencia de consulta no libera un lote ni cambia su fecha, estado o aptitud clínica. La corrección evita retrasos/anticipos alrededor de medianoche en zonas al este u oeste de UTC.

Las fechas ausentes no se sustituyen por hoy. Una vida útil tras apertura no configurada no se presenta como «sin restricción». Si faltan identidad o fecha de liberación se advierte; el estado RELEASED por sí solo no reconstruye esa evidencia. Los nombres de autor/proveedor/ubicación son los actuales consultados, no una instantánea histórica firmada. La consulta no comprueba anexos ni cualificación del proveedor por alcance.

Los movimientos nuevos de la web guardan el identificador de la cuenta que realiza la operación. En los PDF de movimientos, si el dato no consta en un registro antiguo, **Autor según auditoría** indica una coincidencia única por lote, operación, detalle y fecha/hora con un evento de auditoría autenticado. El PDF cita el identificador del evento y no actualiza el movimiento. Si falta evidencia verificable o hay más de una correspondencia posible, se mantiene **No consta identidad**.

## Precaución con Reactivos por fecha

El PDF muestra por reactivo todos los lotes con OUT dentro del día seleccionado. Si no hay OUT ese día, conserva como referencia el último OUT anterior, **sin afirmar que se utilizó ese día**. Si no existe OUT previo lo indica, sin inventar lote ni saldo histórico cero. Los consumos sin lote o con relación incoherente se advierten; no se sustituyen silenciosamente por otro lote.

Las cantidades disponibles, estados, ubicaciones y caducidades del lote que acompañan esa referencia son los **actuales**. No se suman indiscriminadamente movimientos de signos ambiguos para presentar una existencia histórica. La pantalla/CSV anteriores mantienen su interpretación previa; no deben usarse para certificar retrospectivamente qué lote estaba liberado o qué stock existía. Una reconstrucción histórica validada y la trazabilidad lote-estudio/paciente requieren una fase específica y fuentes completas, no estos listados. No introduzca datos de pacientes en motivos/notas.

Ejemplo: un CD19 tiene un OUT el 6 de julio y ninguno el 7. Al seleccionar el 7, la copia identifica el OUT del 6 como referencia previa, no como consumo del 7. Si el lote tiene hoy cinco unidades, se indica saldo ACTUAL cinco, no existencia del 7 de julio. Si se necesita el detalle de recepción, estados y consumos registrados, descargue la ficha completa y contraste los originales.

## Permisos, auditoría y custodia

Los PDF requieren lectura e impresión actuales de Inventario, cuenta activa y no bloqueada, con nueva comprobación tras renderizar antes de entregar. No basta con un botón visible ni con un rol antiguo de la sesión. Se consulta una instantánea consistente, se liberan las lecturas antes de renderizar y se registra `EXPORT_INVENTORY_PDF` con tipo legible, origen/filtros, huella de la instantánea y SHA-256 del archivo final. Un fallo de auditoría impide la entrega; no demuestra que el navegador haya completado el guardado o la impresión.

El permiso sigue siendo global del módulo, no se añade aislamiento por reactivo o expediente. Las fuentes en papelera solo aparecen donde corresponden al histórico/ficha; no se rehabilitan ni se borran al imprimir. Las exportaciones no cambian estados, cantidades, liberaciones, decisiones de proveedor ni fechas. Custodie los PDF descargados según la política del centro.

## CSV existente: diferencias y límites

Se conserva el formato funcional anterior de los CSV, con controles adicionales de cuenta/permisos vigentes antes de entregar y evento `EXPORT_INVENTORY_CSV`. La huella corresponde al archivo UTF-8 con BOM que genera el navegador. Se corrige el escape de códigos/textos y se antepone apóstrofo a textos que puedan interpretarse como fórmulas al abrirse en una hoja de cálculo; esto no modifica el dato almacenado.

Los CSV **no se han equiparado a los nuevos PDF**: pueden utilizar el contenido ya cargado en la interfaz, no una nueva instantánea consistente, y los movimientos conservan la consulta anterior de hasta 500 filas y el tratamiento anterior del intervalo. El CSV de reactivos por fecha mantiene sus cálculos previos, que no certifican stock histórico. Para una exportación PDF completa de movimientos utilice los nuevos botones; la modernización funcional de CSV y de esa pantalla queda pendiente. No se promete igualdad de filas PDF/CSV en esta fase.

## Validación e implantación

No se requiere migración, nuevos permisos ni cambio de claves. Las pruebas y los PDF de simulacro se generan en SQLite aislado, sin reactivos o movimientos ficticios en la base real. El laboratorio debe validar modelos, significados, permisos, periodo/custodia y concordancia con sus PNT antes de declarar un registro oficial. La impresión no certifica conformidad ISO ni sustituye aceptación de lote, control de calidad, inventario físico o verificación independiente de las fuentes.
