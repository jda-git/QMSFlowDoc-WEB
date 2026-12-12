# Registro organizativo y de funciones críticas

Ubicación: **Personal y Formación > Organización y funciones críticas**. También disponible en `/staff/organization`.

Código de modelo: `REG-CIT-GEN-001-01`. La aprobación del modelo y su adecuación definitiva al PNT corresponden al laboratorio.

## Alta y aprobación

1. Registrar en Personal a los profesionales que actuarán como titular y suplente. Deben estar activos.
2. Subir al Gestor Documental los PDF del acto de designación y las aceptaciones firmadas. Registrar y aprobar sus versiones mediante el circuito documental. Utilizar un código único para cada evidencia independiente; no sobrescribir una evidencia de otra persona como si fuera su nueva versión.
3. Pulsar **Nueva designación**. Indicar función, alcance de autoridad, responsabilidades, límites, profesionales, vigencia, próxima revisión y referencia del acto institucional.
4. Para una suplencia temporal, indicar además motivo y fecha final. La ficha permite documentar la cobertura excepcional cuando el titular y el suplente ordinarios no están disponibles.
5. Seleccionar las versiones PDF de las evidencias y las fechas reales de aceptación. Puede utilizarse el mismo PDF si contiene el nombramiento y ambas aceptaciones.
6. Guardar el borrador. Su existencia no equivale a una designación en vigor.
7. Abrir la ficha guardada, contrastar los anexos, escribir la justificación y aprobar con la contraseña del usuario autorizado. La confirmación de QMS registra al aprobador; no sustituye las firmas de aceptación de las personas designadas.

La aprobación fija nombres, alcance, referencia, fechas y versiones/huellas de las evidencias. Una nueva versión del documento anexo no modifica retroactivamente esa referencia histórica.

## Consultar e imprimir

- **Ver ficha** muestra los datos almacenados, la aprobación, las evidencias y la auditoría.
- **Exportar / imprimir PDF** descarga la ficha completa. Abrir el PDF para imprimirlo.
- **PDF del listado filtrado** descarga un índice de las designaciones que cumplen la búsqueda y el filtro de historial, sin sustituir las fichas individuales.
- Las fechas de vigencia y aceptación son fechas de calendario; las fechas de creación/aprobación/auditoría se almacenan en UTC y el PDF lo indica.
- Los avisos de revisión vencida no revocan automáticamente una designación ni conceden autoridad nueva.

## Revisión de coherencia sin cambios

Ampliación de 28/10/2026. El PNT GEN-001 adjunto distingue revisión bienal del procedimiento y comprobación de coherencia de documentos/registros al menos semestral y ante cambios. El archivo adjunto figura como borrador pendiente de aprobación: el laboratorio debe validar procedimiento, modelo y circuito antes del uso formal.

Abra una ficha aprobada y en vigor y despliegue **Registrar revisión semestral sin cambios**. Esta actuación es una constancia del expediente REG-CIT-GEN-001-01, no otra matriz nominal ni una autorización técnica.

1. Indique fecha real de comprobación y próxima fecha futura, como máximo seis meses desde la actividad y sin exceder el final nominal de la designación. Puede fijar un plazo más corto según la política del centro. Una comprobación antigua no puede aportar otros seis meses desde la fecha de carga: el cómputo parte de su actividad real.
2. Identifique participantes y autoridad competente; coherencia de estructura, funciones, autoridad y RACI; dotación, disponibilidad real, ausencias y suplencias; referencias de competencia y matriz REG-CIT-PER-001-09; riesgos/cambios/comunicación y conclusión.
3. Confirme expresamente que no cambian responsables, autoridad, funciones, vigencia ni aceptaciones. Si cambian, use **Crear nueva revisión** y su circuito de nombramiento/aceptación; no fuerce una declaración sin cambios.
4. Referencie la evidencia de comprobación: código, edición, ubicación institucional recuperable, autoridad/fecha y SHA-256 declarado. Puede ser un PDF/acta institucional que cubra la revisión. No incluya pacientes, contenidos clínicos o detalles de conflictos sensibles en los textos.
5. Introduzca su contraseña actual en **Acciones controladas** y confirme la revisión. Se requiere aprobación de Organización, lectura vigente de Documentos y perfil/cuenta activos de quien confirma. La lectura de la ficha o el paso del calendario no generan constancias.

Antes de registrar se comprueban estado y fechas de la designación, identidades de titular/suplente, perfiles/cuentas activos y correspondencia de las versiones del Gestor con las fijadas al aprobar. Los archivos PDF del nombramiento y aceptaciones se leen y comprueban contra su SHA-256. No se admiten fuentes sustituidas, retiradas, urgentes sin regularizar, pendientes de revisión o con aprobación/efecto incompletos. Esto es una salvaguarda conservadora del circuito: exige valorar el cambio, pero no declara por sí mismo que el acto institucional haya perdido validez.

No se rellenan retrospectivamente aprobadores, fechas de efecto o firmas ausentes. Si un registro histórico no cumple esas comprobaciones, debe regularizarse con una evaluación y, cuando corresponda, una nueva revisión de designación/documento. No se alteran sus evidencias originales para hacerlo pasar como conforme.

La comprobación de perfiles no prueba disponibilidad real ni competencia. El revisor debe contrastarlas en sus fuentes. Revisar coherencia no sustituye una evaluación independiente de competencia ni habilita al revisor para autoevaluar una autorización técnica. La referencia de evidencia externa se conserva como declaración de custodia; QMS no comprueba sus bytes ni valida firmas externas.

### Qué se conserva y qué fecha cambia

Cada constancia fija la designación exacta, fuentes/identidades comprobadas, formulario, autor, fecha real de registro y huellas. La fecha de actividad puede ser anterior al registro si es real y posterior a aprobación/efecto. No puede ser anterior a una revisión ya registrada más reciente.

Las constancias se enlazan por su revisión anterior. Ese enlace determina su orden, no solo el reloj del servidor; una bifurcación, ciclo, referencia ausente o discrepancia de huella bloquean la ampliación de seguimiento. Los timestamps originales se conservan.

No cambian el número/versión de designación, autoridad, titular/suplente, aceptaciones, aprobación, vigencia nominal ni fecha de revisión fijada originalmente. Solo se actualiza el token técnico de concurrencia y se añade la constancia y su auditoría.

La pantalla distingue **Revisión fijada originalmente** de **Próxima comprobación de coherencia**. Sin constancias, esta última toma la fecha más temprana entre la revisión original, seis meses desde la aprobación registrada y el final nominal. Con una constancia íntegra y correspondiente a la misma designación, muestra su próximo seguimiento, nunca más allá del final nominal. No es una prórroga del nombramiento ni de la matriz de autorizaciones.

Ejemplo: una suplencia termina el 30 de noviembre. Comprobar su coherencia en octubre no permite ampliar su vigencia a abril; la próxima fecha no puede superar el 30 de noviembre. Si termina hoy no hay plazo futuro para esta vía: valore su fin y, si procede, otro nombramiento, sin anticipar una renovación ficticia.

Si se detectan discrepancias de huella o cambios no documentados en la designación, no se usa otra constancia para ocultarlos ni para ampliar seguimiento. Debe investigarse la integridad. El historial no se borra. Un error de contenido debe documentarse mediante el circuito institucional y una comprobación adicional real o una nueva revisión, según corresponda, conservando la anterior.

### Consulta, avisos y PDF

Las constancias aparecen debajo de la ficha, con participantes, conclusiones, fuentes, evidencia, fecha de actividad/registro y botón **PDF de esta constancia**. La ficha completa incluye sus revisiones históricas y el listado filtrado incorpora fecha original, próximo seguimiento y avisos. El modelo de ficha/listado pasa a 1.1 sin cambiar el modelo original guardado en cada designación; la constancia tiene su propio modelo 1.0.

Los recuentos superiores son de registros cargados y se indican sin aplicar filtros: revisiones, designaciones aprobadas en intervalo nominal, seguimiento vencido y avisos. Pueden solaparse y no son porcentajes de cobertura. El filtro **Solo designaciones aprobadas con avisos o seguimiento/vigencia vencidos** ayuda a revisar pendientes; **Actualizar seguimiento** recarga estado y permisos.

La consulta/listado comprueba metadatos y fuentes registradas, no los bytes de todos los archivos ni ausencias reales. La comprobación de bytes se hace al confirmar. El Calendario, con lectura de Organización, presenta seguimiento y fin nominal; no envía avisos externos, no revoca nombramientos ni genera NC automáticamente.

No se inventa un indicador independiente: I-09 y sus definiciones siguen en IND-CIT-EVAL-001. Para declarar cobertura global hace falta conciliar todas las funciones requeridas, ausencias, competencias y autorizaciones de la fuente maestra; contar solo las designaciones cargadas no proporciona ese denominador. Esta ampliación no completa dicha conciliación.

### Mantenimiento de la ampliación

Migración aditiva `20261028081320_AddOrganizationPeriodicReviews`, una tabla nueva y sin relleno retrospectivo de constancias. La reversión se bloquea si existe cualquier revisión. No usar una versión antigua de la aplicación con esta base sin un plan probado de restauración.

Antes de aplicar se conserva una copia SQLite consistente y se compara el contenido de las 107 tablas previas. Los simulacros usan registros ficticios aislados, no designaciones ni autorizaciones reales. El laboratorio debe validar contenido, revisores, modelos PDF y custodia; las pruebas técnicas no certifican cumplimiento ISO.

Validación final de la ampliación: 482 pruebas correctas, incluidas 40 nuevas; tres PDF definitivos, siete páginas, revisados visualmente y sin texto fuera de márgenes. Migración aplicada a la base local y web HTTPS reiniciada. Las 107 tablas anteriores mantienen sus registros, los 97 eventos de auditoría verifican correctamente y no hay constancias de prueba en la base real. No se crean permisos nuevos ni se alteran los existentes. Las rutas comprobadas siguen protegidas sin sesión. Continúa el aviso conocido del certificado de desarrollo no confiable, sin modificar su confianza ni desactivar HTTPS.

## Cambios y registros erróneos

- Un borrador se puede editar con motivo obligatorio.
- Un registro aprobado no se sobrescribe. **Crear nueva revisión** conserva la ficha anterior y crea un borrador con el mismo número y versión siguiente.
- La nueva revisión requiere comprobar de nuevo las evidencias aplicables y las aceptaciones. La anterior sigue aprobada hasta aprobar la nueva; después queda como sustituida.
- Si la revisión tiene efecto futuro, no sustituye a la anterior antes de esa fecha: debe mantenerse en borrador hasta poder aprobarla con efecto real.
- **Revocar** documenta el fin de una designación y conserva la aprobación y sus evidencias.
- **Anular conservando historial**, reservado a Administración, permite tratar un alta errónea sin borrar el registro. Requiere motivo y contraseña.
- Los conflictos de edición se rechazan: abrir de nuevo la ficha antes de continuar.

## Permisos

En **Configuración > Permisos**, sección **Organización y funciones críticas (GEN-001-01)**:

| Perfil inicial | Consulta/PDF | Borradores | Aprobación/revocación | Anulación |
| --- | --- | --- | --- | --- |
| Administración | Sí | Sí | Sí | Sí |
| Responsable de Calidad / Dirección, si existe ese rol | Sí | Sí | Sí | No |
| Facultativo | Sí | Sí | No | No |
| Técnico / Auditor | Sí | No | No | No |

Los permisos se consultan en servidor en cada operación. Las asignaciones de permisos ya configuradas no se sobrescriben al arrancar. La anulación exige además pertenencia actual al rol Administrador.

## Límites de esta entrega

- No concede autorizaciones técnicas, clínicas ni de validación por actividad: estas siguen en el expediente y catálogo de autorizaciones.
- No verifica automáticamente la validez jurídica de las firmas PDF ni sustituye la designación por la autoridad institucional.
- El laboratorio debe registrar sus funciones reales, revisar la cobertura y validar los formularios antes del uso formal.
- La constancia formal de coherencia sin cambios ya está disponible. Sigue pendiente la conciliación global de funciones requeridas y su encaje validado con I-09; no se generan revisiones ni cobertura ficticias automáticamente.
