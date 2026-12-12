# Plazos originales, ejecución y eficacia CAPA

Versión técnica 1.3-recurrencias-seguimiento, 30/10/2026. Conserva plan, ejecución, verificaciones, conciliaciones y vínculos explícitos de recurrencia. Seguimiento actual por periodos/objetivos originales; no calcula I-08 ni cierra automáticamente la NC. Véase además `docs/CAPA_RECURRENCIAS_SEGUIMIENTO_USO.md`.

## Dónde se encuentra

No Conformidades y Calidad → Plazos, ejecución y eficacia CAPA, ruta /quality/capa-plans. Desde cada CAPA: Plan, ejecución y eficacia. La selección por enlace identifica esa misma acción, no crea una CAPA duplicada. No hay nueva entrada lateral.

El control documental está vinculado por ID a la acción existente. Las decisiones no sobrescriben la ficha por sí solas; solo la conciliación explícita traslada los campos descritos más adelante, conservando antes/después. El vencimiento heredado y las fechas originales siguen separados. Un VERIFIED o una NC cerrada no se interpretan como una verificación de eficacia estructurada.

## Qué fechas se conservan

- Fecha del plan original: la que consta en la evidencia primaria. La fecha de alta del control en QMS es la real, separada y no retrodatada.
- Objetivo ORIGINAL de cierre CON eficacia: fecha final original respaldada por el plan. Será la fuente a validar para la cohorte de I-08, no una prórroga posterior.
- Implantación original: hito separado, opcional si el plan no lo define. No se inventa a partir de DueDate.
- Fechas operativas controladas: inicialmente coinciden con las originales documentadas y pueden ampliarse mediante entradas justificadas. No modifican los originales.
- Plazo heredado: DueDate actual de la ficha, mostrado aparte tal como se observa. No se le atribuye automáticamente condición de original ni se homologan prórrogas históricas que no consten.

Las fechas son inclusivas. No hay una meta ni duración universal preconfigurada.

## Registrar un plan

1. Cree/consulte la CAPA en su circuito actual y pulse Plan, ejecución y eficacia.
2. Recupere el plan aprobado y sus fechas originales; no copie sin verificar el vencimiento actual. Si ya hubo cambios de plazo, localice evidencia del original y mantenga la diferencia visible.
3. Introduzca fecha del plan, objetivo original final y, si existe, implantación original. El plan no puede fecharse en el futuro ni tener hitos anteriores a su fecha; la implantación no puede superar el final.
4. Defina criterios medibles de eficacia y método/fuente de comprobación, periodo de observación y responsable. Esto es planificación, no resultado de eficacia.
5. Seleccione una versión aprobada, actual y en vigor del Gestor Documental. Puede ser el plan/informe aprobado en PDF con el documento firmado como anexo. Se fijan código, versión, ID y huella; se comprueban los bytes al registrar.
6. Confirme haber contrastado las fechas originales, indique motivo e introduzca su contraseña actual. El botón confirma y registra directamente: no se trata de un borrador ni de una aprobación automática del contenido institucional.

Puede documentar un original histórico, pero el registro/confirmación en QMS conserva la fecha real de hoy. No inventa aprobación antigua ni convierte la fecha del informe en fecha de ejecución.

## Registrar una prórroga

Seleccione prórroga de implantación o de cierre con eficacia. Introduzca nueva fecha posterior al plazo operativo previo, motivo, impacto del retraso, medidas provisionales y seguimiento/comunicación a responsables. Vincule la evidencia aprobada y confirme con contraseña.

La nueva fecha no altera la original. El historial guarda el plazo operativo anterior y señala si el vencimiento previo ya había pasado al registrar. Puede documentar una decisión tardía, pero no se retrodata ni se borra el incumplimiento/pendiente original; tampoco se afirma cumplimiento sin datos de cierre y eficacia.

Para ampliar implantación debe existir un hito de implantación original. No puede superar el final vigente: si procede, valore/documente primero la prórroga final. No se prorroga implantación que la ficha declara terminada, ni acción cancelada/verificada, ni una NC fuente cerrada. Investigue o tramite reapertura en el circuito primario que corresponda, sin cambiar estados para ocultar hechos.

Si cambia la definición/vínculo de la CAPA, el control avisa y bloquea nuevas prórrogas: revise el alcance. Un cambio del vencimiento heredado no cambia los originales ni el operativo controlado.

## Error factual y conservación

Solo un administrador actual puede retirar la última entrada ACTIVA por error factual, con contraseña, motivo, evidencia aprobada y valoración/seguimiento. No se borra ninguna entrada. La retirada de una prórroga deja como operativo el último plazo conservado anterior; no modifica el objetivo original. La retirada del plan exige antes retirar sus prórrogas activas. Un registro nuevo posterior conserva toda la historia del original errado y de la rectificación.

Esta vía no es una prórroga alternativa ni debe usarse para sustituir un objetivo incumplido por otro favorable. La autoridad y documentación de la corrección deben validarse institucionalmente. No se permite editar entradas existentes ni retirar una entrada antigua dejando dependencias activas.

## Fuente documental e historial

Las referencias fijadas conservan la evidencia que sustentó cada decisión. Que una versión documental deje después de ser la actual no reescribe el plazo original ni sus aprobaciones históricas. Para una NUEVA decisión se exige evidencia actual/aprobada/en vigor y comprobación de bytes. El control no certifica disponibilidad continua de todos los ficheros en custodia; gestione su conservación e integridad también en el Gestor Documental.

Cada entrada conserva actor, registro UTC, motivo, campos, fuente heredada observada y evidencia. Se contrasta contra auditoría HMAC con clave externa; no basta recalcular hashes sin clave. Si faltan entradas o hay manipulación, no se consulta/exporta como válido.

Lectura: Calidad y Documentos. Decisiones: edición y aprobación de Calidad, cuenta activa/no bloqueada y contraseña. Retirada: además administrador real. PDF: impresión en ambos módulos, revalidada antes de entregar. Papelera: consulta e impresión por administrador, no nuevas decisiones sobre una fuente archivada/padre ausente.

## PDF

PDF del control: fuente heredada, objetivo original y operativo por separado, plan, criterios y método, motivos, impacto, comunicación y todas las entradas. Incluye emisor/corte, evidencia/versiones/huellas y auditoría de los bytes finales antes de entregar.

La ficha PDF antigua de la CAPA conserva los datos de origen: no se presenta como si incorporara este control. Las fechas de este módulo no se sincronizan con el vencimiento ni alertas heredados. Para seguimiento de prórrogas use el control y su PDF. No es firma digital, PDF cifrado ni conformidad ISO.

## Ejemplo

El plan aprobado fija implantación el 20/07 y cierre con eficacia el 31/07. La ficha heredada muestra 01/09, sin historia tipificada suficiente para conocer qué representa.

Se registra el plan verificado: originales 20/07 y 31/07, conservando que la ficha mostraba 01/09. Una prórroga final a 01/12 añade motivo, riesgo, medidas y evidencia. El original de cierre sigue siendo 31/07. Si se registró el 30/10, queda visible que el plazo previo ya había vencido: no convierte el caso en cumplimiento original.

## Pendiente de la siguiente fase

Validar la cobertura/población y fuentes reales, cumplimentar vínculos y pendientes anteriores y adaptar/conciliar casos heredados sin control. Las nuevas pantallas de recurrencia y seguimiento no acreditan por sí mismas exhaustividad ni reconstruyen cortes históricos. Solo después de validar fuentes y configuración con el laboratorio se podrá calcular I-08. La protección del cierre no es una aprobación institucional del indicador ni de la validez asistencial de las medidas.

## Registrar la implantación REAL

1. Seleccione la CAPA con plan original activo y elija Registrar implantación real.
2. Introduzca la fecha efectiva, no la fecha de alta en QMS: entre la fecha del plan original y hoy. No se copia CompletedAt. Un caso anterior al plan requiere revisar la cronología/evidencia, no cambiar las fechas para eludir la validación.
3. Identifique al profesional que ejecutó la acción. Es una cuenta identificada del sistema, no necesariamente quien registra la decisión ni el dueño heredado. Las cuentas inactivas se ofrecen exclusivamente como referencias históricas, sin concederles permisos. Si el profesional no existe, regularice su identidad; no elija a un sustituto ficticio.
4. Describa las actuaciones efectivamente realizadas, evidencia de implantación, seguimiento y comunicación. Seleccione la versión documental actual/aprobada/en vigor que acredita los hechos.
5. Motive, confirme con su propia contraseña y registre. El nombre/ID del ejecutor y los hechos quedan fijados en la entrada; cambios posteriores de nombre o de la ficha heredada no los sobrescriben.

Solo hay una implantación activa por plan. No admite una nueva fecha operativa ni permite prorrogar una implantación ya registrada. Una corrección factual exige retirada administrativa de las dependencias activas, en orden inverso y con evidencia; nunca edición/borrado de la historia. La implantación no equivale a eficacia.

## Verificar la eficacia

1. Después de la implantación, debe entrar una persona distinta del ejecutor, con permisos actuales de edición/aprobación de Calidad y lectura de Documentos. La restricción también se aplica a administradores. Puede haber registrado el plan o transcrito la implantación si no es el ejecutor real; no es una separación basada en el mero autor del formulario.
2. Consulte el plan original y la implantación. Respete el periodo/criterios aprobados: QMS exige su confirmación expresa, pero no interpreta automáticamente un método o periodo descritos en texto libre.
3. Declare inicio y fin de observación y fecha real de verificación: implantación <= inicio <= fin <= verificación <= hoy. Fechas de calendario inclusivas; no se exige una duración universal. Si se revisa nuevamente el caso, la fecha no puede ser anterior a la verificación anterior activa.
4. Seleccione Eficaz, No eficaz o No concluyente; no hay resultado preseleccionado. Valore además la recurrencia en el periodo: no observada, observada o no valorada/evidencia insuficiente. No se admite Eficaz con recurrencia observada o no valorada. Esta declaración no sustituye buscar recurrencias en otros expedientes.
5. Documente hallazgos frente a cada criterio, impacto/medidas provisionales (o justificación de no necesarias), seguimiento/acciones pendientes y comunicación. Adjunte referencia a la versión aprobada del informe y registre con su propia contraseña.

Una nueva verificación conserva la anterior. Si la primera fue No eficaz o No concluyente, no se borra al obtener un resultado posterior favorable. El PDF muestra todas las entradas con sus fechas de hecho y registro. No se prorroga un plan que tiene eficacia activa favorable. Un seguimiento posterior desfavorable puede registrarse como nueva verificación, conservando la decisión previa.

Ejemplo: plan con objetivo original 31/07, implantación real 20/07, observación 21/07-20/08 y revisión 21/08 No concluyente. Tras reunir evidencia se registra otra revisión el 22/08 Eficaz, por otro profesional que el ejecutor. Ambas decisiones permanecen; el objetivo sigue siendo 31/07. No se convierte en cumplimiento original por una prórroga ni se genera un porcentaje I-08.

## Relación con el circuito heredado

Guardar un plan, ejecución o verificación NO modifica por sí solo la ficha principal. Para trasladar los hechos se ha añadido la operación explícita Conciliar ficha principal, descrita a continuación. Los botones antiguos de completar/verificar/cambiar estado se bloquean en el servicio para cualquier CAPA con historial controlado, incluso si se retira su plan activo. En la web se ocultan y se muestra la referencia al control. Las CAPA sin historial controlado siguen el circuito anterior: no se homologan como fuente estructurada por ese motivo.

Una fuente histórica DONE/VERIFIED no prueba los hechos. Si una NC ya estaba cerrada antes de usar este control, podrá conciliar evidencia histórica documental, pero no trasladarla a la ficha hasta valorar su reapertura explícita en el circuito principal. Después de una conciliación, una NC cerrada bloquea nuevas decisiones y retiradas hasta su reapertura. Una fuente archivada o cuyo alcance cambió no admite conciliación; regularice primero su circuito, sin cambiar la definición para eludir controles.

El PDF incluye plan, plazos originales/operativos, implantación y última verificación activas, más TODOS los intentos y retiradas. Es copia de consulta, sin firma digital ni certificado de conformidad ISO. La conservación de la evidencia primaria continúa en el Gestor Documental.

## Conciliar la ficha principal

1. Revise las decisiones activas y la ficha actual. Seleccione Conciliar ficha principal: se muestra la propuesta exacta, sin aplicarla todavía.
2. Sin implantación activa, la propuesta es OPEN, sin CompletedAt ni ejecutor de implantación. Con implantación y eficacia pendiente/No eficaz/No concluyente, es DONE. Solo una verificación activa Eficaz permite proponer VERIFIED. No se inventa un resultado favorable desde el estado anterior.
3. Se trasladan exclusivamente estado, fecha REAL de implantación a CompletedAt, ejecutor a ClosedByUserId y una referencia explícita al control/implantación/verificación. ClosedByUserId en esta ficha corresponde al ejecutor de implantación; el autorizante de la conciliación y el verificador siguen identificados por separado en el historial. La fecha es de calendario, sin hora de ejecución acreditada, aunque el campo técnico sea DateTime.
4. El dueño asignado y DueDate NO se cambian. Las fechas originales/operativas del control no sustituyen el vencimiento ni las alertas heredadas. Para esos plazos, consulte el control. Tampoco se modifica el estado/fecha de cierre de la NC.
5. Motive el traslado/rectificación, valore impacto, medidas y seguimiento/comunicación, seleccione evidencia documental actual/aprobada/en vigor, confirme haber revisado antes/propuesta y firme con su contraseña. Permisos actuales de edición/aprobación de Calidad y lectura de Documentos. Reactivar una fuente CANCELLED exige además administrador real y evidencia; no se reactiva automáticamente al registrar un plan.
6. QMS comprueba que ni el control ni la ficha han cambiado, verifica bytes de la evidencia, y guarda ficha, recibo con antes/después y auditoría en la misma transacción. Si falla la integridad o el guardado, no se entrega éxito ni queda un cambio parcial. No se admite repetir una conciliación ya actual.

La conciliación es un recibo de traslado, no una decisión clínica. No se retira para deshacer el cambio. Si hubo un error, retire la última decisión activa que corresponda (solo administrador, con evidencia, respetando dependencias), registre la corrección y vuelva a conciliar. La ficha anterior permanece como estaba hasta esa nueva operación explícita, marcada como desactualizada; no permite cerrar una NC controlada mientras tanto. Todas las decisiones y todos los recibos se conservan.

## Cerrar una NC con acciones controladas

La NC sigue cerrándose manualmente desde No Conformidades. Actualice su detalle tras conciliar. Se exige análisis de causa raíz, contención, al menos una CAPA activa y las verificaciones requeridas por el circuito principal. Para TODA acción con historial controlado vinculada al caso se comprueba además auditoría autenticada, decisión favorable activa y conciliación actual coincidente con la ficha. No basta VERIFIED escrito en la tabla; archivarla, cancelarla o cambiar su vínculo no permite ocultar una acción controlada pendiente.

El firmante del cierre controlado debe tener cuenta activa/no bloqueada, permisos actuales de edición/aprobación de Calidad y lectura de Documentos, y confirmar su contraseña. Se revalida el control dentro de la transacción de cierre. El ejecutor no puede verificar su propia eficacia, pero el cierre administrativo de NC no impone una tercera persona adicional a esa verificación independiente.

No se cierra al guardar/verificar/conciliar una CAPA. No se reescribe la fecha de una NC ya cerrada repitiendo el cierre. Si posteriormente se necesita corregir decisiones de una NC cerrada, valore/documente antes su reapertura explícita según el procedimiento institucional; este control no la ejecuta automáticamente. La reapertura general y su autorización institucional deben revisarse en el circuito principal: esta fase no añade un circuito específico de firma de reapertura.

El cierre contrasta el historial y la coincidencia de la ficha, no vuelve a descargar todos los ficheros históricos. Las decisiones y la conciliación verifican los bytes de la evidencia al registrarse; la disponibilidad/integridad continua de los originales sigue siendo responsabilidad de custodia. El PDF muestra antes/después, estado actual de conciliación y todas las entradas; exportar no modifica la ficha.

## Ampliación: recurrencias y anteriores al periodo

La operación Vincular recurrencia se registra en la CAPA del nuevo expediente, con antecedente de otra NC y evidencia/fecha/justificación. Si aparece un vínculo recibido nuevo, su antecedente necesita valorar expresamente el conjunto actual; una verificación favorable antigua no basta para homologar eficacia actual. No se declara ineficacia ni se reabre nada automáticamente. También se bloquean los botones heredados de un antecedente sin control que recibe vínculos.

En la nueva verificación se exige reconocer el conjunto mostrado y explicar cada vínculo en hallazgos/impacto. No se admite declarar ausencia si hay un episodio dentro del periodo observado. La conciliación puede trasladar un estado pendiente de valoración, pero no VERIFIED hasta una valoración favorable actual. La cronología/metodología y suficiencia de evidencia siguen requiriendo evaluación técnica real.

Seguimiento por periodo y pendientes anteriores, `/quality/capa-followup`, mantiene los cuatro grupos de objetivos originales (anteriores, del periodo, posteriores y sin original), incluso con estados heredados cerrados/cancelados. Se muestra situación ACTUAL, no se reconstruye fin de periodo. Prórroga no mueve el original; las faltas de fecha/control y recurrencias pendientes no se ocultan. La consulta y su PDF no son el indicador formal ni su población validada. Reglas, ejemplos, permisos y límites completos en `docs/CAPA_RECURRENCIAS_SEGUIMIENTO_USO.md`.
