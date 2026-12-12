# Actividades técnicas críticas: preparación de I-09

Versión 1.0, 30/10/2026. Acceso: Personal y Formación > Actividades técnicas críticas. Ruta `/staff/critical-activities`.

## Finalidad y límites

Declarar un inventario local de actividades técnicas críticas y los requisitos de dotación, titular/suplencia, autorización y competencias que deben cotejarse. Cada código identifica una actividad, no una persona. No calcula I-09 ni divide personas entre actividades. El laboratorio debe validar el inventario completo y la correspondencia con la matriz maestra REG-CIT-PER-001-09 y con sus PNT.

No es el registro de funciones de Organización. Una designación de responsable/suplente organizativo no concede autorización técnica. Este módulo tampoco concede, revoca ni modifica autorizaciones/evaluaciones: utiliza las existentes en Personal y señala brechas.

Los requisitos se firman como decisiones documentales locales, con evidencia; ello no aprueba automáticamente el cuadro de indicadores ni su configuración institucional. La consulta nominal es ACTUAL y no reconstruye el estado de un trimestre anterior. No consulta turnos, vacaciones, ausencias, horarios, cargas o presencia física, por lo que no demuestra disponibilidad real. El identificador técnico PER-CRIT del PDF no equivale por sí mismo a un registro institucional aprobado.

## Permisos y custodia

- Consulta: lectura vigente en Personal y Documentos, cuenta activa y no bloqueada. Se incluyen datos nominales de Personal, sujetos a esos permisos.
- Registrar requisitos/revisiones: edición y aprobación en Personal, lectura de Documentos, motivo, responsable/seguimiento y contraseña propia actual.
- Retirar y reactivar tras retirada: solo administrador, con la misma confirmación y evidencia.
- PDF: impresión vigente en Personal y Documentos, revalidada antes de entregar.

No se confía en roles antiguos conservados por un circuito del navegador. El historial es de solo anexado, con identidad, secuencia y contenido completo cotejados con auditoría HMAC. La cabecera está ligada a la última entrada autenticada. No se permite editar/borrar requisitos firmados, ni retirar borrando ni reactivando una versión anterior. Son necesarias ACL, protección/custodia de claves, copias protegidas y validación institucional; el PDF no es firma digital ni certificado ISO.

## Registrar la primera actividad

1. Preparar en el gestor documental la evidencia aprobada, actual y en vigor del requisito: matriz/PNT/acta autorizada que identifique ámbito, criticidad y dotación. No se aprueba automáticamente un documento desde este módulo.
2. Comprobar en Personal el catálogo de autorizaciones, su correspondencia con la actividad y las competencias requeridas. No se infieren competencias a partir del puesto, del perfil informático o del nombre del equipo.
3. Abrir «Nueva actividad». Introducir código único, nombre y ámbito/criticidad. El código se normaliza a mayúsculas, admite 2-80 letras/números/punto/guion/subrayado y no cambia en revisiones posteriores.
4. Seleccionar la autorización del catálogo. Se muestran sus competencias vinculadas. Si no hay ninguna, el requisito puede conservarse como brecha, pero no se acreditará evidencia nominal para I-09 desde una simple autorización.
5. Declarar mínimo de personas distintas y si se requiere suplencia distinta. El rango 1-1000 es un límite técnico, no recomendación normativa. Un mínimo de 1 con suplencia distinta sigue exigiendo dos personas distintas para esos puestos.
6. Asignar titular y suplente técnicos o dejar la asignación pendiente para que se muestre la brecha. Los perfiles seleccionados deben estar activos y vinculados a cuentas activas. Una persona no puede ocupar ambos puestos usando dos perfiles de la misma cuenta.
7. Indicar efecto declarado no futuro y revisión prevista no vencida. Son fechas civiles; no reconstruyen una autorización histórica por introducir una fecha pasada.
8. Seleccionar evidencia, responsable/seguimiento y motivo; confirmar con contraseña propia. Se conservan la definición y la fuente observada de autorización/competencias/identidades y la referencia documental exacta.

Al registrar, el archivo de evidencia se verifica por SHA-256. Debe ser versión actual, aprobada con firmante/fecha, en vigor, no candidata, sin autorización urgente y sin revisión vencida. Se fijan código, título, versión, ID y huella. En consultas posteriores se coteja metadata/vigencia; no se recertifican los bytes del archivo. La consulta nominal tampoco verifica bytes/firmas de las evidencias antiguas de Personal.

## Ejemplo de definición

ACT-CIT-AN-001: «Validación técnica del inmunofenotipo de hemopatías». Ámbito: paneles, procedimientos y equipos expresamente identificados por el laboratorio; no asumir que una autorización para un equipo cubre cualquier plataforma/panel. Mínimo declarado 2 personas; titular y suplente distintos. Autorización AUTH-CIT-VALIDACION con las competencias aplicables vinculadas, evidencia en la matriz/PNT/acta aprobada, responsable y fecha de revisión.

Si solo una persona dispone de autorización y evaluaciones actuales, se muestra evidencia insuficiente y el puesto sin cobertura nominal. No se concede automáticamente la autorización que falta. Si hay dos personas documentalmente aptas pero una está de vacaciones, el módulo no conoce esa ausencia: la disponibilidad debe cotejarse por el circuito institucional.

## Cómo se revisa la evidencia nominal

Se evalúa por perfil y se cuenta cada cuenta/persona una sola vez. Varios perfiles activos de la misma cuenta son una ambigüedad, no más personas: deben conciliarse antes de computar evidencia nominal. Perfil/cuenta inactivos o no vinculados no se homologan.

La autorización debe ser VIGENTE, con fechas coherentes al instante UTC de captura y otorgante identificado; no futura ni vencida. Si el catálogo tiene plazo de validez, una concesión sin vencimiento no se trata como indefinida. Si hay autorizaciones vigentes solapadas o una posterior/simultánea no vigente frente a otra antigua favorable, se exige conciliación, no elegir la favorable.

Para CADA competencia explícitamente vinculada:

- El catálogo debe estar activo/localizado y coincidir con la configuración fijada. Cambiar vínculos, nombres, ámbito, vigencia/configuración o identidad de la persona designada exige revisar el requisito; no se adopta silenciosamente una configuración más laxa.
- Se utiliza la última evaluación ACTIVO anterior/al corte, por fecha de evaluación. No se elige una anterior favorable si la más reciente es desfavorable/no concluyente. ANULADO se excluye explícitamente. Un estado desconocido o fecha de registro futura en una evaluación posterior/simultánea no se oculta detrás de otra antigua.
- Empates de fecha se marcan ambiguos, incluso con resultados favorables; no se resuelven escogiendo uno.
- PASS, COMPETENTE y APTO son codificaciones positivas reconocidas en los datos actuales/heredados. FAIL, CONDITIONAL, NO_COMPETENTE, EN_FORMACION y otros códigos no se homologan como competencia favorable. La institución debe validar codificaciones y criterios de sus registros.
- Se exige evaluador identificado/localizable por perfil o cuenta (incluida codificación heredada por UserId). No se certifica con ello su cualificación histórica; esta debe cotejarse.
- Debe existir vigencia/revisión explícita futura. Si ambas fechas faltan, la actualidad queda sin acreditar. Si alguna ya venció, no se alarga con la otra. Las marcas temporales de autorizaciones/evaluaciones vencen al instante UTC registrado, sin extenderlas a fin del día; exactamente al vencimiento ya no se acreditan.

Una evaluación de enero favorable con otra de octubre FAIL no produce evidencia nominal favorable, aunque la de enero aún tenga un vencimiento futuro. El estado resumido/caché de competencia no sustituye los registros evaluativos.

Si el requisito está retirado, vencido, con fuente cambiada o evidencia no actual, no se homologan personas contra esa configuración. Aun con evidencia nominal disponible, siempre queda por validar ámbito, inventario completo y disponibilidad real. No existe porcentaje oficial en esta pantalla.

## Revisar, retirar y reactivar

Seleccionar una actividad existente carga una copia editable del último requisito. Modificar campos y firmar registra OTRA entrada; no cambia las anteriores ni el código. El botón no permite guardar sin motivo/evidencia/confirmación. Si cambian las fuentes o la revisión mientras se decide, se debe actualizar y revisar otra vez.

El administrador puede retirar la actividad con motivo, evidencia y seguimiento; la historia y el requisito previo permanecen consultables. No se selecciona una revisión antigua como vigente. Para reactivar tras retirada, el administrador debe registrar un nuevo requisito explícito y sustentado, no deshacer/borrar la retirada.

No se borran registros por alta errónea: se conserva el error y la corrección/retirada documentadas. Un cambio de código que represente otra actividad necesita un nuevo código y la retirada/relación documentada que proceda; no cambiar el original para ocultar el error.

## PDF e inventario

«PDF inventario completo» incluye todos los códigos locales, también retirados. «PDF ficha e historia» incluye una actividad, sus requisitos y todas las revisiones/retiradas conservadas, fuente fijada identificada por huella, evidencias y evaluación nominal ACTUAL de personas. Los nombres actuales de Personal no se presentan como nombres firmados históricos.

El PDF identifica centro, emisor, captura UTC/día local, estado, versión técnica y huella de consulta, además de requisitos, brechas, personas y entradas firmadas. Se comprueba autoridad vigente e integridad HMAC y se vuelve a contrastar la fuente antes de entregar; se audita el SHA-256 de los bytes exactos. Fallos de auditoría, revocación o cambio concurrente impiden entregarlo. La entrega no confirma que el navegador terminara de guardar el archivo.

## Pendiente de implantación institucional

Cumplimentar el inventario REAL completo con el laboratorio; validar códigos/ámbitos, vínculos, dotación/suplencia y evidencias; conciliar datos heredados/duplicados/vencimientos y responsables/evaluadores, aprobar configuración y custodia, y cotejar disponibilidad real al corte. Solo después se podrá diseñar y validar el cálculo I-09 contando cada actividad una vez. Las pruebas técnicas no crean actividades, personas, autorizaciones o aprobaciones reales.
