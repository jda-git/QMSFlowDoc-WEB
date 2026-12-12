# Mapa y matriz de procesos

Acceso: **Mejora Continua → Mapa de procesos**, o `/improvement/processes`.

Este apartado permite mantener la matriz ANX-CIT-GEN-002-02 y dejar constancia de su revisión en REG-CIT-GEN-006-02. No es un registro de ejecución clínica: no se deben introducir pacientes, resultados, peticiones ni archivos FCS. Identifique los códigos y repositorios originales, por ejemplo LIS/HCE o almacenamiento FCS autorizado.

## Preparación y permisos

1. Dé de alta al personal responsable, con cuenta activa.
2. Incorpore y apruebe los PNT y documentos asociados en el Gestor Documental. Los desplegables muestran sus versiones actuales aprobadas.
3. Registre, cuando proceda, los indicadores en Mejora Continua. Para indicadores mantenidos fuera de QMS, indique código, definición y sistema de origen en la matriz.
4. Revise **Configuración → Permisos → Mapa y matriz de procesos (GEN-002)**. Los valores iniciales permiten consultar/imprimir a los roles conocidos; crear/editar a Administración, Calidad, Facultativo y Dirección; aprobar a Administración, Calidad y Dirección. La anulación exige Administración real y permiso de borrado. Los permisos ya configurados no se sustituyen automáticamente.

## Crear y aprobar una matriz

Pulse **Nuevo mapa**, escriba título, alcance, fecha de entrada en vigor y próxima revisión (posterior y como máximo un año después). Puede vincular un mapa gráfico aprobado del Gestor Documental, pero no es obligatorio si la matriz ya describe el circuito.

Añada una fila por proceso. Seleccione la fila para cumplimentar:

- Código, nombre, categoría y responsable activo.
- Entradas, salidas e interfaces con los otros procesos o sistemas.
- Riesgos y controles esenciales.
- Códigos de registros/evidencias y repositorio donde se conservan.
- PNT rector y documentos asociados aprobados.
- Indicadores de QMS o referencias externas; si no aplica ningún indicador, justificación expresa.

Ejemplo: `PRE-01 Recepción y triaje`, categoría preanalítica, responsable de recepción, entrada «petición y muestra», salida «muestra aceptada y priorizada», interfaz «LIS y adquisición», control «concordancia de identificación», evidencia «registro de recepción en LIS», PNT rector de recepción e indicador «rechazo de muestras; cálculo en LIS».

Guarde el borrador indicando el motivo. Puede completarlo en varias sesiones. La aprobación comprueba todos los campos obligatorios, el responsable activo y las referencias documentales. Introduzca justificación y su contraseña; QMS registra quién y cuándo aprobó.

Al aprobar se fijan las referencias documentales (código, versión, identificador y huella) y las definiciones de indicadores. Los valores periódicos de los indicadores pueden evolucionar en su módulo sin modificar la matriz. El registro aprobado no se edita directamente.

## Cambios y retirada

Use **Nueva versión** para modificar una matriz aprobada. La versión anterior conserva su contenido y continúa aprobada mientras se prepara el borrador. Solo al aprobar la nueva se marca la anterior como sustituida. No se permite sustituir una matriz vigente por otra de efecto futuro, para evitar una transición sin mapa vigente.

La obsolescencia exige permiso de aprobación, contraseña y motivo. La anulación exige además ser administrador con permiso de borrado; conserva los datos, no elimina físicamente el expediente. Active **Incluir mapas sustituidos, obsoletos o anulados** para consultar el historial.

## Revisión periódica

En una matriz aprobada, registre fecha, participantes, conclusiones y próxima revisión (como máximo un año). La fecha no puede ser futura ni anterior a la aprobación del mapa.

- **Sin cambios**: compruebe alcance, interfaces, riesgos, documentos e indicadores. QMS rechaza esta decisión si las versiones documentales ya no son actuales o han cambiado las definiciones de los indicadores. No cree una nueva versión solo para dejar constancia de una revisión sin cambios.
- **Cambios necesarios**: detalle el plan, responsable activo y plazo. Si cambia el contenido de la matriz, cree además una nueva versión; la revisión por sí sola no cambia la definición aprobada.

Puede vincular un acta aprobada del Gestor Documental. La confirmación requiere contraseña y conserva la identificación y huella de la versión revisada. La fecha efectiva de próxima revisión se toma de la última revisión no anulada.

Las acciones se cierran indicando la comprobación de eficacia y confirmando con contraseña. Crear una nueva versión no cierra automáticamente las acciones anteriores. El aviso de pendientes incluye las versiones históricas. Una revisión errónea solo puede anularla Administración con motivo y contraseña: se conserva su contenido original y deja de ampliar la fecha de revisión.

## PDF e impresión

Con permiso de impresión puede descargar:

1. **PDF de la matriz completa**: control, alcance, filas, responsables, documentos/indicadores fijados e historial.
2. **PDF de cada revisión**: participantes, conclusiones, versión revisada, acciones, seguimiento y eventual anulación.
3. **PDF listado**: índice correspondiente a la búsqueda y al filtro de historial.

Los PDF incluyen laboratorio, código, identificador, estado, versión del modelo, revisión, emisión, páginas y huella de contenido. La exportación registra en auditoría la huella del archivo. La huella no equivale a firma digital ni certifica conformidad ISO. Para imprimir, abra el PDF descargado y use la impresión de su lector.

## Límites y validación del laboratorio

QMS no calcula los indicadores externos ni comprueba por sí solo que un texto libre contenga todas las evidencias exigibles. El laboratorio debe validar la matriz, los modelos, las autorizaciones, los plazos, la conservación y la correspondencia con sus PNT aprobados. Este circuito de revisión del mapa no sustituye el registro general de revisión documental, todavía pendiente de ampliación en el Gestor Documental.
