# PDF de Equipamiento: listado, expediente y actuaciones individuales

Actualización: 28/10/2026. Modelos internos de consulta 1.0; no implican aprobación institucional ni conformidad ISO automática.

## Dónde se descargan

- **PDF listado filtrado**: en la cabecera del Inventario de Equipamiento. Incluye equipos fuera de papelera según búsqueda por nombre, código interno o serie; criticidad, categoría, estado, aptitud y opción de alertas activas. Ordena por código/nombre e ID, no por un orden visual eventual. La selección queda indicada en el PDF.
- **PDF expediente completo**: seleccione un equipo y use el botón de su Hoja de Vida. Sustituye la impresión de la página del navegador. Incluye todos los registros almacenados del equipo, no solo la pestaña abierta ni los cinco mantenimientos/calibraciones mostrados en la vista. El filtro del listado no recorta el expediente individual.
- **PDF actuación individual**: en la misma Hoja de Vida. Abre un selector de tipo y registro concreto, para descargar únicamente esa actuación con la identificación actual del equipo de origen.

Los botones solo se muestran con permiso de impresión; el servidor vuelve a comprobar cuenta y permisos actuales. Se descarga un PDF real, que puede imprimirse desde su visor. No hace falta permitir ventanas emergentes ni usar «Guardar como PDF» del navegador.

## Descargar una actuación concreta

1. Seleccione el equipo en el listado y pulse **PDF actuación individual**.
2. Elija el tipo: recepción/instalación/aceptación, plan de mantenimiento, mantenimiento, plan de calibración, calibración/verificación, QC funcional, reparación, incidencia, impacto, retirada/cuarentena/baja, cambio de estado, historia operativa o alerta almacenada.
3. El selector consulta todos los registros de ese tipo del equipo. Muestra el recuento, una fecha registrada cuando consta, una identificación breve y el ID completo para distinguir actuaciones similares. Los anulados e inactivos se incluyen y señalan expresamente. Se ordenan por fecha real descendente e ID, no por texto de fecha; las fechas ausentes aparecen al final. La etiqueta puede abreviar el texto largo del selector, no el contenido del PDF.
4. Seleccione una actuación y pulse **Descargar PDF individual**. Si no hay registros, la pantalla lo indica y no habilita la descarga. No se elige una actuación automáticamente ni se sustituye una inexistente por otra.

El PDF contiene identificación **actual** del equipo, tipo e ID de la actuación y los campos almacenados de ese registro. No incorpora otras actuaciones, versiones del plan, NC, anexos o estado completo del expediente. Si necesita ese contexto, utilice el expediente completo y los módulos autorizados. Un ID de otro equipo o tipo no sirve para descargarlo: el servidor verifica la relación y consulta de nuevo antes de generar. Si cambia la selección de equipo, cierre el selector y vuelva a abrirlo; la ventana conserva explícitamente el equipo de origen con el que se abrió.

Ejemplo: para aportar una reparación a una revisión, seleccione el citómetro, abra el selector, elija Reparación y compruebe fecha e ID. El PDF recoge la intervención y verificación posterior tal como constan, no certifica que se haya reactivado el equipo. Un QC anulado se puede consultar del mismo modo, conservando su anulación: exportarlo no lo convierte en QC válido.

## Contenido del expediente

Incluye identificación, definición, situación actual, ciclo de vida, metrología general y posibles impactos declarados. Añade las especificaciones de citometría, pipetas, conservación, centrifugación o software que tengan datos registrados. El contenido del campo de licencia de software se omite deliberadamente: podría contener una clave. No se exportan propiedades internas de concurrencia ni se añaden columnas nuevas automáticamente.

Familias de registros incluidas:

1. Recepción, instalación y aceptación.
2. Planes de mantenimiento, incluidos inactivos, y todas las actuaciones.
3. Planes de calibración y todas las calibraciones/verificaciones, con errores, incertidumbre y resultados por punto si constan.
4. QC funcional: parámetros, criterios, valores, resultado y estado registrado; también los anulados con fecha/autor/motivo de anulación.
5. Reparaciones y verificación posterior registrada.
6. Incidencias abiertas/cerradas y valoraciones de impacto.
7. Retiradas, cuarentenas, bajas y descontaminación registrada.
8. Historia de estados e historia operativa.
9. Alertas almacenadas activas e inactivas.

Las familias sin registros se identifican con recuento cero en el resumen, sin crear una página vacía por cada una ni inferir «No aplica». Los bloques con datos muestran sus IDs y referencias. Se conservan fuentes históricas, resultados no conformes y valores contradictorios si así constan; imprimir no los corrige. La ficha puede conservar fuentes de un equipo en papelera cuando se consulta ese origen histórico, sin restaurarlo al catálogo.

El expediente no incluye los indicadores globales de Equipamiento, que no están vinculados a un equipo concreto. Tampoco extrae la auditoría global: la historia operativa de un equipo no es por sí misma una cadena criptográfica o una firma electrónica. Consultar/exportar aquella exige su circuito y permisos específicos.

## Interpretación y cautelas

Los campos son **valores registrados**, no una nueva comprobación. Algunos indicadores booleanos se inicializan por defecto en el modelo: un «Sí» de embalaje, conexiones, aceptación, verificación o QC no demuestra por sí solo que una persona haya realizado y firmado ese control. La copia lo advierte y conserva las fechas y nombres ausentes como «No consta», sin completarlos con hoy o con «Sistema».

Se muestran los nombres/identificadores almacenados en cada actuación, sin sustituir un nombre histórico por el nombre actual de la cuenta ni verificar una firma. El nombre del emisor del PDF es su identidad actual comprobada. Las fechas de origen se presentan como constan, sin inferir su zona horaria; la fecha de emisión se etiqueta UTC. No se convierten valores numéricos a unidades que el registro no identifica.

Los vínculos a planes, incidentes, reparaciones, NC o documentos son referencias por ID, no una verificación automática de coherencia, aprobación, versión histórica o contenido. Las rutas/manuales/certificados son texto declarado: no se abre ni lee el archivo, no se consulta la NC o el Gestor Documental, no se verifica su hash/firma y no se fusionan anexos. Use los módulos autorizados para contrastar esas fuentes. No introduzca credenciales, claves o identificadores de pacientes en notas, rutas o campos libres.

Las alertas son las almacenadas al consultar: no se actualizan ni recalculan durante la exportación. Su ausencia no demuestra cobertura de todos los riesgos o controles. El listado no certifica inventario físico, aptitud clínica, validez de calibración, disponibilidad real o autorización de uso para una prueba concreta. El expediente no acepta ni libera equipos ni actualiza fechas, estados o aptitud.

Ejemplo: un citómetro tiene un QC anulado y una reparación con verificación posterior pendiente. El PDF conserva el QC anulado con su motivo y el indicador de verificación pendiente de la reparación. No convierte un estado general «En servicio» en evidencia de liberación. El responsable debe contrastar el circuito y las fuentes vigentes antes del uso.

## Seguridad y trazabilidad de la copia

Se requieren lectura e impresión actuales de **Equipment**, cuenta activa y no bloqueada. Se resuelven roles actuales, se consulta una instantánea consistente y se liberan las lecturas antes de renderizar. Se comprueban de nuevo los permisos/cuenta tras generar el PDF, antes de registrar y entregar. Un permiso revocado o un fallo de auditoría bloquean la entrega.

El evento `EXPORT_EQUIPMENT_PDF` conserva tipo, equipo/filtros, emisor y huellas SHA-256 de la instantánea y del archivo final. En actuaciones individuales, la entidad e ID auditados son los del registro concreto y la referencia al equipo queda en el detalle. El selector exige los mismos permisos actuales de lectura e impresión y cuenta disponible; consultarlo no aprueba ni modifica registros. La descarga no demuestra que el navegador haya completado el guardado o la impresión. El modelo contiene identificación, versión 1.0 de la plantilla de consulta, identificador de emisión, fecha UTC, numeración y huella del contenido. No es una firma digital del PDF ni un registro maestro aprobado/inmutable.

El alcance sigue siendo el permiso global de Equipamiento; no se incorpora aislamiento por equipo ni un nuevo permiso. La copia debe custodiarse según la política del laboratorio. Los códigos `QMS-EQ-*` son internos, no nuevos REG obligatorios. El laboratorio debe validar equivalencia de modelos, significado de campos, fuentes, permisos y conservación antes de declarar un registro oficial.

## Alcance técnico de la fase

Sin migración, nuevos permisos, cambios de claves ni registros ficticios en la base real. Las pruebas de autorización, histórico, datos ausentes, filtrado, conservación del origen y paginación se realizan en SQLite aislado. Se corrige además la comparación de estados en el filtro web para admitir los alias de enumeración del mismo valor, sin cambiar estados almacenados.

Esta fase no reforma el flujo de aceptación, calibración, reparación o reactivación; no rellena firmas/fechas históricas ni crea nuevas decisiones. Ya hay descarga independiente de una actuación concreta de los trece tipos anteriores. La exportación por lotes/subconjuntos, la custodia inmutable de una copia aprobada y la validación institucional del circuito siguen siendo ampliaciones separadas.
