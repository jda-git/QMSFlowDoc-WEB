# Conservación, custodia y disposición documentada

Entrega técnica de 27/10/2026. Acceso: **Gestor Documental → Conservación y custodia**, ruta `/documents/retention`.

## 1. Finalidad y límites

El módulo representa las reglas de la tabla maestra ANX-CIT-GEN-006-04 y las actuaciones de conservación del flujo equivalente REG-CIT-GEN-006-02. No introduce un nuevo REG obligatorio ni sustituye la aprobación institucional de esos documentos.

QMS registra categorías, repositorios, responsables, plazos aprobados, expedientes/lotes, comprobaciones de recuperación, bloqueos y decisiones. **No mueve, copia, destruye ni elimina originales, archivos FCS, registros de otros módulos, respaldos o soportes corporativos.** Confirmar custodia significa documentar una comprobación realizada fuera de este formulario, no ejecutar un archivado físico.

No hay plazos legales genéricos precargados. Deben proceder de la política institucional aprobada y de la evaluación aplicable al centro. No introducir identificadores de pacientes ni contenido clínico: basta una referencia al registro y repositorio originales.

Un respaldo operativo no equivale a un archivo de conservación. El laboratorio debe comprobar integridad, legibilidad, accesibilidad, restauración, soportes y copias derivadas durante todo el plazo.

## 2. Acceso y responsabilidades

Se requiere lectura de **Conservación** y de **Documentos**. La sección interna de permisos se denomina `Retention`. Por defecto solo Administración, Calidad y Dirección reciben lectura, impresión, creación, edición y aprobación; no se habilita a técnicos, facultativos ni auditores. No se concede borrado.

El alcance de consulta es global dentro de la sección: puede revelar metadatos de custodios y repositorios. No existe aislamiento individual por expediente. No amplíe permisos sin valorar ese alcance.

Las decisiones se comprueban en servidor con permisos actuales, cuenta y perfil de Personal activos y contraseña vigente. La exportación exige impresión tanto de Conservación como de Documentos. El propietario de la regla debe tener perfil y cuenta nominal activos y permisos suficientes para autorizar; Administración **no puede autorizar por él**.

## 3. Preparar y confirmar una regla

En **Reglas y repositorios**, pulse **Preparar regla / nueva revisión del mismo código**.

1. Indique un código estable de categoría y su alcance/criticidad.
2. Describa el acontecimiento que inicia el cómputo: por ejemplo, retirada efectiva del documento. No confunda la fecha del acontecimiento con la fecha de carga en QMS.
3. Introduzca los meses aprobados o marque conservación indefinida. No se propone un plazo por defecto. El límite técnico de 1–12000 meses no es una recomendación de conservación.
4. Identifique justificación institucional, propietario, repositorio oficial, perfiles de acceso y procedimiento de disposición segura.
5. Referencie la configuración de respaldo y el procedimiento de recuperación, con comprobación representativa como máximo anual o más frecuente según la política.
6. Referencie la política institucional aprobada: código, edición, ubicación controlada, autoridad/fecha y huella declarada de la evidencia. Esa referencia no carga ni verifica automáticamente los bytes de un documento externo.
7. Fije la próxima revisión de vigencia, futura y como máximo anual. Guarde la preparación con motivo.
8. Compruebe el contenido y utilice **Confirmar correspondencia con política institucional aprobada**, con comentario y contraseña.

La revisión se asigna automáticamente. Una regla confirmada no se edita encima: otra preparación con el mismo código genera una revisión sucesiva. Solo su confirmación sustituye la anterior. La definición y las decisiones anteriores permanecen en el historial.

**Revisar sin cambios** registra comprobación, evidencia y próxima revisión sin cambiar la definición ni la confirmación originales. Si cambia propietario, plazo, repositorio o contenido, prepare una revisión nueva. Retirar una regla no borra su historia y bloquea nuevas decisiones que requieran una regla actual.

## 4. Preparar un expediente de custodia

En **Expedientes de custodia**, pulse **Preparar expediente de custodia** y seleccione una regla aprobada actual.

Consigne módulo de origen, referencia original, inventario, intervalo cubierto, cantidad/unidad, fecha real del acontecimiento inicial y su evidencia. Identifique repositorios y copias derivadas, comprobación de acceso/custodio, próxima revisión y evidencia de archivo. La fecha inicial no puede preceder al final del intervalo inventariado ni estar en el futuro.

Opcionalmente puede vincular una versión histórica exacta del Gestor. No se admiten candidatas ni fuentes operativas actuales, salvo documentos retirados, obsoletos o en papelera. QMS fija identificación y huella técnica de la versión; no duplica el archivo. Para material de otros módulos/repositorios se conserva la referencia, no sus datos.

Al guardar se asigna un número `CUS-…`, se fija la regla aplicada y se calcula el vencimiento desde el acontecimiento declarado. No se confirma todavía la custodia. No se permite otro expediente no anulado para la misma versión QMS o la misma referencia externa e intervalo exactos; la delimitación de lotes y solapamientos requiere revisión del custodio.

Una preparación sin bloqueos puede corregirse con motivo. Al **confirmar custodia**, compruebe inventario, acceso, fuente y evidencia y confirme con contraseña. Desde ese momento no se sobrescribe el formulario original. Anular una preparación conserva su historia; no se oculta una custodia confirmada ni una preparación con bloqueos activos.

Para una fuente QMS vinculada se ofrece consulta histórica protegida, comprobando el archivo y marcándolo como obsoleto. No es una vía para rehabilitar su uso operativo. La papelera ordinaria del documento queda bloqueada cuando existe un expediente de conservación no anulado que lo referencia.

## 5. Bloqueos de conservación

Puede registrar una obligación legal, auditoría, investigación, incidencia, necesidad asistencial u otra obligación, con motivo y reautenticación. Un bloqueo activo impide disponer del material aunque el plazo haya vencido.

Un nuevo bloqueo invalida cualquier autorización de disposición previa y devuelve el expediente a custodia; la autorización anterior permanece histórica. Levantarlo exige permiso de aprobación, evidencia, motivo y contraseña. **No reactiva una autorización anterior**: hay que volver a valorar y autorizar.

Estos bloqueos son decisiones documentadas, no detección automática de procedimientos legales, auditorías o necesidades asistenciales. El propietario debe comprobar las obligaciones reales del centro.

## 6. Recuperación y revisión de la política

Registre la comprobación representativa realizada: fecha real, alcance y aplicabilidad al lote, integridad/legibilidad/acceso, resultado, actuaciones y evidencia. Puede referenciar una prueba corporativa equivalente si justifica el alcance. Fije próxima comprobación dentro de la periodicidad aprobada y como máximo anual.

Una comprobación fallida o vencida bloquea la disposición. Una comprobación antigua puede conservarse como evidencia histórica, pero no debe presentarse como vigente. No se permite registrar una de fecha anterior para reemplazar la última comprobación. **Cualquier nueva comprobación invalida una autorización existente**, incluso si resulta conforme, para exigir nueva valoración con las evidencias actuales.

Si se aprueba una nueva revisión de la misma regla, los expedientes existentes no cambian silenciosamente. Use la actuación de aplicar regla actual, con evidencia y contraseña. Se conservan regla inicial, regla previa, regla nueva y sus instantáneas; nunca se acorta la conservación. No se admite pasar de indefinida a finita por este circuito.

Una regla sustituida, retirada, vencida o con propietario inactivo impide autorizar disposición hasta regularizarla. Esta entrega no incorpora una vía excepcional de reducción de plazos ni un cambio silencioso de propietario.

## 7. Autorizar y documentar disposición final

El cumplimiento del plazo **no autoriza por sí mismo** una eliminación. La fecha «conservar hasta» se incluye completa: la valoración posterior solo se permite desde el día siguiente.

Para autorizar deben concurrir regla actual vigente y finita, plazo transcurrido, ausencia de bloqueos, última recuperación conforme y vigente, fuente íntegra y propietario activo. El propietario debe comprobar y declarar expresamente que no hay obligaciones legales, auditorías, investigaciones, incidencias o necesidades asistenciales pendientes.

La autorización es personal del propietario fijado en la regla, con su contraseña y permiso de aprobación; ni Administración puede sustituirlo. Registra tipo de actuación, método/destino/copias, comprobación de obligaciones y validez temporal.

Para un original vinculado al Gestor QMS solo se admite **transferencia de custodia conservando el original QMS**. No se permite declarar que ese archivo ha sido destruido. Para material externo puede documentarse destrucción segura corporativa, pero QMS no la ejecuta ni verifica físicamente.

La autorización y la ejecución son pasos diferentes. Tras la actuación real del servicio corporativo competente, registre fecha, ejecutor/organización, método, destino, copias derivadas, resultado, comprobación y evidencia. Se exige la misma autorización activa y no vencida; la fecha de actividad no puede preceder a su autorización ni estar en el futuro. Quedan diferenciadas fecha de actividad y fecha real de registro.

Puede revocar una autorización con motivo sin perderla del historial. Si vence, no hay registro retrospectivo que la reactive ni se debe inventar una nueva aprobación anterior a una actuación ya realizada. Si hubo una actuación fuera del circuito, documente la incidencia institucional y resuélvala con Calidad; esta entrega no implementa excepciones de regularización tardía.

Finalizar conserva el expediente y sus evidencias. **Ningún paso borra archivos ni registros de otros módulos.**

## 8. Consulta, PDF y ejemplo

El buscador filtra código, categoría, número o referencia. **Incluir revisiones/expedientes finalizados** permite consultar sustituidos, retirados y cerrados. Abra la ficha para consultar definición, responsables, plazos, evidencias, bloqueos y actuaciones.

Se ofrecen PDF de regla e historial, expediente e historial y listado filtrado de la pestaña activa. Incluyen identificación de laboratorio, código/modelo, estado, revisión, emisión, paginación y huella de contenido; la exportación deja huella del archivo en auditoría. No equivalen a firma digital cualificada ni certificado de conformidad ISO. Imprimirlos depende del visor PDF del equipo.

Ejemplo de recorrido sin fijar un plazo universal: el centro aprueba una categoría para PNT retirados y determina su plazo. Calidad transcribe la política y la confirma; el custodio inventaría una edición sustituida, vincula su versión exacta y confirma la comprobación de archivo. Registra una recuperación representativa. Si hay auditoría abierta, añade bloqueo. Tras su cierre documentado, levanta el bloqueo; si procede una transferencia y ha transcurrido el plazo aplicable, el propietario vuelve a valorar, autoriza y posteriormente se documenta la actuación corporativa con su evidencia. El PDF histórico del Gestor permanece íntegro y no operativo.

## 9. Implantación y validación técnica

Migración aditiva `20261027193954_AddRetentionCustodyControl`: cuatro tablas nuevas. La reversión se bloquea si existe cualquier historia de conservación, incluso preparaciones. No use una versión antigua de la aplicación con una base actualizada sin un plan probado de restauración.

Antes de implantación se realizó copia SQLite consistente y ensayo de migración; se compararon los registros de las 100 tablas anteriores, se verificaron claves foráneas, integridad y cadena de auditoría. La batería de 405 pruebas incluye permisos, propietario personal, plazos, bloqueos, recuperación, concurrencia, rollback, fuentes, PDF y ausencia de mutaciones de almacenamiento. Tres PDF finales, seis páginas, fueron comprobados visualmente. Los simulacros no introducen expedientes ficticios en la base real.

La migración se aplicó a la base local y la web quedó reiniciada. La comparación posterior conservó las 100 tablas previas y los 93 eventos de auditoría, añadió cinco entradas de permisos de sección y no introdujo registros de conservación ficticios. Login respondió 200 y las rutas protegidas redirigieron al login sin sesión (302). Sigue el aviso conocido del certificado HTTPS de desarrollo no confiable; no se modificó su confianza ni se desactivó HTTPS.

Antes del uso operativo el laboratorio debe validar política, modelos, firma aceptada, responsables, accesos, recuperación y circuito corporativo. Siguen fuera de esta entrega la ejecución de expurgo/traslado, integración con repositorios externos, aislamiento por expediente, excepciones de reducción de plazo, avisos externos automáticos y aprobación jurídica de los periodos. Las pruebas técnicas no certifican conformidad ISO.
