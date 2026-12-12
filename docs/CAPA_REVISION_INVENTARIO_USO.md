# Revisión documental del inventario CAPA

Versión 1.0, 30/10/2026. Acceso: Control CAPA > Seguimiento por periodo > Revisión documental del inventario. Ruta `/quality/capa-coverage`.

## Finalidad y límites

Conservar qué fuente local se revisó y qué se cotejó con un inventario maestro externo/institucional. No calcula ni activa I-08; no configura metas ni aprueba el cuadro IND-CIT-EVAL-001. La declaración de conciliación local es una declaración humana documentada: no demuestra por sí sola exhaustividad institucional.

El periodo identifica la revisión y los objetivos originales; la instantánea refleja el estado ACTUAL al capturar, no una reconstrucción de fin de trimestre. Conserva todos los casos visibles: anteriores, del periodo, posteriores y sin original contrastado. El recuento del maestro debe referirse a ese mismo ámbito global, no solo a los casos del periodo ni a un denominador I-08. Pendientes de implantación/eficacia no impiden conciliar el inventario: cobertura y rendimiento son conceptos distintos.

## Permisos y evidencia

- Consulta: lectura vigente en Calidad y Documentos, cuenta activa y no bloqueada.
- Registro: edición y aprobación vigentes en Calidad, lectura en Documentos y contraseña propia actual. No concede otros permisos ni da por aprobado el indicador.
- Archivo/papelera: solo administrador, según la política existente de CAPA. Los expedientes de revisión con archivo incluido no se revelan a perfiles sin ese permiso. Por tanto, el administrador debe participar para declarar la conciliación del inventario con archivo incluido. Calidad puede registrar revisiones de brechas sobre su fuente visible.
- Retirada: solo administrador, con error factual, evidencia, motivo y seguimiento. No borra entradas ni reactiva una revisión anterior.
- PDF: impresión vigente en Calidad y Documentos. La exportación del ámbito con archivo exige además administrador.

La evidencia seleccionada debe ser una versión actual aprobada, no candidata, en vigor, con aprobación identificada, revisión no vencida y sin autorización urgente. El servidor verifica los bytes frente a SHA-256 antes de registrar. Se conservan código, título, versión, ID y huella en la entrada. El informe histórico no vuelve a certificar la disponibilidad ni la vigencia actuales de aquel archivo: deben comprobarse para una nueva decisión.

## Registrar una revisión de brechas

1. Seleccionar inicio y fin del periodo y pulsar Consultar. Cambiar selectores sin consultar bloquea la firma del formulario para evitar otro ámbito.
2. Revisar el inventario desplegable y cotejar con fuente primaria, archivo e inventario maestro. Si no se conoce el recuento, dejarlo vacío, no inventar cero.
3. Elegir «Brechas identificadas». Identificar maestro (código/versión/ubicación), ámbito y fuentes, hallazgos, casos faltantes/diferencias, responsable y seguimiento previsto.
4. Seleccionar evidencia aprobada, describir motivo y confirmar con contraseña propia. La entrada queda inmutable y auditada. No modifica CAPA ni NC.

Ejemplo: el maestro INV-CAPA-2026 v2 contiene una acción externa pendiente de alta y un expediente heredado no tiene original de cierre con eficacia. Registrar ambos identificadores en brechas, responsable y fecha de revisión; no utilizar el listado local como denominador completo.

## Declarar inventario local conciliado

Requiere consultar con archivo incluido y comparar todo el ámbito con el maestro. La aplicación exige:

- Original de cierre con eficacia contrastado y ámbito del control coincidente en todas las filas; ninguna huérfana sin NC.
- Recuento del maestro igual al número de filas de ese ámbito y cero casos externos pendientes.
- Casilla expresa de comprobación de originales, pendientes anteriores, recurrencias, archivo/canceladas/cerradas y duplicados.
- Sin diferencias pendientes. Las diferencias ya resueltas se describen en hallazgos, no se dejan como brechas abiertas.
- Si hay cero casos, declaración y evidencia expresa de ausencia de actividad. No puede marcarse esa casilla cuando hay casos.

Ejemplo: maestro y fuente con archivo contienen las mismas tres CAPA, una antigua pendiente y dos nuevas. Con los originales contrastados y todas las comprobaciones realizadas puede documentarse conciliación de esas tres filas aunque la antigua continúe pendiente de eficacia. No se declara por ello I-08 cumplido ni se cierra la NC.

## Cambios, nuevas revisiones y retirada

La revisión conserva su instantánea y no se edita. Cambios de casos, títulos, objetivos, estados, controles, archivo o vínculos pueden marcar la fuente distinta; se requiere nuevo cotejo y nueva entrada. El mero paso del tiempo no invalida el inventario, pero el texto de vencimientos conservado sigue correspondiendo a la fecha original de captura, no a hoy. La coincidencia de fuente solo comprueba los campos locales controlados: no detecta nuevas CAPA en sistemas externos no incorporadas ni demuestra búsqueda exhaustiva de recurrencias.

Cada periodo y opción de archivo tiene su historial independiente. Otra revisión sustituye documentalmente a la última de ese ámbito conservando todas. Si el admin retira por error la revisión activa, queda sin revisión activa hasta registrar una nueva; la anterior no revive. La retirada conserva como referencia la instantánea de la revisión retirada, no la presenta como nueva captura.

## Consulta y PDF

Cada entrada permite desplegar formulario, evidencia e inventario conservado y descargar su PDF junto al historial resumido completo del ámbito. El PDF identifica centro, registro, periodo, archivo, captura, autor, emisor, motivo, evidencia, conclusión, huella, límites e historial; conserva todos los datos de la instantánea. Entradas sustituidas/retiradas se identifican como históricas/no vigentes.

El servidor revalida permisos, integridad de auditoría, versión del historial y afirmación de coincidencia de fuente antes de entregar; registra la huella de los bytes exactos del PDF. La cadena HMAC autentica la entrada completa, no solo la huella sin clave del inventario. Esto no sustituye ACL, custodia de claves, anclajes/copias externos y procedimientos institucionales de conservación y validación.

## Pendiente de validación real

Completar originales/casos heredados, cotejar inventarios reales y evidencia, validar la búsqueda de recurrencias y la cobertura completa del laboratorio, aprobar definiciones/metas/custodia y solo entonces diseñar/validar el cálculo institucional de I-08. No hay declaraciones reales creadas por las pruebas técnicas.
