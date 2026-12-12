# Monitorización ambiental: PDF y CSV del lote

Actualización: 29/10/2026. Pantalla: `/environmental`.

## Uso y permisos

1. Acceda con una cuenta activa, no bloqueada y con **lectura en Equipamiento**. El módulo ambiental utiliza esta sección de permisos, no un permiso nuevo independiente.
2. Seleccione el lote por su etiqueta de mes/año y periodo real. Cada lote es una importación; no se fusionan automáticamente importaciones distintas del mismo mes. Los duplicados omitidos por el importador no se vuelven a crear.
3. El selector de semana afecta exclusivamente a las gráficas de la web. Los botones **Generar informe PDF** y **Descargar CSV mensual** exportan el lote completo seleccionado, aunque solo contenga parte de un mes o abarque varios meses.
4. Descargar exige **lectura e impresión en Equipamiento**, comprobadas en servidor con roles actuales. Importar requiere además **creación**; no se permite importar por disponer únicamente de impresión.
5. Durante la generación se bloquean los botones para evitar descargas duplicadas. Un fallo devuelve un mensaje genérico y número de incidencia; el detalle queda en el registro del servidor.

La aplicación vuelve a consultar datos guardados y configuración; no usa una lista antigua del navegador ni cambios sin guardar. Comprueba de nuevo cuenta/permisos al terminar. La exportación no modifica las lecturas ni convierte estados antiguos en nuevos estados persistentes.

## PDF

El documento utiliza el motor común A4: identificación de lote/emisión, centro, emisor, captura UTC, modelo 1.0, huellas, paginación y aviso de copia de consulta. Incluye:

- Periodo real y número total de filas/eventos.
- Ocho límites capturados de la configuración actual. Si no consta una opción o no es numérica se aplica el valor predeterminado existente del programa.
- Estadísticas para temperatura de nevera, congelador y ambiente, y humedad ambiental: lecturas numéricas, mínima/máxima/media, duración estimada fuera de rango, episodios, NC y MKT cuando procede.
- Todas las filas con sondas NC, bandera fuera de rango guardada o incidencia según límites actuales. No hay el antiguo límite de 46 filas. Una fila no equivale a un episodio; puede contener humedad fuera de rango con temperatura correcta.
- Todos los eventos CENTRAL, sin límite de 58 ni recorte de textos largos. Incluye excursiones breves, alarmas y notificaciones declaradas de correo/Telegram; no verifica su entrega ni envía nuevas notificaciones.
- Gráfica independiente de nevera si hay datos numéricos; de congelador solo si hay datos numéricos; gráfica ambiental combinada con temperatura izquierda en °C y humedad derecha en %. Cada gráfica dispone de su propia página, fechas y límites de colores.

Las gráficas de un lote comparten un periodo de referencia: desde las 00:00 del primer día hasta el final del último. Una serie que comienza después no se desplaza artificialmente al principio. Se marca cada día y se rotulan fechas semanales (todos los días en periodos de una semana). En lotes anómalamente largos se reduce el número de marcas, sin recortar los puntos. NC/nulos interrumpen las líneas; las líneas entre medidas numéricas no demuestran vigilancia continua en horas sin registro. Una medida aislada se dibuja como punto.

El PDF muestra todas las incidencias, eventos y gráficas del lote, pero **no incluye una tabla de todas las lecturas normales**. Para esa tabla completa utilice el CSV o la lista desplazable de la pantalla.

## CSV

CSV UTF-8 con BOM, separador punto y coma y decimales con punto. Cambia el esquema respecto al CSV antiguo: si utiliza fórmulas/importaciones externas, adapte sus columnas.

Incluye tres bloques: metadatos/criterios/limitaciones; estadísticas; y todas las lecturas/eventos del lote, sin limitarse a la semana. Cada lectura conserva ID, lote, fecha/hora, origen, valores, NC, bandera fuera de rango guardada, evaluación con límites actuales, evento, fecha y autor de importación.

Los textos se entrecomillan y se escapan las comillas, punto y coma y saltos de línea. Se antepone apóstrofo a textos que pudieran ejecutarse como fórmula al abrirlos en una hoja de cálculo. Las temperaturas negativas numéricas siguen siendo números. Este escape añade un carácter de seguridad al texto exportado; no altera el original guardado.

No se exporta la línea TXT bruta ni credenciales/rutas técnicas del sistema. Los eventos y autores son campos libres/nominales: no se anonimizan automáticamente.

## Límites, NC y cálculos

- La bandera guardada se estableció al importar. La configuración actual puede ser diferente y el modelo no guarda la versión histórica de los ocho límites. El PDF y CSV separan ambas cosas; no deben presentarse como reconstrucción de las condiciones históricas.
- NC significa sonda desconectada, **no temperatura fuera de rango ni cero grados**. Se imprime como tal, aunque un registro antiguo tuviera una bandera contradictoria, que se conserva explícitamente como dato guardado.
- Se mantiene el algoritmo existente de estadísticas, sin validación científica nueva: tiempo estimado entre lecturas; último intervalo típico o una hora por defecto; unión con excursiones breves declaradas para no duplicar intervalos coincidentes. Una lectura horaria no permite conocer por sí sola la duración exacta de una excursión ni verificar la regla de alarma a los 20 minutos de la centralita.
- La MKT conserva la ponderación temporal y energía de activación existentes (83,144 kJ/mol). No es una decisión de estabilidad o liberación de producto, ni acredita aplicabilidad al producto/congelador. Al excluir NC, intervalos entre medidas numéricas pueden abarcar lagunas; el laboratorio debe validar interpretación, representatividad y criterios antes de utilizarla para decisiones de almacenamiento.
- Las marcas de tiempo del registrador se conservan sin convertirlas ni inferir su zona. La captura y emisión se identifican en UTC.

## Trazabilidad y custodia

Antes de devolver el archivo, la aplicación debe guardar una auditoría HMAC `EXPORT_ENVIRONMENTAL_PDF` o `EXPORT_ENVIRONMENTAL_CSV`, con lote, número de filas, captura, emisión y huellas SHA-256 de instantánea y bytes exactos del archivo. Si falla la auditoría o se revoca el permiso/bloquea la cuenta durante la generación, no se entrega el archivo.

Las huellas no convierten el PDF en firmado ni cifrado. El evento registra generación autorizada previa a la entrega, **no confirma que el navegador haya terminado de descargarlo**. Los archivos se generan en memoria, sin custodia final ni aprobación automática. Conserve los originales TXT y gestione las copias, datos nominales y destinatarios según el PNT del laboratorio.

Quedan fuera del modelo ambiental actual la identificación estructurada/calibración de cada sonda, una revisión/aprobación inmutable del lote, la versión histórica de límites y la valoración documentada del impacto sobre productos. La exportación no sustituye estos controles.
