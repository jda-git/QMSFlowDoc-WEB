# Registro manual de indicadores con evidencia y firma

Modelo técnico IND-MAN-1.0. Vía manual elegida por el usuario para complementar las fuentes externas, sin modificar el exportador MiniLIS. Admite I-01, I-02, I-03, I-06, I-07 e I-12; los demás mantienen sus circuitos específicos de QMS.

## Finalidad y acceso

Calidad → concordancia de indicadores → Fuentes externas → **Registro manual con evidencia y firma**. También hay enlace desde la recepción MiniLIS. Ruta `/quality/manual-indicators`, sin otro acceso lateral duplicado.

Permite registrar agregados del laboratorio, su método/fuente, evidencia del Gestor Documental, interpretación/acciones y firma real. No copia cifras del paquete MiniLIS ni genera datos reales automáticamente. Los resultados son siempre **provisionales locales**, no aprobación institucional de un indicador, meta, configuración o conformidad ISO. El cuadro IND-CIT-EVAL-001 y sus procedimientos siguen siendo la referencia; el código conserva la versión técnica aplicada para poder explicar un resultado histórico.

No introducir nombres, historias clínicas, identificadores de pacientes, FCS, contraseñas o listados identificables en ámbito, fuente, interpretación, motivo o PDF. Usar evidencia minimizada y autorizada, no el CSV bruto de accesos del MiniLIS bajo una etiqueta de anonimización.

## Antes de introducir datos

1. Preparar la evidencia agregada/minimizada en el Gestor Documental y completar su circuito normal de revisión/aprobación. La versión debe ser actual, aprobada y en vigor; no aprobarla ficticiamente para desbloquear el formulario.
2. Definir el contrato documental del indicador en Fuentes externas: población/unidad, deduplicación, reglas/componentes, periodo/corte/reloj/objetivos, privacidad, custodia y controles. Para calcular datos contrastados debe existir una conciliación documental local vigente, seleccionada explícitamente. Eso no prueba por sí solo la completitud de las cifras.
3. Contrastar los agregados con la fuente y el cuadro/procedimiento aplicable. No derivar denominadores clínicos del número de NC, paneles, eventos de auditoría, IQC o archivos disponibles.

Se pueden firmar **datos pendientes** sin contrato seleccionado, con evidencia documental válida y brechas descritas; no se calcula porcentaje. «No aplicable» debe motivarse y no admite cifras. No hay borrador firmado automáticamente: el formulario sin firmar solo es temporal en el circuito del navegador.

## Crear un expediente

Pulsar **Nuevo expediente manual** y seleccionar código. Cambiar de indicador limpia el formulario para evitar mezclar unidades. Completar:

- Periodo desde-hasta por días civiles, sin futuros. No se exige mes natural.
- Ámbito/estrato sin identificadores: por ejemplo, «Unidad completa» o una población claramente definida. La pertenencia y los extremos deben concordar con el contrato.
- Corte en **UTC**, no hora local sin convertir. Se comprueba que no sea futuro ni anterior al último día nominal del periodo. Un rango de fechas no certifica que el corte abarque toda la actividad: si la extracción es parcial o falta contraste, usar datos pendientes y explicarlo.
- Para I-02: una prestación y una urgencia explícitas por expediente. No mezclar urgentes/programados con objetivos distintos.
- Para I-12: un canal y un tipo (consulta, feedback o reclamación) por expediente. No mezclar universos para obtener una tasa única.
- Estado de datos, recuentos, fuente/método y referencia al cuadro/procedimiento con edición, interpretación, límites, responsables, acciones y seguimiento/efecto.
- Contrato activo del indicador y versión de evidencia minimizada del Gestor Documental.

Las casillas de contraste parten sin marcar: población/ámbito completos, unidad/duplicados/uniones, periodo/corte/reloj/objetivos, componentes/causas/pendientes, cotejo con evidencia y privacidad/custodia. Marcar solo comprobaciones realmente realizadas. Para «Datos contrastados LOCALMENTE» se exigen las seis, todos los recuentos explícitos y contrato vigente. Un campo vacío no equivale a cero; introducir cero solo cuando esté demostrado.

Firmar con motivo y contraseña actual conserva otra entrada inmutable con autor/fecha reales. No se permite retrofechar la firma al periodo ni a la generación de MiniLIS. Las cifras, reglas, resultado, contrato y evidencia quedan fijados. Se verifican los bytes de la evidencia de los datos y, al calcular datos contrastados, también los de la evidencia del contrato.

## Componentes y ejemplos ficticios

Los ejemplos siguientes solo explican el funcionamiento, no representan actividad real, metas aprobadas ni un contraste ya realizado.

### I-01 Calidad y adecuación preanalítica

Registrar muestras únicas con una o más incidencias y muestras recibidas elegibles. No sumar incidencias de una misma muestra ni sumar salvedades y rechazos como categorías necesariamente excluyentes. Describir causas, impacto y reglas en fuente/interpretación y evidencia.

Ejemplo: 2 muestras afectadas de 10 recibidas dan 20 % provisional. Conservar además eventos de identidad con impacto y los que carecen de gestión inmediata. Son eventos separados del N de muestras; una tasa baja no compensa un evento de identidad sin gestión.

### I-02 Cumplimiento de TAT

Registrar informes elegibles emitidos dentro del objetivo e informes elegibles emitidos, con prestación/urgencia, objetivo vigente y reloj de ANX-CIT-010 descritos en contrato/fuente. Registrar también pendientes vencidos al corte, incluidos anteriores, como componente separado fuera del denominador de emitidos.

Ejemplo: 8 de 10 emitidos en objetivo dan 80 % provisional; 2 pendientes vencidos se muestran aparte, sin ocultarlos ni añadirlos automáticamente al D. Mediana 4 h y P90 6 h son estadísticas opcionales diferentes, no media ni prueba de cumplimiento por sí solas. Sin emitidos no se declaran duraciones de emitidos; P90 no puede ser inferior a mediana cuando ambas existen.

### I-03 Repetición y no evaluabilidad analítica

Registrar estudios con repetición no planificada analítica, no evaluables analíticos, su intersección y estudios realizados elegibles. El programa obtiene la unión: repetidos + no evaluables − los que cumplen ambas condiciones. La intersección no puede exceder ninguno de los conjuntos y la unión no puede superar los estudios realizados.

Ejemplo: 4 repetidos, 3 no evaluables y 2 coincidentes dan 5 estudios afectados; de 20 realizados, 25 % provisional, no 35 %. Conservar aparte repeticiones planificadas y causas preanalíticas excluidas, explicando sus criterios; no sumar esos recuentos de contexto ni interpretarlos como estudios nuevos.

### I-06 Integridad y trazabilidad

Registrar trazadores completos y auditados, con selección justificada por riesgo y etapas muestra-FCS-análisis-informe, lotes/versiones/recuperación aplicables documentadas. Un trazador se cuenta una vez. No convertir eventos de auditoría HMAC en trazadores clínicos.

Ejemplo: 9 completos de 10 auditados dan 90 % provisional. Brechas críticas y las pendientes de contención/gestión permanecen visibles. El porcentaje no elimina la necesidad de gestionar una brecha crítica.

### I-07 Informe y comunicación

Componente A: comunicaciones críticas/relevantes requeridas trazables y comunicaciones requeridas. Componente B: número de rectificaciones prevenibles con impacto detectadas y cuántas carecen de acción. Revisar tiempos/causas y evidencias, sin compensar A y B ni usarlos como un porcentaje combinado.

Ejemplo: 9 comunicaciones trazables de 10 requeridas dan 90 % provisional en A. Dos rectificaciones con impacto se muestran como recuento separado; una sin acción genera aviso aunque el porcentaje de comunicaciones sea alto. Con cero comunicaciones requeridas no hay porcentaje, pero B puede conservar actividad propia.

### I-12 Usuarios y reclamaciones

Una ficha por periodo/canal/tipo. La cohorte recibida se concilia como cerrados + abiertos + otras terminaciones explícitas = recibidos. Los vencidos son subconjunto de abiertos. Las otras terminaciones se mantienen visibles y deben justificarse; no se excluyen silenciosamente para mejorar la situación.

Ejemplo: 10 recibidos, 6 cerrados, 3 abiertos (2 vencidos) y 1 con otra terminación. Mostrar aparte 2 expedientes anteriores cerrados en periodo y 4 anteriores pendientes al corte (1 vencido). No sumar los anteriores al número de recibidos. Registrar temas, objetivos/plazos, responsables/escalado, cobertura anual y mejoras/efecto en fuente e interpretación. No se calcula satisfacción ni porcentaje único.

## Ceros, ausencias y límites del cálculo

Datos pendientes o no aplicables no producen tasas. Un denominador cero explícitamente contrastado conserva N/D y el aviso de ausencia de población declarada, **sin 0 % ni 100 %**; no demuestra ausencia de actividad fuera del ámbito. Un numerador cero con D positivo sí puede producir 0 %, con sus unidades y advertencias. El programa no asigna metas ni semáforos de conformidad.

Los recuentos deben ser enteros entre 0 y 100.000.000; es un límite técnico, no un umbral clínico. Se rechazan subconjuntos mayores que su total, uniones imposibles, estados desconocidos y datos de otro indicador. Mediana/P90 se mantienen en horas, sin sumarlas entre estratos o periodos.

## Consultar, corregir y retirar

Los expedientes muestran el resultado firmado, situación documental actual y aviso de otros periodos solapados del indicador, incluso otros estratos o históricos/retirados. No hay agregación automática. La igualdad de ámbitos normalizados evita un alta exacta duplicada; nombres distintos no garantizan poblaciones distintas y siguen requiriendo cotejo.

Abrir **Datos y firmas conservados** permite ver cifras, método, interpretación, contrastes, evidencia, autor y motivo de todas las revisiones. Preparar nueva revisión copia textos/cifras para cotejo, pero limpia estado, contrato, evidencia y las seis comprobaciones. No se modifica la entrada anterior. Periodo/código/ámbito y dimensiones identificativas no cambian dentro del expediente; un ámbito diferente requiere otro expediente.

Solo admin puede retirar los datos activos, con motivo y contraseña. La retirada conserva todo, elimina el resultado activo y no reactiva una revisión anterior. Una nueva aportación al expediente retirado exige admin y una firma explícita nueva; nunca revive silenciosamente cifras previas.

Si cambia/venca evidencia o contrato, se muestra la brecha actual sin reescribir el resultado histórico. Para usar otra fuente/regla/cifra, registrar revisión y contrastarla; la consulta no reconstruye un corte histórico ni recertifica bytes de documentos antiguos.

## Permisos y PDF

Lectura: cuenta autenticada activa/no bloqueada y lectura actual de Calidad y Documentos. Firma: edición y aprobación de Calidad, lectura de Documentos y contraseña actual. El permiso de aprobación autoriza esta firma local, no aprueba un indicador institucional. Retirada/nueva aportación tras retirada: además admin actual de la base. PDF: lectura e impresión de Calidad y Documentos. No se confía en roles antiguos del navegador.

**PDF expediente e historial** conserva identificación del centro/expediente/emisor, versión técnica, emisión, periodos/cortes/unidades, cifras y resultado fijados por revisión, reglas, fuente, interpretación/acciones, contrastes, contrato, evidencia, motivos y firmas reales. Distingue la actualidad de la historia; no recalcula esta última. Cabeceras/pies/paginación identifican las páginas. Es imprimible, pero no añade firma digital, cifrado ni custodia definitiva automática del PDF.

HMAC autentica registros y auditoría. La aplicación impide edición/borrado físico de las entradas. Alteración o eliminación SQL rompe la verificación. Antes de entregar un PDF se revalidan permisos e instantánea (historia/contrato/evidencia/día/reglas); fallo de auditoría o cambio concurrente impide la entrega. Los bytes exactos emitidos quedan auditados antes de descargar.

El desarrollo no crea fichas reales de prueba, aprueba documentos ni marca los contrastes por el laboratorio. Las comprobaciones reales, metas y aceptación institucional siguen pendientes de sus responsables.
